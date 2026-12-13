using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ShoppingCartApi.Infrastructure.Repositories
{
    // Las órdenes se pierden al reiniciar la API.
    public class InMemoryOrderRepository : IOrderRepository
    {
        private readonly List<Order> _orders = new List<Order>();
        private readonly object _sync = new object();

        public Task<Order?> GetByIdempotencyKeyAsync(int userId, string idempotencyKey)
        {
            lock (_sync)
            {
                var order = _orders.FirstOrDefault(o => o.UserId == userId && o.IdempotencyKey == idempotencyKey);
                return Task.FromResult(order);
            }
        }

        public Task<IReadOnlyList<Order>> GetByUserAsync(int userId)
        {
            lock (_sync)
            {
                IReadOnlyList<Order> orders = _orders
                    .Where(o => o.UserId == userId)
                    .OrderByDescending(o => o.CreatedAtUtc)
                    .ToList();
                return Task.FromResult(orders);
            }
        }

        public Task AddAsync(Order order)
        {
            lock (_sync)
            {
                _orders.Add(order);
            }
            return Task.CompletedTask;
        }
    }
}
