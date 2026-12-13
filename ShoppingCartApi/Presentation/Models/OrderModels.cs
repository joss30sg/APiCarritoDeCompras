using ShoppingCartApi.Application.UseCases.PlaceOrder;
using ShoppingCartApi.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShoppingCartApi.Presentation.Models
{
    public class PlaceOrderRequest
    {
        /// <summary>Productos y cantidades. El precio lo calcula el servidor.</summary>
        public List<OrderLine> Items { get; set; } = new List<OrderLine>();

        public PaymentInfo? Payment { get; set; }
    }

    public class OrderResponse
    {
        public Guid Id { get; set; }

        /// <example>ORD-20261214-A1B2C3</example>
        public string OrderNumber { get; set; } = string.Empty;

        public List<OrderItemResponse> Items { get; set; } = new List<OrderItemResponse>();
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public DateTime CreatedAtUtc { get; set; }

        /// <example>card</example>
        public string PaymentMethod { get; set; } = string.Empty;
        public string? CardBrand { get; set; }
        public string? CardLast4 { get; set; }

        /// <summary>paid o pending (contra entrega, hasta que se entrega el pedido).</summary>
        public string PaymentStatus { get; set; } = string.Empty;

        /// <summary>Etapas del envío: confirmed, preparing, shipped y delivered.</summary>
        public TrackingResponse Tracking { get; set; } = new TrackingResponse();

        // No expone la clave ni el fingerprint del pedido.
        public static OrderResponse From(Order order, OrderTracking tracking) => new OrderResponse
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            Items = order.Items.Select(i => new OrderItemResponse
            {
                ProductId = i.ProductId,
                Name = i.Name,
                UnitPrice = i.UnitPrice,
                Quantity = i.Quantity,
                Subtotal = i.Subtotal,
                ImageUrl = i.ImageUrl
            }).ToList(),
            Subtotal = order.Subtotal,
            Tax = order.Tax,
            Total = order.Total,
            CreatedAtUtc = order.CreatedAtUtc,
            PaymentMethod = order.PaymentMethod,
            CardBrand = order.CardBrand,
            CardLast4 = order.CardLast4,
            // Contra entrega se cobra al entregar el pedido.
            PaymentStatus = tracking.IsDelivered ? "paid" : order.PaymentStatus,
            Tracking = new TrackingResponse
            {
                Status = tracking.Status,
                EstimatedDeliveryUtc = tracking.EstimatedDeliveryUtc,
                Steps = tracking.Steps
                    .Select(step => new TrackingStepResponse { Status = step.Status, AtUtc = step.AtUtc, Completed = step.Completed })
                    .ToList()
            }
        };
    }

    public class TrackingResponse
    {
        /// <example>preparing</example>
        public string Status { get; set; } = string.Empty;
        public DateTime EstimatedDeliveryUtc { get; set; }
        public List<TrackingStepResponse> Steps { get; set; } = new List<TrackingStepResponse>();
    }

    public class TrackingStepResponse
    {
        public string Status { get; set; } = string.Empty;

        /// <summary>Hora real si ya ocurrió; si no, la estimada.</summary>
        public DateTime AtUtc { get; set; }
        public bool Completed { get; set; }
    }

    public class OrderItemResponse
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal Subtotal { get; set; }
        public string? ImageUrl { get; set; }
    }
}
