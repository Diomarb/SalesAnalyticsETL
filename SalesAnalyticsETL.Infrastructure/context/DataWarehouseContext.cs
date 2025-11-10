using Microsoft.EntityFrameworkCore;
using SalesAnalyticsETL.Domain.Entities;



namespace SalesAnalyticsETL.Infrastructure.context
{
    public class DataWarehouseContext : DbContext
    {
        public DataWarehouseContext(DbContextOptions<DataWarehouseContext> options)
            : base(options)
        {
        }

        public DbSet<DimCliente> DimClientes { get; set; }
        public DbSet<DimProducto> DimProductos { get; set; }
        public DbSet<DimTiempo> DimTiempos { get; set; }
        public DbSet<DimEstado> DimEstados { get; set; }
        public DbSet<FactVentas> FactVentas { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);

            optionsBuilder.ConfigureWarnings(warnings =>
                warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<DimCliente>()
                .HasIndex(c => c.Email)
                .IsUnique();

            modelBuilder.Entity<FactVentas>()
                .HasIndex(f => f.OrdenID)
                .IsUnique();

            modelBuilder.Entity<FactVentas>()
                .HasIndex(f => new { f.ClienteID, f.ProductoID, f.TiempoID });

            modelBuilder.Entity<DimEstado>().HasData(
                new DimEstado { EstadoID = 1, NombreEstado = "PENDIENTE", Descripcion = "Orden pendiente de procesamiento", Activo = true },
                new DimEstado { EstadoID = 2, NombreEstado = "PROCESANDO", Descripcion = "Orden en proceso", Activo = true },
                new DimEstado { EstadoID = 3, NombreEstado = "COMPLETADO", Descripcion = "Orden completada exitosamente", Activo = true },
                new DimEstado { EstadoID = 4, NombreEstado = "CANCELADO", Descripcion = "Orden cancelada", Activo = true },
                new DimEstado { EstadoID = 5, NombreEstado = "DEVUELTO", Descripcion = "Orden devuelta", Activo = true }
            );
        }
    }
}