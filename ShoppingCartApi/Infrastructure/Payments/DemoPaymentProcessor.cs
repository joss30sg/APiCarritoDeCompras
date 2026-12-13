using ShoppingCartApi.Application.UseCases.PlaceOrder;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Exceptions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Infrastructure.Payments
{
    /// <summary>
    /// Pasarela simulada para la demo: no cobra nada y solo acepta las tarjetas de prueba,
    /// para que nadie use una tarjeta real en el sitio público.
    /// La terminada en 0002 se rechaza, como las tarjetas de prueba de las pasarelas reales.
    /// </summary>
    public class DemoPaymentProcessor : IPaymentProcessor
    {
        public const string DeclinedTestCardLast4 = "0002";

        // Marca y últimos 4 dígitos de las tarjetas de prueba (el servidor nunca recibe el número completo).
        public static readonly IReadOnlySet<(string Brand, string Last4)> TestCards = new HashSet<(string, string)>
        {
            ("visa", "4242"),                  // 4242 4242 4242 4242
            ("mastercard", "4444"),            // 5555 5555 5555 4444
            ("amex", "0005"),                  // 3782 822463 10005
            ("visa", DeclinedTestCardLast4)    // 4000 0000 0000 0002 (rechazada)
        };

        public Task<string> ProcessAsync(PaymentInfo payment, decimal amount, CancellationToken cancellationToken)
        {
            if (payment.Method == PaymentMethods.Card)
            {
                if (!TestCards.Contains((payment.CardBrand ?? string.Empty, payment.CardLast4 ?? string.Empty)))
                {
                    throw new ValidationException(new[] { "This is a demo store: use one of the test cards. No real card is accepted." });
                }

                if (payment.CardLast4 == DeclinedTestCardLast4)
                {
                    throw new PaymentDeclinedException("The card was declined. No charge was made; try another card.");
                }
            }

            // Contra entrega se paga al recibir; tarjeta y Yape quedan pagados al instante
            return Task.FromResult(payment.Method == PaymentMethods.CashOnDelivery ? "pending" : "paid");
        }
    }
}
