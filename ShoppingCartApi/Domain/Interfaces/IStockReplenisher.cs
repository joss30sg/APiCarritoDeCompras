using System.Threading.Tasks;

namespace ShoppingCartApi.Domain.Interfaces
{
    // Devuelve cada producto a su stock inicial. En la demo pública evita que
    // las compras de otros visitantes dejen el catálogo agotado.
    public interface IStockReplenisher
    {
        Task ReplenishAsync();
    }
}
