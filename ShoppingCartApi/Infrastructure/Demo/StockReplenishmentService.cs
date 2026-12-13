using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ShoppingCartApi.Domain.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ShoppingCartApi.Infrastructure.Demo
{
    public sealed class DemoOptions
    {
        // Cada cuánto vuelve el catálogo a su stock inicial. Cero lo desactiva.
        public TimeSpan StockResetInterval { get; init; } = TimeSpan.FromHours(1);
    }

    // Repone el stock de la demo cada cierto tiempo, para que quien la pruebe la encuentre completa.
    public sealed class StockReplenishmentService : BackgroundService
    {
        private readonly IStockReplenisher _replenisher;
        private readonly DemoOptions _options;
        private readonly TimeProvider _clock;
        private readonly ILogger<StockReplenishmentService> _logger;

        public StockReplenishmentService(IStockReplenisher replenisher, DemoOptions options, TimeProvider clock, ILogger<StockReplenishmentService> logger)
        {
            _replenisher = replenisher;
            _options = options;
            _clock = clock;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (_options.StockResetInterval <= TimeSpan.Zero) return;

            using var timer = new PeriodicTimer(_options.StockResetInterval, _clock);
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    await _replenisher.ReplenishAsync();
                    _logger.LogInformation("Demo stock replenished");
                }
            }
            catch (OperationCanceledException)
            {
                // La aplicación se está deteniendo.
            }
        }
    }
}
