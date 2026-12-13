using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ShoppingCartApi.Application.Services;
using ShoppingCartApi.Application.UseCases.GetOrders;
using ShoppingCartApi.Application.UseCases.PlaceOrder;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Presentation.Helpers;
using ShoppingCartApi.Presentation.Models;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Presentation.Controllers
{
    /// <summary>Órdenes de compra del usuario autenticado.</summary>
    [ApiController]
    [Route("api/v1/orders")]
    [Authorize]
    [Produces("application/json")]
    public class OrdersController : ControllerBase
    {
        public const string IdempotencyKeyHeader = "Idempotency-Key";
        public const string ReplayedHeader = "Idempotent-Replayed";

        private readonly IMediator _mediator;
        private readonly IOrderTracker _tracker;

        public OrdersController(IMediator mediator, IOrderTracker tracker)
        {
            _mediator = mediator;
            _tracker = tracker;
        }

        /// <summary>Paga el pedido. Reenviar la misma Idempotency-Key no vuelve a cobrar.</summary>
        /// <remarks>
        /// Usa un valor nuevo (por ejemplo un UUID) en cada compra. Si la respuesta no llega
        /// y reintentas con la misma clave, la API devuelve la orden original.
        ///
        ///     {
        ///       "items": [ { "productId": 1, "quantity": 1 } ],
        ///       "payment": { "method": "card", "cardBrand": "visa", "cardLast4": "4242" }
        ///     }
        ///
        /// Formas de pago: card (solo marca y últimos 4 dígitos), yape o cash_on_delivery.
        /// </remarks>
        /// <response code="201">Orden creada.</response>
        /// <response code="200">Ya existía una orden con esa clave; no se cobró de nuevo.</response>
        /// <response code="400">Falta la clave o el pedido no es válido.</response>
        /// <response code="401">Sin token o token inválido.</response>
        /// <response code="402">Tarjeta rechazada (en modo demo, la terminada en 0002). No se cobró.</response>
        /// <response code="409">Algún producto ya fue comprado.</response>
        /// <response code="422">La clave ya se usó con otro pedido.</response>
        [HttpPost]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ApiResponse<OrderResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse<OrderResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status402PaymentRequired)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> PlaceOrder(
            [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
            [FromBody] PlaceOrderRequest request,
            CancellationToken cancellationToken)
        {
            var authError = AuthenticationHelper.ValidateUserAuthentication(this, User);
            if (authError != null) return authError;

            if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length < 8 || idempotencyKey.Length > 100)
            {
                return Error(StatusCodes.Status400BadRequest,
                    $"The {IdempotencyKeyHeader} header is required (8 to 100 characters, e.g. a UUID).");
            }

            var command = new PlaceOrderCommand
            {
                UserId = AuthenticationHelper.GetUserId(User),
                IdempotencyKey = idempotencyKey,
                Items = request.Items ?? new List<OrderLine>(),
                Payment = request.Payment
            };

            var result = await _mediator.Send(command, cancellationToken);
            var body = ToResponse(result.Order);

            if (result.IsReplay)
            {
                Response.Headers[ReplayedHeader] = "true";
                return Ok(ApiResponse<OrderResponse>.SuccessResponse(
                    body, "Order already processed with this Idempotency-Key; it was not charged again.", StatusCodes.Status200OK));
            }

            return StatusCode(StatusCodes.Status201Created,
                ApiResponse<OrderResponse>.SuccessResponse(body, "Order placed successfully", StatusCodes.Status201Created));
        }

        /// <summary>Historial de compras con el estado del envío, de la más reciente a la más antigua.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<List<OrderResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetOrders(CancellationToken cancellationToken)
        {
            var authError = AuthenticationHelper.ValidateUserAuthentication(this, User);
            if (authError != null) return authError;

            var orders = await _mediator.Send(new GetOrdersQuery { UserId = AuthenticationHelper.GetUserId(User) }, cancellationToken);
            var body = orders.Select(ToResponse).ToList();

            return Ok(ApiResponse<List<OrderResponse>>.SuccessResponse(body, "Orders retrieved successfully"));
        }

        private OrderResponse ToResponse(Order order) => OrderResponse.From(order, _tracker.Track(order));

        private ObjectResult Error(int statusCode, string message, List<string>? errors = null) =>
            StatusCode(statusCode, ApiResponse.ErrorResponse(message, statusCode, errors));
    }
}
