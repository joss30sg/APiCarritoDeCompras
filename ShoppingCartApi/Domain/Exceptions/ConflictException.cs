using System;
using System.Collections.Generic;

namespace ShoppingCartApi.Domain.Exceptions
{
    // 409: por ejemplo, el producto ya fue comprado.
    public class ConflictException : Exception
    {
        public IReadOnlyList<string> Details { get; }

        public ConflictException(string message, IReadOnlyList<string>? details = null) : base(message)
        {
            Details = details ?? Array.Empty<string>();
        }
    }

    // 402: la pasarela rechazó el pago. No se crea la orden ni cambia el stock.
    public class PaymentDeclinedException : Exception
    {
        public PaymentDeclinedException(string message) : base(message)
        {
        }
    }

    // 422: la misma Idempotency-Key llegó con otro pedido.
    public class IdempotencyKeyMismatchException : Exception
    {
        public IdempotencyKeyMismatchException()
            : base("This Idempotency-Key was already used with a different order. Generate a new key for a new purchase.")
        {
        }
    }
}
