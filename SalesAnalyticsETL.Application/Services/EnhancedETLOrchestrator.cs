using Microsoft.Extensions.Logging;
using SalesAnalyticsETL.Application.DTOs;
using SalesAnalyticsETL.Application.Validators;
using SalesAnalyticsETL.Domain.Entities;
using SalesAnalyticsETL.Domain.Interfaces;

using System.Diagnostics;


namespace SalesAnalyticsETL.Application.Services
{
    public class EnhancedETLOrchestrator
    {
        private readonly IEnumerable<IExtractor<VentaDTO>> _ventaExtractors;
        private readonly IEnumerable<IExtractor<ClienteDTO>> _clienteExtractors;
        private readonly IEnumerable<IExtractor<ProductoDTO>> _productoExtractors;
        private readonly IEnumerable<IExtractor<OrderDetailDTO>> _orderDetailExtractors;
        private readonly ITransformer<VentaDTO, FactVentas> _transformer;
        private readonly ILoader<FactVentas> _loader;
        private readonly ILogger<EnhancedETLOrchestrator> _logger;

        public EnhancedETLOrchestrator(
            IEnumerable<IExtractor<VentaDTO>> ventaExtractors,
            IEnumerable<IExtractor<ClienteDTO>> clienteExtractors,
            IEnumerable<IExtractor<ProductoDTO>> productoExtractors,
            IEnumerable<IExtractor<OrderDetailDTO>> orderDetailExtractors,
            ITransformer<VentaDTO, FactVentas> transformer,
            ILoader<FactVentas> loader,
            ILogger<EnhancedETLOrchestrator> logger)
        {
            _ventaExtractors = ventaExtractors;
            _clienteExtractors = clienteExtractors;
            _productoExtractors = productoExtractors;
            _orderDetailExtractors = orderDetailExtractors;
            _transformer = transformer;
            _loader = loader;
            _logger = logger;
        }

        public async Task<ETLResult> ExecuteAsync()
        {
            var result = new ETLResult();
            var stopwatch = Stopwatch.StartNew();

            try
            {
                _logger.LogInformation("=== Iniciando Proceso ETL Mejorado (Múltiples Fuentes) ===");

                _logger.LogInformation("Fase 1: EXTRACCIÓN DESDE MÚLTIPLES FUENTES");

                var allClientes = new List<ClienteDTO>();
                foreach (var extractor in _clienteExtractors)
                {
                    try
                    {
                        var extractStopwatch = Stopwatch.StartNew();
                        _logger.LogInformation($"Extrayendo clientes desde: {extractor.GetSourceName()}");
                        var data = await extractor.ExtractAsync();
                        allClientes.AddRange(data);
                        extractStopwatch.Stop();
                        _logger.LogInformation($"✓ Extraídos {data.Count()} clientes en {extractStopwatch.ElapsedMilliseconds}ms");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, $"Error al extraer clientes desde {extractor.GetSourceName()}. Continuando...");
                    }
                }

                var allProductos = new List<ProductoDTO>();
                foreach (var extractor in _productoExtractors)
                {
                    try
                    {
                        var extractStopwatch = Stopwatch.StartNew();
                        _logger.LogInformation($"Extrayendo productos desde: {extractor.GetSourceName()}");
                        var data = await extractor.ExtractAsync();
                        allProductos.AddRange(data);
                        extractStopwatch.Stop();
                        _logger.LogInformation($"✓ Extraídos {data.Count()} productos en {extractStopwatch.ElapsedMilliseconds}ms");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, $"Error al extraer productos desde {extractor.GetSourceName()}. Continuando...");
                    }
                }

                var allOrderDetails = new List<OrderDetailDTO>();
                foreach (var extractor in _orderDetailExtractors)
                {
                    try
                    {
                        var extractStopwatch = Stopwatch.StartNew();
                        _logger.LogInformation($"Extrayendo detalles de órdenes desde: {extractor.GetSourceName()}");
                        var data = await extractor.ExtractAsync();
                        allOrderDetails.AddRange(data);
                        extractStopwatch.Stop();
                        _logger.LogInformation($"✓ Extraídos {data.Count()} detalles de órdenes en {extractStopwatch.ElapsedMilliseconds}ms");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, $"Error al extraer detalles de órdenes desde {extractor.GetSourceName()}. Continuando...");
                    }
                }

                var allOrders = new List<VentaDTO>();
                foreach (var extractor in _ventaExtractors)
                {
                    try
                    {
                        var extractStopwatch = Stopwatch.StartNew();
                        _logger.LogInformation($"Extrayendo órdenes desde: {extractor.GetSourceName()}");
                        var data = await extractor.ExtractAsync();
                        allOrders.AddRange(data);
                        extractStopwatch.Stop();
                        _logger.LogInformation($"✓ Extraídos {data.Count()} registros de órdenes en {extractStopwatch.ElapsedMilliseconds}ms");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, $"Error al extraer órdenes desde {extractor.GetSourceName()}. Continuando...");
                    }
                }

                _logger.LogInformation("Fase 2: CONSOLIDACIÓN Y ENRIQUECIMIENTO");

                var clientesDict = allClientes
                    .Where(c => c.ClienteID > 0)
                    .GroupBy(c => c.ClienteID)
                    .ToDictionary(g => g.Key, g => g.First());

                var productosDict = allProductos
                    .Where(p => p.ProductoID > 0)
                    .GroupBy(p => p.ProductoID)
                    .ToDictionary(g => g.Key, g => g.First());

                var ordersDict = allOrders
                    .Where(o => !string.IsNullOrEmpty(o.OrdenID))
                    .GroupBy(o => o.OrdenID)
                    .ToDictionary(g => g.Key, g => g.First());

                var detailsByOrder = allOrderDetails
                    .Where(d => !string.IsNullOrEmpty(d.OrdenID))
                    .GroupBy(d => d.OrdenID)
                    .ToDictionary(g => g.Key, g => g.ToList());

                _logger.LogInformation($"Diccionarios creados:");
                _logger.LogInformation($"  - Clientes únicos: {clientesDict.Count}");
                _logger.LogInformation($"  - Productos únicos: {productosDict.Count}");
                _logger.LogInformation($"  - Órdenes: {ordersDict.Count}");
                _logger.LogInformation($"  - Grupos de detalles: {detailsByOrder.Count}");

                var ventasConsolidadas = new List<VentaDTO>();
                int consolidadosExitosos = 0;
                int consolidadosFallidos = 0;

                foreach (var orderKvp in ordersDict)
                {
                    var orderId = orderKvp.Key;
                    var orderInfo = orderKvp.Value;

                    if (!detailsByOrder.ContainsKey(orderId))
                    {
                        consolidadosFallidos++;
                        continue;
                    }

                    var details = detailsByOrder[orderId];

                    int customerId = 0;
                    if (orderInfo.ClienteEmail.StartsWith("customer") && orderInfo.ClienteEmail.Contains("@"))
                    {
                        var idPart = orderInfo.ClienteEmail.Substring(8, orderInfo.ClienteEmail.IndexOf("@") - 8);
                        int.TryParse(idPart, out customerId);
                    }

                    ClienteDTO? cliente = null;
                    if (customerId > 0 && clientesDict.ContainsKey(customerId))
                    {
                        cliente = clientesDict[customerId];
                    }

                    foreach (var detail in details)
                    {
                        try
                        {
                            if (detail.ProductoID <= 0 || !productosDict.ContainsKey(detail.ProductoID))
                            {
                                _logger.LogDebug($"Producto {detail.ProductoID} no encontrado para orden {orderId}");
                                continue;
                            }

                            var producto = productosDict[detail.ProductoID];

                            var venta = new VentaDTO
                            {
                                OrdenID = $"{orderId}-{detail.ProductoID}",
                                ClienteNombre = cliente?.Nombre ?? "CLIENTE",
                                ClienteApellido = cliente?.Apellido ?? "DESCONOCIDO",
                                ClienteEmail = cliente?.Email ?? $"cliente{customerId}@example.com",
                                ProductoNombre = producto.NombreProducto,
                                Categoria = producto.Categoria,
                                Cantidad = detail.Cantidad,
                                Precio = detail.Precio,
                                FechaVenta = orderInfo.FechaVenta,
                                Estado = MapearEstado(orderInfo.Estado)
                            };

                            ventasConsolidadas.Add(venta);
                            consolidadosExitosos++;
                        }
                        catch (Exception ex)
                        {
                            consolidadosFallidos++;
                            _logger.LogWarning($"Error al consolidar detalle de orden {orderId}: {ex.Message}");
                        }
                    }
                }

                _logger.LogInformation($"Consolidación completada:");
                _logger.LogInformation($"  - Registros exitosos: {consolidadosExitosos}");
                _logger.LogInformation($"  - Registros fallidos: {consolidadosFallidos}");

                result.ExtractedRecords = ventasConsolidadas.Count;

                if (ventasConsolidadas.Count == 0)
                {
                    _logger.LogWarning("No se pudieron consolidar datos. Verifique que los CSVs tengan datos relacionados.");
                    result.Success = true;
                    result.ErrorMessage = "No hay datos consolidados para procesar";
                    return result;
                }

                _logger.LogInformation("Fase 3: TRANSFORMACIÓN Y VALIDACIÓN");
                var transformStopwatch = Stopwatch.StartNew();

                var validData = new List<VentaDTO>();
                foreach (var venta in ventasConsolidadas)
                {
                    var normalized = VentaValidator.Normalize(venta);
                    if (VentaValidator.IsValid(normalized, out var errors))
                    {
                        validData.Add(normalized);
                    }
                    else
                    {
                        result.InvalidRecords++;
                        _logger.LogDebug($"Registro inválido (Orden: {venta.OrdenID}): {string.Join(", ", errors)}");
                    }
                }

                var uniqueData = validData
                    .GroupBy(v => v.OrdenID)
                    .Select(g => g.First())
                    .ToList();

                result.DuplicateRecords = validData.Count - uniqueData.Count;

                if (result.DuplicateRecords > 0)
                {
                    _logger.LogWarning($"Se eliminaron {result.DuplicateRecords} registros duplicados");
                }

                if (result.InvalidRecords > 0)
                {
                    _logger.LogWarning($"Se descartaron {result.InvalidRecords} registros inválidos");
                }

                _logger.LogInformation($"Registros válidos para transformar: {uniqueData.Count}");

                var transformedData = await _transformer.TransformAsync(uniqueData);
                result.TransformedRecords = transformedData.Count();
                transformStopwatch.Stop();

                _logger.LogInformation($"✓ {result.TransformedRecords} registros transformados en {transformStopwatch.ElapsedMilliseconds}ms");

                _logger.LogInformation("Fase 4: CARGA AL DATA WAREHOUSE");
                var loadStopwatch = Stopwatch.StartNew();

                result.LoadedRecords = await _loader.LoadAsync(transformedData);
                loadStopwatch.Stop();

                _logger.LogInformation($"✓ {result.LoadedRecords} registros cargados al Data Warehouse en {loadStopwatch.ElapsedMilliseconds}ms");

                await _loader.VerifyLoadAsync();

                stopwatch.Stop();
                result.TotalTimeMs = stopwatch.ElapsedMilliseconds;
                result.Success = true;

                _logger.LogInformation("=== Proceso ETL Completado Exitosamente ===");
                _logger.LogInformation($"Tiempo total: {result.TotalTimeMs}ms ({result.TotalTimeMs / 1000.0:F2}s)");
                _logger.LogInformation($"Registros cargados: {result.LoadedRecords}/{result.ExtractedRecords}");
                _logger.LogInformation($"Registros inválidos: {result.InvalidRecords}");
                _logger.LogInformation($"Registros duplicados: {result.DuplicateRecords}");
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                _logger.LogError(ex, "Error crítico durante el proceso ETL");
            }

            return result;
        }

        private string MapearEstado(string estadoOriginal)
        {
            return estadoOriginal?.ToUpper() switch
            {
                "SHIPPED" => "COMPLETADO",
                "DELIVERED" => "COMPLETADO",
                "CANCELLED" => "CANCELADO",
                "CANCELED" => "CANCELADO",
                "PENDING" => "PENDIENTE",
                "PROCESSING" => "PROCESANDO",
                _ => "COMPLETADO"
            };
        }
    }
}