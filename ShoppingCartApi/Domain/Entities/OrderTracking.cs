using System;
using System.Collections.Generic;
using System.Linq;

namespace ShoppingCartApi.Domain.Entities
{
    public static class OrderStatuses
    {
        public const string Confirmed = "confirmed";
        public const string Preparing = "preparing";
        public const string Shipped = "shipped";
        public const string Delivered = "delivered";

        public static readonly string[] Flow = { Confirmed, Preparing, Shipped, Delivered };
    }

    public sealed class TrackingStep
    {
        public string Status { get; init; } = string.Empty;

        // Hora real si ya ocurrió; si no, la hora estimada.
        public DateTime AtUtc { get; init; }
        public bool Completed { get; init; }
    }

    public sealed class OrderTracking
    {
        public string Status { get; init; } = OrderStatuses.Confirmed;
        public DateTime EstimatedDeliveryUtc { get; init; }
        public IReadOnlyList<TrackingStep> Steps { get; init; } = Array.Empty<TrackingStep>();

        public bool IsDelivered => Status == OrderStatuses.Delivered;

        // Cada etapa dura lo mismo desde la compra: confirmado, preparando, en camino y entregado.
        // Una tienda real recibiría estos cambios del almacén o de la empresa de envíos.
        public static OrderTracking For(DateTime createdAtUtc, DateTime nowUtc, TimeSpan stepDuration)
        {
            if (stepDuration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(stepDuration), "Step duration must be positive.");

            var steps = OrderStatuses.Flow
                .Select((status, index) =>
                {
                    var at = createdAtUtc + TimeSpan.FromTicks(stepDuration.Ticks * index);
                    return new TrackingStep { Status = status, AtUtc = at, Completed = at <= nowUtc };
                })
                .ToList();

            return new OrderTracking
            {
                Status = steps.Last(s => s.Completed || s.Status == OrderStatuses.Confirmed).Status,
                EstimatedDeliveryUtc = steps[^1].AtUtc,
                Steps = steps
            };
        }
    }
}
