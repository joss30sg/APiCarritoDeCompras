using System;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Application.UseCases.PlaceOrder
{
    /// <summary>
    /// Asegura que los pagos se procesen de uno en uno: sin esto, dos peticiones simultáneas
    /// podrían pasar la validación a la vez y crear dos órdenes.
    /// Liberar el lock = desechar (Dispose) el objeto devuelto.
    /// </summary>
    public interface IPaymentLock
    {
        Task<IDisposable> AcquireAsync(CancellationToken cancellationToken);
    }
}
