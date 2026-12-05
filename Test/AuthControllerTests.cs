using Xunit;
using Moq;
using FluentAssertions;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ShoppingCartApi.Application.Services;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Presentation.Controllers;
using ShoppingCartApi.Presentation.Models;

namespace ShoppingCartApi.Tests
{
    /// <summary>
    /// Pruebas del AuthController: delega en IAuthenticationService
    /// y traduce el resultado a respuestas HTTP con ApiResponse.
    /// </summary>
    public class AuthControllerTests
    {
        private readonly Mock<IAuthenticationService> _authService;
        private readonly AuthController _controller;

        public AuthControllerTests()
        {
            _authService = new Mock<IAuthenticationService>();
            _controller = new AuthController(_authService.Object);
        }

        private static AuthResponse SampleAuth(string username) => new AuthResponse
        {
            Token = "jwt-token",
            RefreshToken = "refresh-token",
            User = new UserInfo { Id = 1, Username = username }
        };

        [Fact]
        public void Constructor_Throws_WhenServiceIsNull()
        {
            Action act = () => new AuthController(null!);

            act.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public async Task Register_Returns201WithToken_WhenUserIsRegistered()
        {
            _authService.Setup(s => s.RegisterAsync("testuser", "password123"))
                .ReturnsAsync(SampleAuth("testuser"));

            var result = await _controller.Register(new RegisterRequest { Username = "testuser", Password = "password123" });

            var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
            objectResult.StatusCode.Should().Be(StatusCodes.Status201Created);
            var body = objectResult.Value.Should().BeOfType<ApiResponse<RegisterResponse>>().Subject;
            body.Success.Should().BeTrue();
            body.Data!.Token.Should().Be("jwt-token");
            body.Data.User!.Username.Should().Be("testuser");
        }

        [Fact]
        public async Task Register_Returns400_WhenRequestIsInvalid()
        {
            var result = await _controller.Register(new RegisterRequest { Username = "ab", Password = "123" });

            var body = result.Should().BeOfType<BadRequestObjectResult>()
                .Which.Value.Should().BeOfType<ApiResponse>().Subject;
            body.Message.Should().Be("Validation failed");
            body.Errors.Should().Contain("Username must be at least 3 characters")
                .And.Contain("Password must be at least 6 characters");
            _authService.Verify(s => s.RegisterAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Register_Returns400_WhenServiceRejectsUser()
        {
            _authService.Setup(s => s.RegisterAsync("existinguser", "password123"))
                .ThrowsAsync(new ValidationException(new[] { "Username already exists" }));

            var result = await _controller.Register(new RegisterRequest { Username = "existinguser", Password = "password123" });

            result.Should().BeOfType<BadRequestObjectResult>()
                .Which.Value.Should().BeOfType<ApiResponse>().Which.Success.Should().BeFalse();
        }

        [Fact]
        public async Task Register_Returns500_WhenServiceFails()
        {
            _authService.Setup(s => s.RegisterAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new Exception("database down"));

            var result = await _controller.Register(new RegisterRequest { Username = "testuser", Password = "password123" });

            var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
            objectResult.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
            objectResult.Value.Should().BeOfType<ApiResponse>()
                .Which.Message.Should().Be("An error occurred during registration");
        }

        [Fact]
        public async Task Login_Returns200WithToken_WhenCredentialsAreValid()
        {
            _authService.Setup(s => s.LoginAsync("loginuser", "password123"))
                .ReturnsAsync(SampleAuth("loginuser"));

            var result = await _controller.Login(new LoginRequest { Username = "loginuser", Password = "password123" });

            var body = result.Should().BeOfType<OkObjectResult>()
                .Which.Value.Should().BeOfType<ApiResponse<LoginResponse>>().Subject;
            body.Success.Should().BeTrue();
            body.Data!.Token.Should().Be("jwt-token");
            body.Data.ExpiresIn.Should().Be(900);
        }

        [Fact]
        public async Task Login_Returns401_WhenUserDoesNotExist()
        {
            _authService.Setup(s => s.LoginAsync("nonexistentuser", "wrongpassword"))
                .ThrowsAsync(new NotFoundException("User not found"));

            var result = await _controller.Login(new LoginRequest { Username = "nonexistentuser", Password = "wrongpassword" });

            result.Should().BeOfType<UnauthorizedObjectResult>()
                .Which.Value.Should().BeOfType<ApiResponse>()
                .Which.Message.Should().Be("Invalid credentials");
        }

        [Fact]
        public async Task Login_Returns400_WhenRequestIsInvalid()
        {
            var result = await _controller.Login(new LoginRequest { Username = "ab", Password = "123" });

            result.Should().BeOfType<BadRequestObjectResult>();
            _authService.Verify(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Login_Returns500_WhenServiceFails()
        {
            _authService.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new Exception("unexpected"));

            var result = await _controller.Login(new LoginRequest { Username = "loginuser", Password = "password123" });

            result.Should().BeOfType<ObjectResult>()
                .Which.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        }
    }
}
