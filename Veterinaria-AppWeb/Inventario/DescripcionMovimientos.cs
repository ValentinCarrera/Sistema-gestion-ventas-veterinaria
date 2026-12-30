using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Inventario
{
    // Valores de MovimientoStock.ReferenciaTipo. Se guardan en la base: no cambiar los existentes.
    public static class ReferenciasStock
    {
        public const string Venta = "Venta";
    }

    public static class TipoMovimientoStockExtensions
    {
        // Texto del tipo para mostrar en pantalla
        public static string ATexto(this TipoMovimientoStock tipo) => tipo switch
        {
            TipoMovimientoStock.AnulacionVenta => "Anulación de venta",
            TipoMovimientoStock.AnulacionCompra => "Anulación de compra",
            _ => tipo.ToString()
        };
    }
}
