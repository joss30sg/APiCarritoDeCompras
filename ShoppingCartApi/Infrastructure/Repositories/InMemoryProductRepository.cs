using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ShoppingCartApi.Infrastructure.Repositories
{
    public class InMemoryProductRepository : IProductRepository, IStockReplenisher
    {
        private readonly Dictionary<int, Product> _products = new Dictionary<int, Product>();
        private readonly Dictionary<int, int> _initialStock = new Dictionary<int, int>();
        private readonly object _sync = new object();

        public InMemoryProductRepository()
        {
            Add(1, "Laptop Dell XPS 13", "Laptops", 4809.96m, 10, "Ultradelgada, pantalla InfinityEdge y batería para todo el día.", "1588872657578-7efd1f1555ed");
            Add(2, "iPhone 15 Pro", "Smartphones", 3699.96m, 15, "Titanio, chip A17 Pro y cámara de 48 MP.", "1592899677977-9c10ca588bbd");
            Add(3, "AirPods Pro", "Audio", 924.96m, 20, "Cancelación activa de ruido y audio espacial.", "1600294037681-c80b4cb5b434");
            Add(4, "iPad Air", "Tablets", 2219.96m, 12, "Pantalla Liquid Retina de 11\" y compatible con Apple Pencil.", "1544244015-0df4b3ffc6b0");
            Add(5, "Apple Watch Series 9", "Wearables", 1479.96m, 18, "Salud, actividad y notificaciones en tu muñeca.", "1546868871-7041f2a55e12");
            Add(6, "Monitor 4K Ultra", "Monitores", 1899.96m, 8, "27 pulgadas 4K con colores precisos para diseño y trabajo.", "1593642632559-0c6d3fc62b89");
            Add(7, "Samsung Galaxy S24 Ultra", "Smartphones", 4499.96m, 14, "Pantalla de 6.8\", S Pen integrado y zoom de 100x.", "1598327105666-5b89351aff97");
            Add(8, "Sony WH-1000XM5", "Audio", 1899.96m, 16, "Audífonos over-ear con la mejor cancelación de ruido.", "1505740420928-5e560c06d30e");
            Add(9, "MacBook Pro 14", "Laptops", 6999.96m, 6, "Chip M3 Pro, pantalla Liquid Retina XDR y hasta 18 h de batería.", "1517336714731-489689fd1ca8");
            Add(10, "Canon EOS R5", "Cámaras", 9999.96m, 5, "Mirrorless full frame de 45 MP con video 8K.", "1502920917128-1aa500764cbd");
            Add(11, "PlayStation 5", "Gaming", 2399.96m, 10, "Consola de nueva generación con control DualSense.", "1606144042614-b2417e99c4e3");
            Add(12, "Drone con cámara 4K", "Drones", 3199.96m, 7, "Estabilizador de 3 ejes y 30 minutos de vuelo.", "1473968512647-3e447244af8f");
            Add(13, "Teclado mecánico RGB", "Accesorios", 549.96m, 25, "Switches mecánicos y retroiluminación RGB personalizable.", "1612198188060-c7c2a3b66eae");
            Add(14, "Mouse inalámbrico Logitech G", "Accesorios", 249.96m, 30, "Sensor HERO de alta precisión y hasta 250 h de batería.", "1527814050087-3793815479db");
            Add(15, "Smart TV 4K 55\"", "TV", 3299.96m, 9, "HDR, apps de streaming integradas y control por voz.", "1593359677879-a4bb92f829d1");
            Add(16, "Nikon D7500", "Cámaras", 4599.96m, 6, "Réflex de 20.9 MP con video 4K y ráfaga de 8 fps.", "1564466809058-bf4114d55352");
            Add(17, "Kit de hogar inteligente", "Hogar inteligente", 449.96m, 22, "Altavoz inteligente y sensores para automatizar tu casa.", "1558089687-f282ffcbc126");
            Add(18, "Audífonos inalámbricos deportivos", "Audio", 399.96m, 30, "Resistentes al sudor, con estuche de carga.", "1606220945770-b5b6c2c55bf1");
            Add(19, "Teclado inalámbrico compacto", "Accesorios", 329.96m, 15, "Diseño minimalista, conexión Bluetooth y batería recargable.", "1587829741301-dc798b83add3");
            Add(20, "Parlante Bluetooth portátil", "Audio", 499.96m, 20, "Sonido potente, resistente al agua y 12 h de batería.", "1608043152269-423dbba4e7e1");
            // Agotado a propósito: muestra cómo se ve un producto sin stock
            Add(21, "Nintendo Switch OLED", "Gaming", 1499.96m, 0, "Pantalla OLED de 7\" para jugar en casa o donde quieras. Agotado temporalmente.", "1578303512597-81e6cc155b3e");
            Add(22, "Consola Xbox Series S", "Gaming", 1399.96m, 9, "Consola compacta 100% digital con juegos en 1440p.", "1605901309584-818e25960a8f");
            Add(23, "Altavoz inteligente con Alexa", "Hogar inteligente", 299.96m, 18, "Controla tu música, alarmas y dispositivos con la voz.", "1543512214-318c7553f230");
            Add(24, "Cámara instantánea Polaroid", "Cámaras", 599.96m, 11, "Imprime tus fotos al instante con flash y autofoco.", "1526170375885-4d8ecf77b99f");
        }

        private void Add(int id, string name, string category, decimal price, int stock, string description, string unsplashPhoto)
        {
            _initialStock.Add(id, stock);
            _products.Add(id, new Product
            {
                Id = id,
                Name = name,
                Category = category,
                Price = price,
                Stock = stock,
                Description = description,
                ImageUrl = $"https://images.unsplash.com/photo-{unsplashPhoto}?w=600&h=450&fit=crop"
            });
        }

        public Task<Product?> GetByIdAsync(int id)
        {
            _products.TryGetValue(id, out var product);
            return Task.FromResult(product);
        }

        public Task DecreaseStockAsync(int productId, int quantity)
        {
            lock (_sync)
            {
                if (_products.TryGetValue(productId, out var product))
                {
                    product.Stock = System.Math.Max(0, product.Stock - quantity);
                }
            }
            return Task.CompletedTask;
        }

        public Task ReplenishAsync()
        {
            lock (_sync)
            {
                foreach (var (id, stock) in _initialStock)
                {
                    _products[id].Stock = stock;
                }
            }
            return Task.CompletedTask;
        }

        public Task<IEnumerable<Product>> GetAllAsync()
        {
            return Task.FromResult<IEnumerable<Product>>(_products.Values.OrderBy(p => p.Id).ToList());
        }
    }
}
