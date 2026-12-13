using System;
using ShoppingCartApi.Domain.Entities;

namespace ShoppingCartApi.Application.Services
{
    public interface IOrderTracker
    {
        OrderTracking Track(Order order);
    }

    public sealed class OrderTrackingOptions
    {
        // En la demo cada etapa dura pocos minutos para ver avanzar el pedido.
        public TimeSpan StepDuration { get; init; } = TimeSpan.FromMinutes(2);
    }

    public sealed class OrderTracker : IOrderTracker
    {
        private readonly TimeProvider _clock;
        private readonly OrderTrackingOptions _options;

        public OrderTracker(TimeProvider clock, OrderTrackingOptions options)
        {
            _clock = clock;
            _options = options;
        }

        public OrderTracking Track(Order order) =>
            OrderTracking.For(order.CreatedAtUtc, _clock.GetUtcNow().UtcDateTime, _options.StepDuration);
    }
}
