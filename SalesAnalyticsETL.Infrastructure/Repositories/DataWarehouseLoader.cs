using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SalesAnalyticsETL.Domain.Entities;
using SalesAnalyticsETL.Domain.Interfaces;
using SalesAnalyticsETL.Infrastructure.context;


namespace SalesAnalyticsETL.Infrastructure.Repositories
{
    public class DataWarehouseLoader : ILoader<FactVentas>
    {
        private readonly DataWarehouseContext _context;
        private readonly ILogger<DataWarehouseLoader> _logger;
        private const int BATCH_SIZE = 1000; 

        public DataWarehouseLoader(DataWarehouseContext context, ILogger<DataWarehouseLoader> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<int> LoadAsync(IEnumerable<FactVentas> data)
        {
            var loadedCount = 0;
            var ventasList = data.ToList();

            try
            {
                _logger.LogInformation($"Iniciando carga de {ventasList.Count} registros al Data Warehouse...");

                var existingOrdenIds = await _context.FactVentas
                    .Select(v => v.OrdenID)
                    .ToHashSetAsync();

                _logger.LogInformation($"Verificando {existingOrdenIds.Count} registros existentes...");

                var ventasNuevas = ventasList
                    .Where(v => !existingOrdenIds.Contains(v.OrdenID))
                    .ToList();

                var duplicados = ventasList.Count - ventasNuevas.Count;
                if (duplicados > 0)
                {
                    _logger.LogWarning($"{duplicados} registros ya existen en el Data Warehouse, omitiendo...");
                }

                if (ventasNuevas.Count == 0)
                {
                    _logger.LogInformation("No hay registros nuevos para cargar");
                    return 0;
                }

                var batches = ventasNuevas
                    .Select((venta, index) => new { venta, index })
                    .GroupBy(x => x.index / BATCH_SIZE)
                    .Select(g => g.Select(x => x.venta).ToList())
                    .ToList();

                _logger.LogInformation($"Procesando {batches.Count} lotes de hasta {BATCH_SIZE} registros...");

                var batchNumber = 0;
                foreach (var batch in batches)
                {
                    batchNumber++;

                    _context.FactVentas.AddRange(batch);
                    await _context.SaveChangesAsync();

                    loadedCount += batch.Count;

                    _logger.LogInformation(
                        $"Lote {batchNumber}/{batches.Count}: {batch.Count} registros guardados " +
                        $"(Total: {loadedCount}/{ventasNuevas.Count})");
                }

                _logger.LogInformation($"✓ Se cargaron exitosamente {loadedCount} nuevos registros al Data Warehouse");
                return loadedCount;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar datos al Data Warehouse");
                throw;
            }
        }

        public async Task<bool> VerifyLoadAsync()
        {
            try
            {
                var totalVentas = await _context.FactVentas.CountAsync();
                var totalClientes = await _context.DimClientes.CountAsync();
                var totalProductos = await _context.DimProductos.CountAsync();
                var totalFechas = await _context.DimTiempos.CountAsync();

                _logger.LogInformation("=== Verificación de Carga ===");
                _logger.LogInformation($"Total Ventas: {totalVentas:N0}");
                _logger.LogInformation($"Total Clientes: {totalClientes:N0}");
                _logger.LogInformation($"Total Productos: {totalProductos:N0}");
                _logger.LogInformation($"Total Fechas: {totalFechas:N0}");

                var ventasPorEstado = await _context.FactVentas
                    .Include(v => v.Estado)
                    .GroupBy(v => v.Estado.NombreEstado)
                    .Select(g => new {
                        Estado = g.Key,
                        Total = g.Sum(v => v.TotalVenta),
                        Cantidad = g.Count()
                    })
                    .ToListAsync();

                _logger.LogInformation("Ventas por Estado:");
                foreach (var item in ventasPorEstado)
                {
                    _logger.LogInformation($"  {item.Estado}: {item.Cantidad:N0} ventas, Total: ${item.Total:N2}");
                }

                var ventasPorMes = await _context.FactVentas
                    .Include(v => v.Tiempo)
                    .GroupBy(v => new { v.Tiempo.Anio, v.Tiempo.Mes, v.Tiempo.NombreMes })
                    .Select(g => new {
                        Periodo = $"{g.Key.NombreMes} {g.Key.Anio}",
                        Cantidad = g.Count(),
                        Total = g.Sum(v => v.TotalVenta)
                    })
                    .OrderBy(x => x.Periodo)
                    .Take(12)
                    .ToListAsync();

                if (ventasPorMes.Any())
                {
                    _logger.LogInformation("Ventas por Mes (últimos 12 meses):");
                    foreach (var mes in ventasPorMes)
                    {
                        _logger.LogInformation($"  {mes.Periodo}: {mes.Cantidad:N0} ventas, ${mes.Total:N2}");
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar la carga");
                return false;
            }
        }
    }
}