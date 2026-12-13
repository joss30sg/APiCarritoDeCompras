using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Application.UseCases.PlaceOrder
{
    /// <summary>
    /// Pasarela de pago. El caso de uso solo depende de esta interfaz: para cobrar con Stripe,
    /// Culqi o Mercado Pago se agrega otra implementación sin tocar PlaceOrderCommandHandler.
    /// </summary>
    public interface IPaymentProcessor
    {
        /// <summary>
        /// Cobra o registra el pago. Devuelve "paid" o "pending".
        /// Lanza PaymentDeclinedException si la pasarela rechaza el cobro.
        /// </summary>
        Task<string> ProcessAsync(PaymentInfo payment, decimal amount, CancellationToken cancellationToken);
    }
}
