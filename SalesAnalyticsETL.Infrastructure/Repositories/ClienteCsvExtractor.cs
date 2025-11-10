using CsvHelper.Configuration;
using CsvHelper;
using Microsoft.Extensions.Logging;
using SalesAnalyticsETL.Application.DTOs;
using SalesAnalyticsETL.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SalesAnalyticsETL.Infrastructure.Repositories
{
    public class ClienteCsvExtractor : IExtractor<ClienteDTO>
    {
        private readonly string _csvFilePath;
        private readonly ILogger<ClienteCsvExtractor> _logger;

        public ClienteCsvExtractor(string csvFilePath, ILogger<ClienteCsvExtractor> logger)
        {
            _csvFilePath = csvFilePath;
            _logger = logger;
        }

        public async Task<IEnumerable<ClienteDTO>> ExtractAsync()
        {
            try
            {
                var clientes = new List<ClienteDTO>();

                if (!File.Exists(_csvFilePath))
                {
                    _logger.LogWarning($"Archivo CSV de clientes no encontrado: {_csvFilePath}");
                    return clientes;
                }

                using var reader = new StreamReader(_csvFilePath);
                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    MissingFieldFound = null,
                    BadDataFound = null
                };

                using var csv = new CsvReader(reader, config);

                await Task.Run(() =>
                {
                    csv.Read();
                    csv.ReadHeader();

                    while (csv.Read())
                    {
                        try
                        {
                            var cliente = new ClienteDTO
                            {
                                ClienteID = csv.GetField<int>("CustomerID"),
                                Nombre = csv.GetField<string>("FirstName") ?? string.Empty,
                                Apellido = csv.GetField<string>("LastName") ?? string.Empty,
                                Email = csv.GetField<string>("Email") ?? string.Empty,
                                Telefono = csv.GetField<string>("Phone") ?? string.Empty,
                                Ciudad = csv.GetField<string>("City") ?? string.Empty,
                                Pais = csv.GetField<string>("Country") ?? string.Empty
                            };
                            clientes.Add(cliente);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Error al leer fila del CSV de clientes: {ex.Message}");
                        }
                    }
                });

                _logger.LogInformation($"CSV Clientes: {clientes.Count} registros extraídos exitosamente");
                return clientes;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error al extraer datos del CSV de clientes: {_csvFilePath}");
                throw;
            }
        }

        public string GetSourceName() => $"CSV Clientes ({Path.GetFileName(_csvFilePath)})";
    }

    public class ProductoCsvExtractor : IExtractor<ProductoDTO>
    {
        private readonly string _csvFilePath;
        private readonly ILogger<ProductoCsvExtractor> _logger;

        public ProductoCsvExtractor(string csvFilePath, ILogger<ProductoCsvExtractor> logger)
        {
            _csvFilePath = csvFilePath;
            _logger = logger;
        }

        public async Task<IEnumerable<ProductoDTO>> ExtractAsync()
        {
            try
            {
                var productos = new List<ProductoDTO>();

                if (!File.Exists(_csvFilePath))
                {
                    _logger.LogWarning($"Archivo CSV de productos no encontrado: {_csvFilePath}");
                    return productos;
                }

                using var reader = new StreamReader(_csvFilePath);
                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    MissingFieldFound = null,
                    BadDataFound = null
                };

                using var csv = new CsvReader(reader, config);

                await Task.Run(() =>
                {
                    csv.Read();
                    csv.ReadHeader();

                    while (csv.Read())
                    {
                        try
                        {
                            var producto = new ProductoDTO
                            {
                                ProductoID = csv.GetField<int>("ProductID"),
                                NombreProducto = csv.GetField<string>("ProductName") ?? string.Empty,
                                Categoria = csv.GetField<string>("Category") ?? string.Empty,
                                PrecioBase = csv.GetField<decimal>("Price"),
                                Stock = csv.GetField<int>("Stock")
                            };
                            productos.Add(producto);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Error al leer fila del CSV de productos: {ex.Message}");
                        }
                    }
                });

                _logger.LogInformation($"CSV Productos: {productos.Count} registros extraídos exitosamente");
                return productos;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error al extraer datos del CSV de productos: {_csvFilePath}");
                throw;
            }
        }

        public string GetSourceName() => $"CSV Productos ({Path.GetFileName(_csvFilePath)})";
    }

    public class OrderDetailCsvExtractor : IExtractor<OrderDetailDTO>
    {
        private readonly string _csvFilePath;
        private readonly ILogger<OrderDetailCsvExtractor> _logger;

        public OrderDetailCsvExtractor(string csvFilePath, ILogger<OrderDetailCsvExtractor> logger)
        {
            _csvFilePath = csvFilePath;
            _logger = logger;
        }

        public async Task<IEnumerable<OrderDetailDTO>> ExtractAsync()
        {
            try
            {
                var orders = new List<OrderDetailDTO>();

                if (!File.Exists(_csvFilePath))
                {
                    _logger.LogWarning($"Archivo CSV de detalles no encontrado: {_csvFilePath}");
                    return orders;
                }

                using var reader = new StreamReader(_csvFilePath);
                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    MissingFieldFound = null,
                    BadDataFound = null
                };

                using var csv = new CsvReader(reader, config);

                await Task.Run(() =>
                {
                    csv.Read();
                    csv.ReadHeader();

                    while (csv.Read())
                    {
                        try
                        {
                            var order = new OrderDetailDTO
                            {
                                OrdenID = csv.GetField<string>("OrderID") ?? string.Empty,
                                ClienteID = 0, 
                                ProductoID = csv.GetField<int>("ProductID"),
                                Cantidad = csv.GetField<int>("Quantity"),
                                Precio = 0m, 
                                FechaVenta = DateTime.Now, 
                                Estado = "COMPLETADO"
                            };

                            var totalPrice = csv.GetField<decimal>("TotalPrice");
                            order.Precio = order.Cantidad > 0 ? totalPrice / order.Cantidad : 0m;

                            orders.Add(order);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Error al leer fila del CSV de detalles: {ex.Message}");
                        }
                    }
                });

                _logger.LogInformation($"CSV Detalles: {orders.Count} registros extraídos exitosamente");
                return orders;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error al extraer datos del CSV de detalles: {_csvFilePath}");
                throw;
            }
        }

        public string GetSourceName() => $"CSV Detalles ({Path.GetFileName(_csvFilePath)})";
    }

    public class OrdersCsvExtractor : IExtractor<VentaDTO>
    {
        private readonly string _csvFilePath;
        private readonly ILogger<OrdersCsvExtractor> _logger;

        public OrdersCsvExtractor(string csvFilePath, ILogger<OrdersCsvExtractor> logger)
        {
            _csvFilePath = csvFilePath;
            _logger = logger;
        }

        public async Task<IEnumerable<VentaDTO>> ExtractAsync()
        {
            try
            {
                var orders = new List<VentaDTO>();

                if (!File.Exists(_csvFilePath))
                {
                    _logger.LogWarning($"Archivo CSV de órdenes no encontrado: {_csvFilePath}");
                    return orders;
                }

                using var reader = new StreamReader(_csvFilePath);
                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    MissingFieldFound = null,
                    BadDataFound = null
                };

                using var csv = new CsvReader(reader, config);

                var ordersDict = new Dictionary<string, (int CustomerID, DateTime OrderDate, string Status)>();

                await Task.Run(() =>
                {
                    csv.Read();
                    csv.ReadHeader();

                    while (csv.Read())
                    {
                        try
                        {
                            var orderId = csv.GetField<string>("OrderID") ?? string.Empty;
                            var customerId = csv.GetField<int>("CustomerID");
                            var orderDateStr = csv.GetField<string>("OrderDate") ?? string.Empty;
                            var status = csv.GetField<string>("Status") ?? "COMPLETADO";

                            DateTime orderDate = DateTime.Now;
                            if (DateTime.TryParseExact(orderDateStr, "yyyy-MM-dd",
                                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                            {
                                orderDate = parsedDate;
                            }

                            ordersDict[orderId] = (customerId, orderDate, status);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Error al leer fila del CSV de órdenes: {ex.Message}");
                        }
                    }
                });

                foreach (var kvp in ordersDict)
                {
                    orders.Add(new VentaDTO
                    {
                        OrdenID = kvp.Key,
                        ClienteNombre = $"Cliente_{kvp.Value.CustomerID}", 
                        ClienteApellido = "",
                        ClienteEmail = $"customer{kvp.Value.CustomerID}@temp.com",
                        ProductoNombre = "TEMP", 
                        Categoria = "",
                        Cantidad = 0,
                        Precio = 0m,
                        FechaVenta = kvp.Value.OrderDate,
                        Estado = kvp.Value.Status
                    });
                }

                _logger.LogInformation($"CSV Órdenes: {orders.Count} registros extraídos exitosamente");
                return orders;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error al extraer datos del CSV de órdenes: {_csvFilePath}");
                throw;
            }
        }

        public string GetSourceName() => $"CSV Órdenes ({Path.GetFileName(_csvFilePath)})";
    }
}