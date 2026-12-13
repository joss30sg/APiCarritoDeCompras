using ShoppingCartApi.Domain.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ShoppingCartApi.Domain.Interfaces
{
    public interface IOrderRepository
    {
        Task<Order?> GetByIdempotencyKeyAsync(int userId, string idempotencyKey);
        Task<IReadOnlyList<Order>> GetByUserAsync(int userId);
        Task AddAsync(Order order);
    }
}
