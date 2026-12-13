using MediatR;
using ShoppingCartApi.Domain.Interfaces;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Domain.Specifications;

namespace ShoppingCartApi.Application.UseCases.AddProductToCart
{
    /// <summary>
    /// Manejador del Comando de Agregar Producto al Carrito
    /// Ejecuta la logica para agregar un producto al carrito
    /// </summary>
    /// <remarks>
    /// Patron: CQRS Handler Pattern
    /// Flujo:
    /// 1. Obtiene o crea carrito
    /// 2. Valida que el producto existe
    /// 3. Valida atributos con ProductAttributeValidationSpecification
    /// 4. Agrega producto al carrito
    /// 5. Persiste cambios
    /// </remarks>
    public class AddProductToCartCommandHandler : IRequestHandler<AddProductToCartCommand>
    {
        private readonly IShoppingCartRepository _shoppingCartRepository;
        private readonly IProductRepository _productRepository;

        public AddProductToCartCommandHandler(IShoppingCartRepository shoppingCartRepository, IProductRepository productRepository)
        {
            _shoppingCartRepository = shoppingCartRepository;
            _productRepository = productRepository;
        }

        /// <summary>
        /// Ejecuta el comando de agregar producto
        /// </summary>
        public async Task Handle(AddProductToCartCommand request, CancellationToken cancellationToken)
        {
            var cart = await _shoppingCartRepository.GetByIdAsync(request.CartId);
            if (cart == null)
            {
                // El ID del carrito es el del usuario dueño
                cart = new ShoppingCart { Id = request.CartId, UserId = request.CartId };
            }

            var product = await _productRepository.GetByIdAsync(request.ProductId);
            if (product == null)
            {
                throw new NotFoundException($"Product with ID {request.ProductId} not found.");
            }

            // Sin stock no se agrega; tampoco cantidades que el stock no cubre
            var enCarrito = cart.Items.FirstOrDefault(i => i.ProductId == product.Id)?.Quantity ?? 0;
            if (product.Stock <= 0)
            {
                throw new ValidationException(new[] { $"{product.Name} is out of stock." });
            }
            if (request.Quantity < 1 || enCarrito + request.Quantity > product.Stock)
            {
                throw new ValidationException(new[] { $"Only {product.Stock} units of {product.Name} are available." });
            }

            var validationSpec = new ProductAttributeValidationSpecification(product, request.SelectedAttributeGroups);
            var errors = validationSpec.Validate();
            if (errors.Any())
            {
                throw new ValidationException(errors);
            }

            cart.AddItem(product, request.Quantity);
            await _shoppingCartRepository.SaveAsync(cart);
        }

    }
}
