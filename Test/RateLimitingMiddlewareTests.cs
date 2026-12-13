using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShoppingCartApi.Extensions;
using ShoppingCartApi.Middleware;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;

namespace ShoppingCartApi.Tests
{
    public class RateLimitingMiddlewareTests
    {
        private sealed class ManualClock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new DateTimeOffset(2026, 12, 22, 15, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private readonly ManualClock _clock = new ManualClock();
        private readonly RateLimitingMiddleware _middleware;

        public RateLimitingMiddlewareTests()
        {
            var options = new RateLimitOptions { LoginAttempts = 5, RegisterAttempts = 3, GeneralLimit = 3, WindowSizeMinutes = 1 };
            _middleware = new RateLimitingMiddleware(_ => Task.CompletedTask, options, _clock);
        }

        private async Task<HttpContext> Send(string path, string ip = "203.0.113.10", string? forwardedFor = null)
        {
            var context = new DefaultHttpContext();
            context.Request.Path = path;
            context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
            if (forwardedFor != null) context.Request.Headers["X-Forwarded-For"] = forwardedFor;
            await _middleware.InvokeAsync(context);
            return context;
        }

        private async Task<int[]> SendMany(int times, Func<int, Task<HttpContext>> send)
        {
            var codes = new int[times];
            for (var i = 0; i < times; i++) codes[i] = (await send(i)).Response.StatusCode;
            return codes;
        }

        [Fact]
        public async Task Login_BlocksTheSixthAttempt_WithRetryAfter()
        {
            var codes = await SendMany(5, _ => Send("/api/v1/auth/login"));
            var sixth = await Send("/api/v1/auth/login");

            codes.Should().OnlyContain(c => c == StatusCodes.Status200OK);
            sixth.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
            sixth.Response.Headers["Retry-After"].ToString().Should().Be("60");
        }

        // Antes se leía X-Forwarded-For directamente y cambiarla saltaba el límite.
        [Fact]
        public async Task InventedForwardedForHeader_DoesNotResetTheLimit()
        {
            var codes = await SendMany(7, i => Send("/api/v1/auth/login", forwardedFor: $"10.0.0.{i}"));

            codes[5].Should().Be(StatusCodes.Status429TooManyRequests);
            codes[6].Should().Be(StatusCodes.Status429TooManyRequests);
        }

        [Fact]
        public async Task ChangingTheUrl_DoesNotResetTheLimit()
        {
            var codes = await SendMany(4, i => Send($"/api/v1/products/{i}"));
            var loginVariants = await SendMany(6, i => Send(i % 2 == 0 ? "/api/v1/auth/login" : "/API/V1/AUTH/LOGIN/"));

            codes[3].Should().Be(StatusCodes.Status429TooManyRequests);
            loginVariants[5].Should().Be(StatusCodes.Status429TooManyRequests);
        }

        [Fact]
        public async Task StaticFilesAndHealth_AreNotLimited_NorTracked()
        {
            var codes = await SendMany(20, i => Send(i % 2 == 0 ? $"/chunk-{i}.js" : "/health"));

            codes.Should().OnlyContain(c => c == StatusCodes.Status200OK);
            _middleware.TrackedClients.Should().Be(0);
        }

        [Fact]
        public async Task EachClientHasItsOwnLimit()
        {
            await SendMany(6, _ => Send("/api/v1/auth/login", ip: "203.0.113.10"));

            var other = await Send("/api/v1/auth/login", ip: "198.51.100.7");

            other.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        }

        [Fact]
        public async Task LimitResets_WhenTheWindowEnds()
        {
            await SendMany(6, _ => Send("/api/v1/auth/login"));

            _clock.Now = _clock.Now.AddMinutes(1);
            var afterWindow = await Send("/api/v1/auth/login");

            afterWindow.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        }

        [Fact]
        public async Task ExpiredCounters_AreRemoved()
        {
            await SendMany(50, i => Send("/api/v1/products", ip: $"192.0.2.{i + 1}"));
            _middleware.TrackedClients.Should().Be(50);

            _clock.Now = _clock.Now.AddMinutes(2);
            await Send("/api/v1/products", ip: "203.0.113.99");

            _middleware.TrackedClients.Should().Be(1);
        }

        [Theory]
        [InlineData("/api/v1/auth/login", RateLimitingMiddleware.LoginBucket)]
        [InlineData("/api/v1/auth/login/extra", RateLimitingMiddleware.LoginBucket)]
        [InlineData("/api/v1/auth/register", RateLimitingMiddleware.RegisterBucket)]
        [InlineData("/api/v1/auth/loginx", RateLimitingMiddleware.GeneralBucket)]
        [InlineData("/api/v1/orders", RateLimitingMiddleware.GeneralBucket)]
        [InlineData("/", null)]
        [InlineData("/main-ABC123.js", null)]
        [InlineData("/health", null)]
        public void Paths_AreGroupedByBucket(string path, string? expected)
        {
            RateLimitingMiddleware.BucketFor(path).Should().Be(expected);
        }
    }
}

namespace ShoppingCartApi.Tests
{

    public class ProxySupportTests
    {
        private static bool BehindProxy(params (string Key, string Value)[] settings)
        {
            var dict = new Dictionary<string, string?>();
            foreach (var (key, value) in settings) dict[key] = value;
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
            return new ServiceCollection().AddProxySupport(configuration);
        }

        [Fact]
        public void WithoutProxy_ForwardedHeadersAreIgnored() => BehindProxy().Should().BeFalse();

        [Fact]
        public void AzureAppService_IsDetected() => BehindProxy(("WEBSITE_SITE_NAME", "tienda")).Should().BeTrue();

        [Fact]
        public void AzureContainerApps_IsDetected() => BehindProxy(("CONTAINER_APP_NAME", "tienda")).Should().BeTrue();

        [Fact]
        public void Setting_OverridesDetection()
        {
            BehindProxy(("ReverseProxy:Enabled", "true")).Should().BeTrue();
            BehindProxy(("WEBSITE_SITE_NAME", "tienda"), ("ReverseProxy:Enabled", "false")).Should().BeFalse();
        }
    }
}
