using Microsoft.Extensions.Logging;
using SalesAnalyticsETL.Application.DTOs;
using SalesAnalyticsETL.Domain.Entities;
using SalesAnalyticsETL.Domain.Interfaces;
using SalesAnalyticsETL.Infrastructure.context;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SalesAnalyticsETL.Infrastructure.Repositories
{
    public class VentasTransformer : ITransformer<VentaDTO, FactVentas>
    {
        private readonly DataWarehouseContext _context;
        private readonly ILogger<VentasTransformer> _logger;

        private readonly Dictionary<string, DimCliente> _clienteCache = new();
        private readonly Dictionary<string, DimProducto> _productoCache = new();
        private readonly Dictionary<DateTime, DimTiempo> _tiempoCache = new();
        private readonly Dictionary<string, DimEstado> _estadoCache = new();

        public VentasTransformer(DataWarehouseContext context, ILogger<VentasTransformer> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IEnumerable<FactVentas>> TransformAsync(IEnumerable<VentaDTO> data)
        {
            var factVentas = new List<FactVentas>();

            await PreloadEstadosAsync();

            _logger.LogInformation("Iniciando transformación de registros con caché optimizada...");

            var contador = 0;
            var total = data.Count();

            foreach (var venta in data)
            {
                try
                {
                    var cliente = await GetOrCreateClienteAsync(venta);

                    var producto = await GetOrCreateProductoAsync(venta);

                    var tiempo = await GetOrCreateTiempoAsync(venta.FechaVenta);

                    var estado = GetEstadoFromCache(venta.Estado);

                    var factVenta = new FactVentas
                    {
                        OrdenID = venta.OrdenID,
                        ClienteID = cliente.ClienteID,
                        ProductoID = producto.ProductoID,
                        TiempoID = tiempo.TiempoID,
                        EstadoID = estado.EstadoID,
                        Cantidad = venta.Cantidad,
                        PrecioUnitario = venta.Precio,
                        TotalVenta = venta.Total,
                        FechaCarga = DateTime.Now
                    };

                    factVentas.Add(factVenta);

                    contador++;

                    if (contador % 5000 == 0)
                    {
                        _logger.LogInformation($"Transformados {contador}/{total} registros ({(contador * 100.0 / total):F1}%)...");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Error al transformar venta: {venta.OrdenID}");
                }
            }

            _logger.LogInformation($"✓ Transformación completada: {factVentas.Count} registros");
            _logger.LogInformation($"Estadísticas de caché:");
            _logger.LogInformation($"  - Clientes en caché: {_clienteCache.Count}");
            _logger.LogInformation($"  - Productos en caché: {_productoCache.Count}");
            _logger.LogInformation($"  - Fechas en caché: {_tiempoCache.Count}");

            return factVentas;
        }

        public async Task<bool> ValidateAsync(VentaDTO data)
        {
            return await Task.FromResult(
                !string.IsNullOrWhiteSpace(data.OrdenID) &&
                !string.IsNullOrWhiteSpace(data.ClienteNombre) &&
                !string.IsNullOrWhiteSpace(data.ProductoNombre) &&
                data.Cantidad > 0 &&
                data.Precio > 0
            );
        }

        private async Task PreloadEstadosAsync()
        {
            if (_estadoCache.Count > 0)
                return;

            _logger.LogInformation("Pre-cargando estados...");

            var estados = await _context.DimEstados.ToListAsync();

            foreach (var estado in estados)
            {
                _estadoCache[estado.NombreEstado] = estado;
            }

            _logger.LogInformation($"✓ {_estadoCache.Count} estados cargados en caché");
        }

        private async Task<DimCliente> GetOrCreateClienteAsync(VentaDTO venta)
        {
            var email = venta.ClienteEmail.ToLower().Trim();

            if (_clienteCache.TryGetValue(email, out var clienteCache))
            {
                return clienteCache;
            }

            var cliente = await _context.DimClientes
                .FirstOrDefaultAsync(c => c.Email == email);

            if (cliente == null)
            {
                cliente = new DimCliente
                {
                    Nombre = venta.ClienteNombre,
                    Apellido = venta.ClienteApellido,
                    Email = email,
                    Telefono = string.Empty,
                    Ciudad = "N/A",
                    Pais = "República Dominicana"
                };

                _context.DimClientes.Add(cliente);
                await _context.SaveChangesAsync();
            }

            _clienteCache[email] = cliente;
            return cliente;
        }

        private async Task<DimProducto> GetOrCreateProductoAsync(VentaDTO venta)
        {
            var nombreProducto = venta.ProductoNombre.Trim();

            if (_productoCache.TryGetValue(nombreProducto, out var productoCache))
            {
                return productoCache;
            }

            var producto = await _context.DimProductos
                .FirstOrDefaultAsync(p => p.NombreProducto == nombreProducto);

            if (producto == null)
            {
                producto = new DimProducto
                {
                    NombreProducto = nombreProducto,
                    Categoria = venta.Categoria,
                    PrecioBase = venta.Precio,
                    Stock = 100
                };

                _context.DimProductos.Add(producto);
                await _context.SaveChangesAsync();
            }

            _productoCache[nombreProducto] = producto;
            return producto;
        }

        private async Task<DimTiempo> GetOrCreateTiempoAsync(DateTime fecha)
        {
            var fechaSolo = fecha.Date;

            if (_tiempoCache.TryGetValue(fechaSolo, out var tiempoCache))
            {
                return tiempoCache;
            }

            var tiempo = await _context.DimTiempos
                .FirstOrDefaultAsync(t => t.Fecha == fechaSolo);

            if (tiempo == null)
            {
                var culture = new System.Globalization.CultureInfo("es-ES");

                tiempo = new DimTiempo
                {
                    Fecha = fechaSolo,
                    Dia = fecha.Day,
                    Mes = fecha.Month,
                    Trimestre = (fecha.Month - 1) / 3 + 1,
                    Anio = fecha.Year,
                    NombreMes = culture.DateTimeFormat.GetMonthName(fecha.Month),
                    DiaSemana = culture.DateTimeFormat.GetDayName(fecha.DayOfWeek),
                    EsFinDeSemana = fecha.DayOfWeek == DayOfWeek.Saturday ||
                                    fecha.DayOfWeek == DayOfWeek.Sunday,
                    EsFeriado = false
                };

                _context.DimTiempos.Add(tiempo);
                await _context.SaveChangesAsync();
            }

            _tiempoCache[fechaSolo] = tiempo;
            return tiempo;
        }

        private DimEstado GetEstadoFromCache(string nombreEstado)
        {
            var nombreEstadoUpper = nombreEstado.ToUpper();

            if (_estadoCache.TryGetValue(nombreEstadoUpper, out var estado))
            {
                return estado;
            }

            if (_estadoCache.TryGetValue("COMPLETADO", out var estadoDefault))
            {
                return estadoDefault;
            }

            throw new InvalidOperationException($"Estado '{nombreEstado}' no encontrado y no hay fallback disponible");
        }
    }
}