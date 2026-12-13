using MediatR;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Application.UseCases.PlaceOrder
{
    public class OrderLine
    {
        /// <example>1</example>
        public int ProductId { get; set; }

        /// <summary>Entre 1 y 99.</summary>
        /// <example>1</example>
        public int Quantity { get; set; }
    }

    public class PlaceOrderCommand : IRequest<PlaceOrderResult>
    {
        public int UserId { get; set; }
        public string IdempotencyKey { get; set; } = string.Empty;
        public List<OrderLine> Items { get; set; } = new List<OrderLine>();
        public PaymentInfo? Payment { get; set; }
    }

    // IsReplay = true cuando la orden ya existía con esa clave y no se volvió a cobrar.
    public record PlaceOrderResult(Order Order, bool IsReplay);

    public class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, PlaceOrderResult>
    {
        public const decimal TaxRate = 0.10m;
        public const int MaxQuantityPerProduct = 99;

        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly IPaymentProcessor _paymentProcessor;
        private readonly IPaymentLock _paymentLock;

        public PlaceOrderCommandHandler(
            IOrderRepository orderRepository,
            IProductRepository productRepository,
            IPaymentProcessor paymentProcessor,
            IPaymentLock paymentLock)
        {
            _paymentLock = paymentLock;
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _paymentProcessor = paymentProcessor;
        }

        public async Task<PlaceOrderResult> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
        {
            var fingerprint = BuildFingerprint(request.Items) + "|" + PaymentRules.Fingerprint(request.Payment);

            // Un pago a la vez: dos peticiones simultáneas no pueden validar y crear dos órdenes
            var lease = await _paymentLock.AcquireAsync(cancellationToken);
            try
            {
                // Misma clave: es un reintento y se devuelve la orden que ya existe.
                var previous = await _orderRepository.GetByIdempotencyKeyAsync(request.UserId, request.IdempotencyKey);
                if (previous != null)
                {
                    if (previous.RequestFingerprint != fingerprint)
                    {
                        throw new IdempotencyKeyMismatchException();
                    }
                    return new PlaceOrderResult(previous, IsReplay: true);
                }

                var payment = PaymentRules.Validate(request.Payment);
                var items = await BuildOrderItemsAsync(request.Items);
                await EnsureNotPurchasedBeforeAsync(request.UserId, items);

                var subtotal = items.Sum(i => i.Subtotal);
                var tax = Math.Round(subtotal * TaxRate, 2, MidpointRounding.AwayFromZero);

                // La pasarela decide: cobra, deja pendiente o rechaza (PaymentDeclinedException)
                var paymentStatus = await _paymentProcessor.ProcessAsync(payment, subtotal + tax, cancellationToken);
                var order = new Order
                {
                    OrderNumber = $"ORD-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
                    UserId = request.UserId,
                    IdempotencyKey = request.IdempotencyKey,
                    RequestFingerprint = fingerprint,
                    PaymentMethod = payment.Method,
                    CardBrand = payment.CardBrand,
                    CardLast4 = payment.CardLast4,
                    PaymentStatus = paymentStatus,
                    Items = items,
                    Subtotal = subtotal,
                    Tax = tax,
                    Total = subtotal + tax
                };

                await _orderRepository.AddAsync(order);

                // Lo vendido sale del stock: el siguiente comprador ve las unidades que quedan
                foreach (var item in items)
                {
                    await _productRepository.DecreaseStockAsync(item.ProductId, item.Quantity);
                }
                return new PlaceOrderResult(order, IsReplay: false);
            }
            finally
            {
                lease.Dispose();
            }
        }

        private async Task<List<OrderItem>> BuildOrderItemsAsync(List<OrderLine> lines)
        {
            if (lines.Count == 0)
            {
                throw new ValidationException(new[] { "The order must contain at least one product." });
            }

            var errors = new List<string>();

            var repeated = lines.GroupBy(l => l.ProductId).Where(g => g.Count() > 1).Select(g => g.Key);
            foreach (var productId in repeated)
            {
                errors.Add($"Product {productId} is repeated; send it once with the total quantity.");
            }

            var items = new List<OrderItem>();
            foreach (var line in lines)
            {
                if (line.Quantity < 1 || line.Quantity > MaxQuantityPerProduct)
                {
                    errors.Add($"Quantity for product {line.ProductId} must be between 1 and {MaxQuantityPerProduct}.");
                    continue;
                }

                var product = await _productRepository.GetByIdAsync(line.ProductId);
                if (product == null)
                {
                    errors.Add($"Product {line.ProductId} does not exist.");
                    continue;
                }

                if (product.Stock <= 0)
                {
                    errors.Add($"{product.Name} is out of stock.");
                    continue;
                }

                if (line.Quantity > product.Stock)
                {
                    errors.Add($"Only {product.Stock} units of {product.Name} are available.");
                    continue;
                }

                // El precio sale del catálogo, no de lo que manda el cliente.
                items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Name = product.Name,
                    UnitPrice = product.Price,
                    Quantity = line.Quantity,
                    ImageUrl = product.ImageUrl
                });
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
            return items;
        }

        private async Task EnsureNotPurchasedBeforeAsync(int userId, List<OrderItem> items)
        {
            var previousOrders = await _orderRepository.GetByUserAsync(userId);
            var purchasedIds = previousOrders.SelectMany(o => o.Items).Select(i => i.ProductId).ToHashSet();

            var alreadyPurchased = items
                .Where(i => purchasedIds.Contains(i.ProductId))
                .Select(i => $"{i.ProductId}: {i.Name}")
                .ToList();

            if (alreadyPurchased.Count > 0)
            {
                throw new ConflictException("Some products were already purchased and cannot be bought again.", alreadyPurchased);
            }
        }

        // Se ordena por producto para que el orden de las líneas no cambie el resultado.
        public static string BuildFingerprint(IEnumerable<OrderLine> lines) =>
            string.Join(";", lines.OrderBy(l => l.ProductId).ThenBy(l => l.Quantity).Select(l => $"{l.ProductId}x{l.Quantity}"));
    }
}
