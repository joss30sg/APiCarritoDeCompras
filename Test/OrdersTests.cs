using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using ShoppingCartApi.Application.Services;
using ShoppingCartApi.Application.UseCases.GetOrders;
using ShoppingCartApi.Application.UseCases.PlaceOrder;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Infrastructure.Repositories;
using ShoppingCartApi.Presentation.Controllers;
using ShoppingCartApi.Presentation.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Tests
{
    // Usa los repositorios en memoria reales para probar el flujo completo del pago.
    public class PlaceOrderCommandHandlerTests
    {
        private const int UserId = 1;

        private readonly InMemoryOrderRepository _orders = new InMemoryOrderRepository();
        private readonly InMemoryProductRepository _products = new InMemoryProductRepository();
        private readonly PlaceOrderCommandHandler _handler;

        public PlaceOrderCommandHandlerTests()
        {
            _handler = new PlaceOrderCommandHandler(_orders, _products, new ShoppingCartApi.Infrastructure.Payments.DemoPaymentProcessor(), new ShoppingCartApi.Infrastructure.Concurrency.InMemoryPaymentLock());
        }

        private async Task<int> Stock(int productId) => (await _products.GetByIdAsync(productId))!.Stock;

        private static PlaceOrderCommand Command(string key, params (int productId, int quantity)[] lines) => new PlaceOrderCommand
        {
            UserId = UserId,
            IdempotencyKey = key,
            Items = lines.Select(l => new OrderLine { ProductId = l.productId, Quantity = l.quantity }).ToList(),
            Payment = Tarjeta("visa", "4242")
        };

        private static PaymentInfo Tarjeta(string brand, string last4) => new PaymentInfo { Method = "card", CardBrand = brand, CardLast4 = last4 };

        private async Task<int> OrderCount() => (await _orders.GetByUserAsync(UserId)).Count;

        [Fact]
        public async Task CreatesOrder_WithServerPricesAndTax()
        {
            // Producto 1 = 4809.96, producto 3 = 924.96 (catálogo del servidor)
            var result = await _handler.Handle(Command("key-00000001", (1, 1), (3, 2)), CancellationToken.None);

            result.IsReplay.Should().BeFalse();
            result.Order.Subtotal.Should().Be(4809.96m + 924.96m * 2);
            result.Order.Tax.Should().Be(665.99m);
            result.Order.Total.Should().Be(result.Order.Subtotal + result.Order.Tax);
            result.Order.OrderNumber.Should().StartWith("ORD-");
            result.Order.Items.Should().HaveCount(2);
        }

        [Fact]
        public async Task SameKeySameOrder_ReturnsOriginal_WithoutChargingAgain()
        {
            var first = await _handler.Handle(Command("key-retry-01", (2, 1)), CancellationToken.None);
            var retry = await _handler.Handle(Command("key-retry-01", (2, 1)), CancellationToken.None);

            retry.IsReplay.Should().BeTrue();
            retry.Order.Id.Should().Be(first.Order.Id);
            (await OrderCount()).Should().Be(1);
        }

        [Fact]
        public async Task SameKey_ItemsInDifferentOrder_IsStillTheSameRequest()
        {
            await _handler.Handle(Command("key-order-01", (1, 1), (2, 1)), CancellationToken.None);

            var retry = await _handler.Handle(Command("key-order-01", (2, 1), (1, 1)), CancellationToken.None);

            retry.IsReplay.Should().BeTrue();
        }

        [Fact]
        public async Task SameKeyDifferentOrder_IsRejected()
        {
            await _handler.Handle(Command("key-reuse-01", (1, 1)), CancellationToken.None);

            var act = () => _handler.Handle(Command("key-reuse-01", (2, 1)), CancellationToken.None);

            await act.Should().ThrowAsync<IdempotencyKeyMismatchException>();
            (await OrderCount()).Should().Be(1);
        }

        [Fact]
        public async Task ProductAlreadyPurchased_WithNewKey_IsRejected()
        {
            await _handler.Handle(Command("key-first-01", (4, 1)), CancellationToken.None);

            var act = () => _handler.Handle(Command("key-second-1", (4, 1), (5, 1)), CancellationToken.None);

            var ex = (await act.Should().ThrowAsync<ConflictException>()).Which;
            ex.Details.Should().ContainSingle().Which.Should().StartWith("4:");
            (await OrderCount()).Should().Be(1);
        }

        [Fact]
        public async Task OtherUser_CanBuyTheSameProduct()
        {
            await _handler.Handle(Command("key-user1-01", (1, 1)), CancellationToken.None);

            var otherUser = Command("key-user2-01", (1, 1));
            otherUser.UserId = 2;
            var result = await _handler.Handle(otherUser, CancellationToken.None);

            result.IsReplay.Should().BeFalse();
        }

        [Fact]
        public async Task DoubleClick_TenSimultaneousRequestsWithSameKey_CreateOneOrder()
        {
            var requests = Enumerable.Range(0, 10)
                .Select(_ => Task.Run(() => _handler.Handle(Command("key-double-01", (6, 1)), CancellationToken.None)));

            var results = await Task.WhenAll(requests);

            results.Count(r => !r.IsReplay).Should().Be(1);
            results.Select(r => r.Order.Id).Distinct().Should().ContainSingle();
            (await OrderCount()).Should().Be(1);
        }

        [Fact]
        public async Task TwoTabs_SimultaneousRequestsWithDifferentKeys_OnlyOneBuysTheProduct()
        {
            var tabA = Task.Run(() => _handler.Handle(Command("key-tab-a-01", (7, 1)), CancellationToken.None));
            var tabB = Task.Run(() => _handler.Handle(Command("key-tab-b-01", (7, 1)), CancellationToken.None));

            var outcomes = await Task.WhenAll(
                tabA.ContinueWith(t => t.IsCompletedSuccessfully),
                tabB.ContinueWith(t => t.IsCompletedSuccessfully));

            outcomes.Count(ok => ok).Should().Be(1);
            (await OrderCount()).Should().Be(1);
        }

        [Fact]
        public async Task EmptyOrder_IsRejected()
        {
            var act = () => _handler.Handle(Command("key-empty-01"), CancellationToken.None);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(100)]
        public async Task InvalidQuantity_IsRejected(int quantity)
        {
            var act = () => _handler.Handle(Command("key-qty-0001", (1, quantity)), CancellationToken.None);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task UnknownProduct_IsRejected()
        {
            var act = () => _handler.Handle(Command("key-unknown1", (999, 1)), CancellationToken.None);

            var ex = (await act.Should().ThrowAsync<ValidationException>()).Which;
            ex.Errors.Values.SelectMany(v => v).Should().Contain(e => e.Contains("999"));
        }

        [Fact]
        public async Task QuantityAboveStock_IsRejected()
        {
            // El producto 10 (Canon EOS R5) tiene 5 unidades
            var act = () => _handler.Handle(Command("key-stock-01", (10, 6)), CancellationToken.None);

            var ex = (await act.Should().ThrowAsync<ValidationException>()).Which;
            ex.Errors.Values.SelectMany(v => v).Should().Contain(e => e.Contains("Only 5 units"));
        }

        [Fact]
        public async Task PaidOrder_DecreasesStock()
        {
            // Canon EOS R5 (10) tiene 5 unidades
            await _handler.Handle(Command("key-stock-dec", (10, 2)), CancellationToken.None);

            (await Stock(10)).Should().Be(3);
        }

        [Fact]
        public async Task Retry_DoesNotDecreaseStockTwice()
        {
            await _handler.Handle(Command("key-stock-rep", (10, 2)), CancellationToken.None);
            await _handler.Handle(Command("key-stock-rep", (10, 2)), CancellationToken.None);

            (await Stock(10)).Should().Be(3);
        }

        [Fact]
        public async Task SecondBuyer_CannotExceedRemainingStock()
        {
            await _handler.Handle(Command("key-buyer-a01", (10, 4)), CancellationToken.None);
            var otroUsuario = Command("key-buyer-b01", (10, 2));
            otroUsuario.UserId = 2;

            var act = () => _handler.Handle(otroUsuario, CancellationToken.None);

            var ex = (await act.Should().ThrowAsync<ValidationException>()).Which;
            ex.Errors.Values.SelectMany(v => v).Should().Contain(e => e.Contains("Only 1 units"));
        }

        [Fact]
        public async Task RejectedOrder_DoesNotChangeStock()
        {
            var act = () => _handler.Handle(Command("key-stock-bad", (10, 1), (999, 1)), CancellationToken.None);
            await act.Should().ThrowAsync<ValidationException>();

            (await Stock(10)).Should().Be(5);
        }

        [Fact]
        public async Task CardPayment_StoresOnlyBrandAndLast4_AndIsPaid()
        {
            var result = await _handler.Handle(Command("key-pay-card", (1, 1)), CancellationToken.None);

            result.Order.PaymentMethod.Should().Be("card");
            result.Order.CardBrand.Should().Be("visa");
            result.Order.CardLast4.Should().Be("4242");
            result.Order.PaymentStatus.Should().Be("paid");
        }

        [Fact]
        public async Task YapePayment_IsPaid_WithoutCardData()
        {
            var command = Command("key-pay-yape", (2, 1));
            command.Payment = new PaymentInfo { Method = "yape", CardLast4 = "1234" };

            var result = await _handler.Handle(command, CancellationToken.None);

            result.Order.PaymentStatus.Should().Be("paid");
            result.Order.CardLast4.Should().BeNull();
        }

        [Fact]
        public async Task CashOnDelivery_IsPending()
        {
            var command = Command("key-pay-cash", (3, 1));
            command.Payment = new PaymentInfo { Method = "cash_on_delivery" };

            var result = await _handler.Handle(command, CancellationToken.None);

            result.Order.PaymentMethod.Should().Be("cash_on_delivery");
            result.Order.PaymentStatus.Should().Be("pending");
        }

        [Theory]
        [InlineData(null, null, null)]                    // sin forma de pago
        [InlineData("bitcoin", null, null)]               // método no soportado
        [InlineData("card", "discover", "4242")]          // marca no soportada
        [InlineData("card", "visa", "4242424242424242")]  // número completo: nunca se acepta
        [InlineData("card", "visa", "42a2")]              // últimos 4 no numéricos
        public async Task InvalidPayment_IsRejected(string? method, string? brand, string? last4)
        {
            var command = Command("key-pay-bad1", (4, 1));
            command.Payment = method == null ? null : new PaymentInfo { Method = method, CardBrand = brand, CardLast4 = last4 };

            var act = () => _handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<ValidationException>();
            (await OrderCount()).Should().Be(0);
        }

        [Fact]
        public async Task DeclinedCard_CreatesNoOrder_AndKeepsStock()
        {
            var command = Command("key-pay-decl", (10, 1));
            command.Payment = Tarjeta("visa", ShoppingCartApi.Infrastructure.Payments.DemoPaymentProcessor.DeclinedTestCardLast4);

            var act = () => _handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<PaymentDeclinedException>();
            (await OrderCount()).Should().Be(0);
            (await Stock(10)).Should().Be(5);
        }

        [Fact]
        public async Task SameKey_WithAnotherPaymentMethod_IsRejected()
        {
            await _handler.Handle(Command("key-pay-swap", (5, 1)), CancellationToken.None);
            var otraForma = Command("key-pay-swap", (5, 1));
            otraForma.Payment = new PaymentInfo { Method = "yape" };

            var act = () => _handler.Handle(otraForma, CancellationToken.None);

            await act.Should().ThrowAsync<IdempotencyKeyMismatchException>();
        }

        [Fact]
        public async Task Handler_UsesTheInjectedPaymentProcessor()
        {
            // Cualquier pasarela sirve (Stripe, Culqi...): el caso de uso solo conoce la interfaz
            var gateway = new Moq.Mock<IPaymentProcessor>();
            gateway.Setup(g => g.ProcessAsync(It.IsAny<PaymentInfo>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("pending");
            var handler = new PlaceOrderCommandHandler(new InMemoryOrderRepository(), new InMemoryProductRepository(), gateway.Object, new ShoppingCartApi.Infrastructure.Concurrency.InMemoryPaymentLock());

            var result = await handler.Handle(Command("key-gateway01", (1, 1)), CancellationToken.None);

            result.Order.PaymentStatus.Should().Be("pending");
            gateway.Verify(g => g.ProcessAsync(It.Is<PaymentInfo>(p => p.CardLast4 == "4242"), result.Order.Total, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task OutOfStockProduct_IsRejected()
        {
            // El producto 21 (Nintendo Switch OLED) está agotado
            var act = () => _handler.Handle(Command("key-agotado1", (21, 1)), CancellationToken.None);

            var ex = (await act.Should().ThrowAsync<ValidationException>()).Which;
            ex.Errors.Values.SelectMany(v => v).Should().Contain(e => e.Contains("out of stock"));
        }

        [Fact]
        public async Task RepeatedProductInSameRequest_IsRejected()
        {
            var act = () => _handler.Handle(Command("key-repeat-1", (1, 1), (1, 2)), CancellationToken.None);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task FailedValidation_ReleasesTheLock_SoNextPaymentWorks()
        {
            var bad = () => _handler.Handle(Command("key-bad-0001", (999, 1)), CancellationToken.None);
            await bad.Should().ThrowAsync<ValidationException>();

            var result = await _handler.Handle(Command("key-good-001", (8, 1)), CancellationToken.None);

            result.IsReplay.Should().BeFalse();
        }

        [Fact]
        public void Fingerprint_IgnoresOrderOfLines()
        {
            var a = PlaceOrderCommandHandler.BuildFingerprint(new List<OrderLine> { new() { ProductId = 2, Quantity = 1 }, new() { ProductId = 1, Quantity = 3 } });
            var b = PlaceOrderCommandHandler.BuildFingerprint(new List<OrderLine> { new() { ProductId = 1, Quantity = 3 }, new() { ProductId = 2, Quantity = 1 } });

            a.Should().Be("1x3;2x1").And.Be(b);
        }

        [Fact]
        public async Task GetOrders_ReturnsOnlyUserOrders_NewestFirst()
        {
            await _handler.Handle(Command("key-hist-001", (1, 1)), CancellationToken.None);
            await Task.Delay(5);
            await _handler.Handle(Command("key-hist-002", (2, 1)), CancellationToken.None);
            var other = Command("key-hist-003", (3, 1));
            other.UserId = 99;
            await _handler.Handle(other, CancellationToken.None);

            var orders = await new GetOrdersQueryHandler(_orders).Handle(new GetOrdersQuery { UserId = UserId }, CancellationToken.None);

            orders.Should().HaveCount(2);
            orders[0].Items[0].ProductId.Should().Be(2);
        }
    }

    public class OrdersControllerTests
    {
        private const string ValidKey = "3f1c2b9e-1111-4c2d-9a7b-000000000001";

        private readonly Mock<IMediator> _mediator = new Mock<IMediator>();
        private readonly OrdersController _controller;

        public OrdersControllerTests()
        {
            _controller = new OrdersController(_mediator.Object, new OrderTracker(TimeProvider.System, new OrderTrackingOptions()));
            SetUser(new Claim(ClaimTypes.NameIdentifier, "1"));
        }

        private void SetUser(params Claim[] claims)
        {
            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "mock")) }
            };
        }

        private static PlaceOrderRequest Request() => new PlaceOrderRequest
        {
            Items = new List<OrderLine> { new OrderLine { ProductId = 1, Quantity = 1 } }
        };

        private static Order SampleOrder() => new Order
        {
            OrderNumber = "ORD-TEST",
            UserId = 1,
            Items = new List<OrderItem> { new OrderItem { ProductId = 1, Name = "Laptop", UnitPrice = 10m, Quantity = 2 } },
            Subtotal = 20m,
            Tax = 2m,
            Total = 22m
        };

        private void MediatorReturns(PlaceOrderResult result) =>
            _mediator.Setup(m => m.Send(It.IsAny<PlaceOrderCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);

        private void MediatorThrows(System.Exception ex) =>
            _mediator.Setup(m => m.Send(It.IsAny<PlaceOrderCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(ex);

        private static ObjectResult AsObject(IActionResult result, int status)
        {
            var obj = result.Should().BeAssignableTo<ObjectResult>().Subject;
            obj.StatusCode.Should().Be(status);
            return obj;
        }

        [Fact]
        public async Task NewOrder_Returns201_WithOrder()
        {
            MediatorReturns(new PlaceOrderResult(SampleOrder(), IsReplay: false));

            var result = await _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            var body = AsObject(result, StatusCodes.Status201Created).Value.Should().BeOfType<ApiResponse<OrderResponse>>().Subject;
            body.Data!.Total.Should().Be(22m);
            body.Data.Items[0].Subtotal.Should().Be(20m);
            body.Data.Tracking.Status.Should().Be(OrderStatuses.Confirmed);
            body.Data.Tracking.Steps.Should().HaveCount(4);
            _controller.Response.Headers.ContainsKey(OrdersController.ReplayedHeader).Should().BeFalse();
        }

        [Fact]
        public async Task Replay_Returns200_AndMarksHeader()
        {
            MediatorReturns(new PlaceOrderResult(SampleOrder(), IsReplay: true));

            var result = await _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            AsObject(result, StatusCodes.Status200OK);
            _controller.Response.Headers[OrdersController.ReplayedHeader].ToString().Should().Be("true");
        }

        [Fact]
        public async Task CommandUsesUserFromToken_AndKeyFromHeader()
        {
            PlaceOrderCommand? sent = null;
            _mediator.Setup(m => m.Send(It.IsAny<PlaceOrderCommand>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<PlaceOrderResult>, CancellationToken>((c, _) => sent = (PlaceOrderCommand)c)
                .ReturnsAsync(new PlaceOrderResult(SampleOrder(), false));

            await _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            sent!.UserId.Should().Be(1);
            sent.IdempotencyKey.Should().Be(ValidKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("short")]
        public async Task MissingOrInvalidKey_Returns400_WithoutCallingMediator(string? key)
        {
            var result = await _controller.PlaceOrder(key, Request(), CancellationToken.None);

            AsObject(result, StatusCodes.Status400BadRequest);
            _mediator.Verify(m => m.Send(It.IsAny<PlaceOrderCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task KeyTooLong_Returns400()
        {
            var result = await _controller.PlaceOrder(new string('k', 101), Request(), CancellationToken.None);

            AsObject(result, StatusCodes.Status400BadRequest);
        }

        [Fact]
        public async Task NullItems_AreSentAsEmptyList()
        {
            PlaceOrderCommand? sent = null;
            _mediator.Setup(m => m.Send(It.IsAny<PlaceOrderCommand>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<PlaceOrderResult>, CancellationToken>((c, _) => sent = (PlaceOrderCommand)c)
                .ReturnsAsync(new PlaceOrderResult(SampleOrder(), false));

            await _controller.PlaceOrder(ValidKey, new PlaceOrderRequest { Items = null! }, CancellationToken.None);

            sent!.Items.Should().BeEmpty();
        }

        [Fact]
        public async Task ValidationError_ReachesTheMiddleware()
        {
            MediatorThrows(new ValidationException(new[] { "Product 999 does not exist." }));

            var act = () => _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task AlreadyPurchased_ReachesTheMiddleware()
        {
            MediatorThrows(new ConflictException("already purchased", new[] { "1: Laptop" }));

            var act = () => _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            await act.Should().ThrowAsync<ConflictException>();
        }

        [Fact]
        public async Task DeclinedCard_ReachesTheMiddleware()
        {
            MediatorThrows(new PaymentDeclinedException("The card was declined."));

            var act = () => _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            await act.Should().ThrowAsync<PaymentDeclinedException>();
        }

        [Fact]
        public async Task PaymentIsPassedToCommand_AndReturnedInResponse()
        {
            PlaceOrderCommand? sent = null;
            var order = SampleOrder();
            order.PaymentMethod = "card";
            order.CardBrand = "mastercard";
            order.CardLast4 = "4444";
            _mediator.Setup(m => m.Send(It.IsAny<PlaceOrderCommand>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<PlaceOrderResult>, CancellationToken>((c, _) => sent = (PlaceOrderCommand)c)
                .ReturnsAsync(new PlaceOrderResult(order, false));
            var request = Request();
            request.Payment = new PaymentInfo { Method = "card", CardBrand = "mastercard", CardLast4 = "4444" };

            var result = await _controller.PlaceOrder(ValidKey, request, CancellationToken.None);

            sent!.Payment!.CardLast4.Should().Be("4444");
            var body = AsObject(result, StatusCodes.Status201Created).Value.Should().BeOfType<ApiResponse<OrderResponse>>().Subject;
            body.Data!.CardBrand.Should().Be("mastercard");
            body.Data.PaymentStatus.Should().Be("paid");
        }

        [Fact]
        public async Task KeyReusedWithOtherOrder_ReachesTheMiddleware()
        {
            MediatorThrows(new IdempotencyKeyMismatchException());

            var act = () => _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            await act.Should().ThrowAsync<IdempotencyKeyMismatchException>();
        }

        [Fact]
        public async Task PlaceOrder_WithoutUserId_Returns401()
        {
            SetUser(new Claim("other", "x"));

            var result = await _controller.PlaceOrder(ValidKey, Request(), CancellationToken.None);

            AsObject(result, StatusCodes.Status401Unauthorized);
        }

        [Fact]
        public async Task GetOrders_Returns200_WithUserOrders()
        {
            _mediator.Setup(m => m.Send(It.Is<GetOrdersQuery>(q => q.UserId == 1), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Order> { SampleOrder() });

            var result = await _controller.GetOrders(CancellationToken.None);

            var body = AsObject(result, StatusCodes.Status200OK).Value.Should().BeOfType<ApiResponse<List<OrderResponse>>>().Subject;
            body.Data.Should().ContainSingle().Which.OrderNumber.Should().Be("ORD-TEST");
        }

        [Fact]
        public async Task GetOrders_WithoutUserId_Returns401()
        {
            SetUser(new Claim("other", "x"));

            var result = await _controller.GetOrders(CancellationToken.None);

            AsObject(result, StatusCodes.Status401Unauthorized);
        }
    }
}
