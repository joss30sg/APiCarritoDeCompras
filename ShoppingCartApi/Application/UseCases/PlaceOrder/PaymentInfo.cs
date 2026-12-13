using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Exceptions;
using System.Collections.Generic;
using System.Linq;

namespace ShoppingCartApi.Application.UseCases.PlaceOrder
{
    public class PaymentInfo
    {
        /// <summary>card, yape o cash_on_delivery.</summary>
        /// <example>card</example>
        public string Method { get; set; } = string.Empty;

        /// <summary>Solo para tarjeta: visa, mastercard o amex.</summary>
        /// <example>visa</example>
        public string? CardBrand { get; set; }

        /// <summary>Solo para tarjeta: los últimos 4 dígitos. El número completo nunca se envía.</summary>
        /// <example>4242</example>
        public string? CardLast4 { get; set; }
    }

    // Reglas de entrada de la forma de pago (qué datos se aceptan), separadas de quién cobra.
    public static class PaymentRules
    {
    // Valida la forma de pago. De una tarjeta solo se aceptan la marca y los últimos 4 dígitos:
    // si llega algo que parece un número completo se rechaza, para no recibir nunca datos de tarjeta.
    public static PaymentInfo Validate(PaymentInfo? payment)
    {
        if (payment == null || string.IsNullOrWhiteSpace(payment.Method))
        {
            throw new ValidationException(new[] { "A payment method is required (card, yape or cash_on_delivery)." });
        }

        var method = payment.Method.Trim().ToLowerInvariant();
        if (!PaymentMethods.All.Contains(method))
        {
            throw new ValidationException(new[] { "Payment method must be card, yape or cash_on_delivery." });
        }

        if (method != PaymentMethods.Card)
        {
            return new PaymentInfo { Method = method };
        }

        var brand = payment.CardBrand?.Trim().ToLowerInvariant();
        var last4 = payment.CardLast4?.Trim();
        var errors = new List<string>();
        if (brand == null || !PaymentMethods.CardBrands.Contains(brand))
        {
            errors.Add("Card brand must be visa, mastercard or amex.");
        }
        if (last4 == null || last4.Length != 4 || !last4.All(char.IsDigit))
        {
            errors.Add("Send only the last 4 digits of the card, never the full number.");
        }
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return new PaymentInfo { Method = method, CardBrand = brand, CardLast4 = last4 };
    }

    public static string Fingerprint(PaymentInfo? payment) =>
        payment == null
            ? "none"
            : $"{payment.Method?.Trim().ToLowerInvariant()}:{payment.CardBrand?.Trim().ToLowerInvariant()}:{payment.CardLast4?.Trim()}";
    }
}
