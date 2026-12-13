using FluentAssertions;
using ShoppingCartApi.Application.Services;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Presentation.Models;
using System;
using System.Linq;

namespace ShoppingCartApi.Tests
{
    public class OrderTrackingTests
    {
        private static readonly DateTime Bought = new DateTime(2026, 12, 22, 15, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Step = TimeSpan.FromMinutes(2);

        private sealed class FixedClock : TimeProvider
        {
            private readonly DateTimeOffset _now;
            public FixedClock(DateTime nowUtc) => _now = new DateTimeOffset(nowUtc);
            public override DateTimeOffset GetUtcNow() => _now;
        }

        [Theory]
        [InlineData(0, OrderStatuses.Confirmed)]
        [InlineData(1, OrderStatuses.Confirmed)]
        [InlineData(2, OrderStatuses.Preparing)]
        [InlineData(5, OrderStatuses.Shipped)]
        [InlineData(6, OrderStatuses.Delivered)]
        [InlineData(600, OrderStatuses.Delivered)]
        public void Status_AdvancesWithTime(int minutesLater, string expected)
        {
            var tracking = OrderTracking.For(Bought, Bought.AddMinutes(minutesLater), Step);

            tracking.Status.Should().Be(expected);
        }

        [Fact]
        public void Steps_FollowTheFlow_WithTheirTimes()
        {
            var tracking = OrderTracking.For(Bought, Bought.AddMinutes(3), Step);

            tracking.Steps.Select(s => s.Status).Should().Equal(OrderStatuses.Flow);
            tracking.Steps.Select(s => s.AtUtc).Should().Equal(Bought, Bought.AddMinutes(2), Bought.AddMinutes(4), Bought.AddMinutes(6));
            tracking.Steps.Select(s => s.Completed).Should().Equal(true, true, false, false);
            tracking.EstimatedDeliveryUtc.Should().Be(Bought.AddMinutes(6));
            tracking.IsDelivered.Should().BeFalse();
        }

        [Fact]
        public void ClockBehindPurchase_StaysConfirmed()
        {
            var tracking = OrderTracking.For(Bought, Bought.AddSeconds(-5), Step);

            tracking.Status.Should().Be(OrderStatuses.Confirmed);
        }

        [Fact]
        public void NonPositiveStep_IsRejected()
        {
            var act = () => OrderTracking.For(Bought, Bought, TimeSpan.Zero);

            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void Tracker_UsesInjectedClockAndStep()
        {
            var tracker = new OrderTracker(new FixedClock(Bought.AddSeconds(30)), new OrderTrackingOptions { StepDuration = TimeSpan.FromSeconds(10) });

            var tracking = tracker.Track(new Order { CreatedAtUtc = Bought });

            tracking.Status.Should().Be(OrderStatuses.Delivered);
        }

        [Fact]
        public void CashOnDelivery_IsPaidOnceDelivered()
        {
            var order = new Order { CreatedAtUtc = Bought, PaymentMethod = PaymentMethods.CashOnDelivery, PaymentStatus = "pending" };

            var onTheWay = OrderResponse.From(order, OrderTracking.For(Bought, Bought.AddMinutes(4), Step));
            var delivered = OrderResponse.From(order, OrderTracking.For(Bought, Bought.AddMinutes(6), Step));

            onTheWay.PaymentStatus.Should().Be("pending");
            onTheWay.Tracking.Status.Should().Be(OrderStatuses.Shipped);
            delivered.PaymentStatus.Should().Be("paid");
            delivered.Tracking.Steps.Should().HaveCount(4).And.OnlyContain(s => s.Completed);
        }
    }
}
