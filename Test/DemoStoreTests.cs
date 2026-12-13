using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ShoppingCartApi.Application.UseCases.PlaceOrder;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Domain.Interfaces;
using ShoppingCartApi.Infrastructure.Concurrency;
using ShoppingCartApi.Infrastructure.Demo;
using ShoppingCartApi.Infrastructure.Payments;
using ShoppingCartApi.Infrastructure.Repositories;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Tests
{
    // La demo es pública: solo acepta tarjetas de prueba y el stock se repone solo.
    public class DemoStoreTests
    {
        private readonly DemoPaymentProcessor _processor = new DemoPaymentProcessor();

        private static PaymentInfo Card(string brand, string last4) => new PaymentInfo { Method = "card", CardBrand = brand, CardLast4 = last4 };

        [Theory]
        [InlineData("visa", "4242")]
        [InlineData("mastercard", "4444")]
        [InlineData("amex", "0005")]
        public async Task TestCards_AreApproved(string brand, string last4)
        {
            var status = await _processor.ProcessAsync(Card(brand, last4), 100m, CancellationToken.None);

            status.Should().Be("paid");
        }

        [Fact]
        public async Task DeclinedTestCard_IsDeclined()
        {
            var act = () => _processor.ProcessAsync(Card("visa", "0002"), 100m, CancellationToken.None);

            await act.Should().ThrowAsync<PaymentDeclinedException>();
        }

        [Theory]
        [InlineData("visa", "1111")]
        [InlineData("mastercard", "4242")]
        [InlineData("amex", "4444")]
        public async Task OtherCards_AreRejected_BecauseTheStoreIsADemo(string brand, string last4)
        {
            var act = () => _processor.ProcessAsync(Card(brand, last4), 100m, CancellationToken.None);

            (await act.Should().ThrowAsync<ValidationException>()).Which.Message.Should().Contain("test cards");
        }

        [Theory]
        [InlineData("yape", "paid")]
        [InlineData("cash_on_delivery", "pending")]
        public async Task OtherPaymentMethods_DoNotNeedACard(string method, string expected)
        {
            var status = await _processor.ProcessAsync(new PaymentInfo { Method = method }, 100m, CancellationToken.None);

            status.Should().Be(expected);
        }

        [Fact]
        public async Task RealCard_DoesNotCreateTheOrder_NorTouchStock()
        {
            var orders = new InMemoryOrderRepository();
            var products = new InMemoryProductRepository();
            var handler = new PlaceOrderCommandHandler(orders, products, _processor, new InMemoryPaymentLock());
            var stockBefore = (await products.GetByIdAsync(1))!.Stock;

            var act = () => handler.Handle(new PlaceOrderCommand
            {
                UserId = 1,
                IdempotencyKey = "key-real-card-1",
                Items = new List<OrderLine> { new OrderLine { ProductId = 1, Quantity = 1 } },
                Payment = Card("visa", "1881")
            }, CancellationToken.None);

            await act.Should().ThrowAsync<ValidationException>();
            (await orders.GetByUserAsync(1)).Should().BeEmpty();
            (await products.GetByIdAsync(1))!.Stock.Should().Be(stockBefore);
        }

        [Fact]
        public async Task Replenish_RestoresInitialStock_AndKeepsSoldOutProducts()
        {
            var products = new InMemoryProductRepository();
            var initial = (await products.GetByIdAsync(1))!.Stock;
            await products.DecreaseStockAsync(1, initial);

            await products.ReplenishAsync();

            (await products.GetByIdAsync(1))!.Stock.Should().Be(initial);
            (await products.GetByIdAsync(21))!.Stock.Should().Be(0);
        }

        [Fact]
        public async Task Service_ReplenishesPeriodically()
        {
            var replenished = new TaskCompletionSource();
            var replenisher = new Mock<IStockReplenisher>();
            replenisher.Setup(r => r.ReplenishAsync()).Callback(() => replenished.TrySetResult()).Returns(Task.CompletedTask);
            var service = new StockReplenishmentService(replenisher.Object, new DemoOptions { StockResetInterval = TimeSpan.FromMilliseconds(20) },
                TimeProvider.System, NullLogger<StockReplenishmentService>.Instance);

            await service.StartAsync(CancellationToken.None);
            var finished = await Task.WhenAny(replenished.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            await service.StopAsync(CancellationToken.None);

            finished.Should().Be(replenished.Task);
        }

        [Fact]
        public async Task Service_CanBeDisabled()
        {
            var replenisher = new Mock<IStockReplenisher>();
            var service = new StockReplenishmentService(replenisher.Object, new DemoOptions { StockResetInterval = TimeSpan.Zero },
                TimeProvider.System, NullLogger<StockReplenishmentService>.Instance);

            await service.StartAsync(CancellationToken.None);
            await Task.Delay(100);
            await service.StopAsync(CancellationToken.None);

            replenisher.Verify(r => r.ReplenishAsync(), Times.Never);
        }
    }
}
