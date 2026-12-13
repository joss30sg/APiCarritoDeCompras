using ShoppingCartApi.Application.UseCases.PlaceOrder;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Infrastructure.Concurrency
{
    // Lock dentro de un solo proceso. Con varias instancias haría falta uno distribuido
    // (Redis, Azure Blob lease) o un índice único (UserId, IdempotencyKey) en la base de datos.
    public sealed class InMemoryPaymentLock : IPaymentLock
    {
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

        public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
        {
            await _semaphore.WaitAsync(cancellationToken);
            return new Releaser(_semaphore);
        }

        private sealed class Releaser : IDisposable
        {
            private SemaphoreSlim? _semaphore;

            public Releaser(SemaphoreSlim semaphore) => _semaphore = semaphore;

            // Liberar dos veces no hace nada
            public void Dispose() => Interlocked.Exchange(ref _semaphore, null)?.Release();
        }
    }
}
