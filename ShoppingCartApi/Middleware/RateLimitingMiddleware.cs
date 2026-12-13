using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace ShoppingCartApi.Middleware
{
    /// <summary>
    /// Limita las peticiones por IP para frenar la fuerza bruta en el login y el abuso de la API.
    /// </summary>
    public class RateLimitingMiddleware
    {
        public const string LoginBucket = "login";
        public const string RegisterBucket = "register";
        public const string GeneralBucket = "general";

        private readonly RequestDelegate _next;
        private readonly RateLimitOptions _options;
        private readonly TimeProvider _clock;
        private readonly TimeSpan _window;

        // Una entrada por IP y grupo (login, registro, general), no por ruta: cambiar la URL
        // no reinicia el contador y las rutas inventadas no llenan la memoria.
        private readonly ConcurrentDictionary<string, Counter> _counters = new ConcurrentDictionary<string, Counter>();
        private long _nextCleanupTicks;

        public RateLimitingMiddleware(RequestDelegate next, RateLimitOptions options, TimeProvider clock)
        {
            _next = next;
            _options = options ?? new RateLimitOptions();
            _clock = clock;
            _window = TimeSpan.FromMinutes(Math.Max(1, _options.WindowSizeMinutes));
        }

        public int TrackedClients => _counters.Count;

        public async Task InvokeAsync(HttpContext context)
        {
            var bucket = BucketFor(context.Request.Path);
            if (bucket == null)
            {
                await _next(context);
                return;
            }

            var now = _clock.GetUtcNow().UtcDateTime;
            RemoveExpired(now);

            var key = $"{bucket}|{ClientIp(context)}";
            var counter = _counters.GetOrAdd(key, _ => new Counter(now + _window));

            var (allowed, resetAt) = counter.TryTake(now, _window, LimitFor(bucket));
            if (!allowed)
            {
                var retryAfter = Math.Max(1, Math.Ceiling((resetAt - now).TotalSeconds));
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers["Retry-After"] = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "Too Many Requests",
                    message = $"Rate limit exceeded. Try again in {retryAfter} seconds.",
                    retryAfter
                });
                return;
            }

            await _next(context);
        }

        // Solo se limita la API: los archivos de Angular, las imágenes y /health no cuentan.
        public static string? BucketFor(PathString path)
        {
            if (path.StartsWithSegments("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)) return LoginBucket;
            if (path.StartsWithSegments("/api/v1/auth/register", StringComparison.OrdinalIgnoreCase)) return RegisterBucket;
            if (path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)) return GeneralBucket;
            return null;
        }

        private int LimitFor(string bucket) => bucket switch
        {
            LoginBucket => _options.LoginAttempts,
            RegisterBucket => _options.RegisterAttempts,
            _ => _options.GeneralLimit
        };

        // La IP ya viene resuelta por UseForwardedHeaders a partir del proxy de Azure.
        // No se lee X-Forwarded-For aquí: el cliente puede inventar esa cabecera.
        private static string ClientIp(HttpContext context) =>
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        // Como mucho una limpieza por ventana; borra los contadores que ya vencieron.
        private void RemoveExpired(DateTime now)
        {
            var next = Interlocked.Read(ref _nextCleanupTicks);
            if (now.Ticks < next) return;
            if (Interlocked.CompareExchange(ref _nextCleanupTicks, (now + _window).Ticks, next) != next) return;

            foreach (var entry in _counters)
            {
                if (entry.Value.IsExpired(now))
                    _counters.TryRemove(entry);
            }
        }

        private sealed class Counter
        {
            private int _count;
            private DateTime _resetAt;

            public Counter(DateTime resetAt) => _resetAt = resetAt;

            public bool IsExpired(DateTime now)
            {
                lock (this) return now >= _resetAt;
            }

            public (bool Allowed, DateTime ResetAt) TryTake(DateTime now, TimeSpan window, int limit)
            {
                lock (this)
                {
                    if (now >= _resetAt)
                    {
                        _count = 0;
                        _resetAt = now + window;
                    }
                    _count++;
                    return (_count <= limit, _resetAt);
                }
            }
        }
    }

    /// <summary>Límites por minuto y por IP.</summary>
    public class RateLimitOptions
    {
        public int LoginAttempts { get; set; } = 5;
        public int RegisterAttempts { get; set; } = 3;
        public int GeneralLimit { get; set; } = 100;
        public int WindowSizeMinutes { get; set; } = 1;
    }
}
