using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SalesAnalyticsETL.Application.Validators
{
    public class VentaValidator
    {
        public static bool IsValid(DTOs.VentaDTO venta, out List<string> errors)
        {
            errors = new List<string>();

            if (string.IsNullOrWhiteSpace(venta.OrdenID))
                errors.Add("OrdenID es requerido");

            if (string.IsNullOrWhiteSpace(venta.ClienteNombre))
                errors.Add("ClienteNombre es requerido");

            if (string.IsNullOrWhiteSpace(venta.ProductoNombre))
                errors.Add("ProductoNombre es requerido");

            if (venta.Cantidad <= 0)
                errors.Add("Cantidad debe ser mayor a 0");

            if (venta.Precio <= 0)
                errors.Add("Precio debe ser mayor a 0");

            if (venta.FechaVenta > DateTime.Now)
                errors.Add("FechaVenta no puede ser futura");

            if (venta.FechaVenta < new DateTime(2020, 1, 1))
                errors.Add("FechaVenta no puede ser anterior a 2020");

            return errors.Count == 0;
        }

        public static DTOs.VentaDTO Normalize(DTOs.VentaDTO venta)
        {
            venta.ClienteNombre = venta.ClienteNombre?.Trim().ToUpper() ?? string.Empty;
            venta.ClienteApellido = venta.ClienteApellido?.Trim().ToUpper() ?? string.Empty;
            venta.ClienteEmail = venta.ClienteEmail?.Trim().ToLower() ?? string.Empty;
            venta.ProductoNombre = venta.ProductoNombre?.Trim() ?? string.Empty;
            venta.Categoria = venta.Categoria?.Trim() ?? string.Empty;
            venta.Estado = venta.Estado?.Trim().ToUpper() ?? "COMPLETADO";

            return venta;
        }
    }
}
