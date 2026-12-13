using Xunit;
using Moq;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using ShoppingCartApi.Presentation.Controllers;
using ShoppingCartApi.Presentation.Models;
using ShoppingCartApi.Application.UseCases.AddProductToCart;
using ShoppingCartApi.Application.UseCases.UpdateProductQuantity;
using ShoppingCartApi.Application.UseCases.RemoveProductFromCart;
using ShoppingCartApi.Application.UseCases.GetShoppingCart;
using ShoppingCartApi.Domain.Entities;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using FluentAssertions;
using System;

namespace ShoppingCartApi.Tests
{
    public class ShoppingCartControllerTests
    {
        private readonly Mock<IMediator> _mockMediator;
        private readonly ShoppingCartController _controller;
        private readonly ClaimsPrincipal _authenticatedUser;
        private readonly ClaimsPrincipal _unauthenticatedUser;

        public ShoppingCartControllerTests()
        {
            _mockMediator = new Mock<IMediator>();
            _controller = new ShoppingCartController(_mockMediator.Object);

            // Usuario autenticado (con NameIdentifier válido)
            _authenticatedUser = new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1")
            }, "mock"));

            // Usuario sin NameIdentifier
            _unauthenticatedUser = new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
            {
                new Claim("some_other_claim", "value")
            }, "mock"));

            _controller.ControllerContext = new ControllerContext()
            {
                HttpContext = new DefaultHttpContext() { User = _authenticatedUser }
            };
        }

        private static ApiResponse ErrorBody(IActionResult result, int expectedStatus)
        {
            var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
            objectResult.StatusCode.Should().Be(expectedStatus);
            return objectResult.Value.Should().BeOfType<ApiResponse>().Subject;
        }

        [Fact]
        public async Task AddProductToCart_Returns201_WhenCommandIsValid()
        {
            var command = new AddProductToCartCommand { CartId = 1, ProductId = 101, Quantity = 1 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var result = await _controller.AddProductToCart(command);

            var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
            objectResult.StatusCode.Should().Be(StatusCodes.Status201Created);
            objectResult.Value.Should().BeOfType<ApiResponse>().Which.Success.Should().BeTrue();
            _mockMediator.Verify(m => m.Send(command, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task AddProductToCart_LetsUnexpectedErrorsReachTheMiddleware()
        {
            var command = new AddProductToCartCommand { CartId = 1, ProductId = 101, Quantity = 1 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("Validation failed"));

            var act = () => _controller.AddProductToCart(command);

            await act.Should().ThrowAsync<Exception>();
        }

        [Fact]
        public async Task AddProductToCart_Returns401_WhenUserIdIsInvalid()
        {
            _controller.ControllerContext.HttpContext.User = _unauthenticatedUser;
            var command = new AddProductToCartCommand { CartId = 1, ProductId = 101, Quantity = 1 };

            var result = await _controller.AddProductToCart(command);

            ErrorBody(result, StatusCodes.Status401Unauthorized).Success.Should().BeFalse();
            _mockMediator.Verify(m => m.Send(It.IsAny<AddProductToCartCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task UpdateProductQuantity_Returns204_AndUsesProductIdFromRoute()
        {
            var command = new UpdateProductQuantityCommand { CartId = 1, Quantity = 5 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Unit.Value);

            var result = await _controller.UpdateProductQuantity(101, command);

            result.Should().BeOfType<NoContentResult>();
            command.ProductId.Should().Be(101);
            _mockMediator.Verify(m => m.Send(command, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateProductQuantity_LetsNotFoundReachTheMiddleware()
        {
            var command = new UpdateProductQuantityCommand { CartId = 1, Quantity = 5 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ShoppingCartApi.Domain.Exceptions.NotFoundException("Cart not found"));

            var act = () => _controller.UpdateProductQuantity(101, command);

            await act.Should().ThrowAsync<ShoppingCartApi.Domain.Exceptions.NotFoundException>();
        }

        [Fact]
        public async Task RemoveProductFromCart_Returns204_WhenProductIsRemoved()
        {
            var productId = 1;
            _mockMediator.Setup(m => m.Send(It.IsAny<RemoveProductFromCartCommand>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var result = await _controller.RemoveProductFromCart(productId);

            result.Should().BeOfType<NoContentResult>();
            _mockMediator.Verify(m => m.Send(
                It.Is<RemoveProductFromCartCommand>(c => c.UserId == 1 && c.ProductId == productId),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RemoveProductFromCart_Returns401_WhenUserIdIsInvalid()
        {
            _controller.ControllerContext.HttpContext.User = _unauthenticatedUser;

            var result = await _controller.RemoveProductFromCart(1);

            ErrorBody(result, StatusCodes.Status401Unauthorized).Success.Should().BeFalse();
            _mockMediator.Verify(m => m.Send(It.IsAny<RemoveProductFromCartCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetShoppingCart_ReturnsCartWrappedInApiResponse_WhenCartExists()
        {
            var expectedCart = new ShoppingCart { Id = 1, UserId = 1 };
            _mockMediator.Setup(m => m.Send(It.IsAny<GetShoppingCartQuery>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedCart);

            var result = await _controller.GetShoppingCart();

            var body = result.Should().BeOfType<OkObjectResult>()
                .Which.Value.Should().BeOfType<ApiResponse<object>>().Subject;
            body.Success.Should().BeTrue();
            body.Data.Should().Be(expectedCart);
            _mockMediator.Verify(m => m.Send(It.Is<GetShoppingCartQuery>(q => q.UserId == 1), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetShoppingCart_Returns401_WhenUserIdIsInvalid()
        {
            _controller.ControllerContext.HttpContext.User = _unauthenticatedUser;

            var result = await _controller.GetShoppingCart();

            ErrorBody(result, StatusCodes.Status401Unauthorized).Message
                .Should().Be("User authentication failed or invalid token");
            _mockMediator.Verify(m => m.Send(It.IsAny<GetShoppingCartQuery>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AddProductToCart_LetsOutOfStockReachTheMiddleware()
        {
            var command = new AddProductToCartCommand { CartId = 1, ProductId = 21, Quantity = 1 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ShoppingCartApi.Domain.Exceptions.ValidationException(new[] { "Nintendo Switch OLED is out of stock." }));

            var act = () => _controller.AddProductToCart(command);

            await act.Should().ThrowAsync<ShoppingCartApi.Domain.Exceptions.ValidationException>();
        }

        [Fact]
        public async Task AddProductToCart_UsesCartOfAuthenticatedUser_NotTheOneInTheBody()
        {
            // El usuario 1 intenta escribir en el carrito 999 (de otra persona)
            var command = new AddProductToCartCommand { CartId = 999, ProductId = 1, Quantity = 1 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

            await _controller.AddProductToCart(command);

            _mockMediator.Verify(m => m.Send(It.Is<AddProductToCartCommand>(c => c.CartId == 1), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateProductQuantity_UsesCartOfAuthenticatedUser_NotTheOneInTheBody()
        {
            var command = new UpdateProductQuantityCommand { CartId = 999, Quantity = 2 };
            _mockMediator.Setup(m => m.Send(command, It.IsAny<CancellationToken>())).ReturnsAsync(Unit.Value);

            await _controller.UpdateProductQuantity(5, command);

            command.CartId.Should().Be(1);
            command.ProductId.Should().Be(5);
        }
    }
}
