using SalesAnalyticsETL.Application.DTOs;
using SalesAnalyticsETL.Application.Services;
using SalesAnalyticsETL.Domain.Entities;
using SalesAnalyticsETL.Domain.Interfaces;
using SalesAnalyticsETL.Infrastructure.context;
using SalesAnalyticsETL.Infrastructure.Repositories;
using Serilog;
using Microsoft.EntityFrameworkCore;

namespace SalesAnalyticsETL.Worker
{
    public class Program
    {
        public static void Main(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.Console()
                .WriteTo.File("logs/etl-.txt", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            try
            {
                Log.Information("Iniciando Worker Service del Sistema ETL de Análisis de Ventas");
                CreateHostBuilder(args).Build().Run();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "El Worker Service terminó inesperadamente");
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .UseSerilog()
                .ConfigureServices((hostContext, services) =>
                {
                    var configuration = hostContext.Configuration;

                    services.AddDbContext<DataWarehouseContext>(options =>
                    {
                        options.UseSqlServer(
                            configuration.GetConnectionString("DataWarehouse"),
                            sqlOptions => sqlOptions.EnableRetryOnFailure(
                                maxRetryCount: 5,
                                maxRetryDelay: TimeSpan.FromSeconds(30),
                                errorNumbersToAdd: null
                            )
                        );

                        options.ConfigureWarnings(warnings =>
                            warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
                    });

                    services.AddHttpClient("SalesAPI", client =>
                    {
                        client.Timeout = TimeSpan.FromSeconds(30);
                        client.DefaultRequestHeaders.Add("User-Agent", "SalesAnalyticsETL/1.0");
                    });

                    services.AddTransient<IExtractor<ClienteDTO>>(sp =>
                        new ClienteCsvExtractor(
                            configuration["DataSources:CustomersCsvPath"] ?? "Data/customers.csv",
                            sp.GetRequiredService<ILogger<ClienteCsvExtractor>>()
                        )
                    );

                    services.AddTransient<IExtractor<ProductoDTO>>(sp =>
                        new ProductoCsvExtractor(
                            configuration["DataSources:ProductsCsvPath"] ?? "Data/products.csv",
                            sp.GetRequiredService<ILogger<ProductoCsvExtractor>>()
                        )
                    );

                    services.AddTransient<IExtractor<OrderDetailDTO>>(sp =>
                        new OrderDetailCsvExtractor(
                            configuration["DataSources:OrderDetailsCsvPath"] ?? "Data/order_details.csv",
                            sp.GetRequiredService<ILogger<OrderDetailCsvExtractor>>()
                        )
                    );

                    services.AddTransient<IExtractor<VentaDTO>>(sp =>
                        new OrdersCsvExtractor(
                            configuration["DataSources:OrdersCsvPath"] ?? "Data/orders.csv",
                            sp.GetRequiredService<ILogger<OrdersCsvExtractor>>()
                        )
                    );

                   
                    services.AddScoped<ITransformer<VentaDTO, FactVentas>, VentasTransformer>();
                    services.AddScoped<ILoader<FactVentas>, DataWarehouseLoader>();

                    services.AddScoped<EnhancedETLOrchestrator>();

                    services.AddHostedService<Worker>();
                });
    }
}