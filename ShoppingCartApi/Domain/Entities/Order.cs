using System;
using System.Collections.Generic;

namespace ShoppingCartApi.Domain.Entities
{
    public class Order
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string OrderNumber { get; set; } = string.Empty;
        public int UserId { get; set; }

        // Se guarda la clave con la orden para reconocer los reintentos del mismo pago.
        public string IdempotencyKey { get; set; } = string.Empty;

        // Pedido y forma de pago en texto ("1x2;3x1|card:visa:4242"), para detectar
        // si alguien reutiliza la clave con un pedido distinto.
        public string RequestFingerprint { get; set; } = string.Empty;

        public List<OrderItem> Items { get; set; } = new List<OrderItem>();

        // Forma de pago. De la tarjeta solo se guardan la marca y los últimos 4 dígitos.
        public string PaymentMethod { get; set; } = string.Empty;
        public string? CardBrand { get; set; }
        public string? CardLast4 { get; set; }

        // "paid" o "pending" (pago contra entrega)
        public string PaymentStatus { get; set; } = "paid";

        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public static class PaymentMethods
    {
        public const string Card = "card";
        public const string Yape = "yape";
        public const string CashOnDelivery = "cash_on_delivery";

        public static readonly string[] All = { Card, Yape, CashOnDelivery };
        public static readonly string[] CardBrands = { "visa", "mastercard", "amex" };
    }

    public class OrderItem
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public string? ImageUrl { get; set; }
        public decimal Subtotal => UnitPrice * Quantity;
    }
}
