using MediatR;
using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Interfaces;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Application.UseCases.GetOrders
{
    public class GetOrdersQuery : IRequest<IReadOnlyList<Order>>
    {
        public int UserId { get; set; }
    }

    public class GetOrdersQueryHandler : IRequestHandler<GetOrdersQuery, IReadOnlyList<Order>>
    {
        private readonly IOrderRepository _orderRepository;

        public GetOrdersQueryHandler(IOrderRepository orderRepository)
        {
            _orderRepository = orderRepository;
        }

        public Task<IReadOnlyList<Order>> Handle(GetOrdersQuery request, CancellationToken cancellationToken) =>
            _orderRepository.GetByUserAsync(request.UserId);
    }
}
