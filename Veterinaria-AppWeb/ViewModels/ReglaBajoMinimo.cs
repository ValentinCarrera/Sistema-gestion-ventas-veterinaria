using System.Linq.Expressions;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.ViewModels
{
    // Un producto está bajo el mínimo si está activo, tiene un mínimo cargado y su stock no lo supera.
    // Las dos formas tienen que decir lo mismo: EF no puede traducir a SQL una llamada a Cumple.
    public static class ReglaBajoMinimo
    {
        // Para consultas a la base
        public static readonly Expression<Func<Producto, bool>> Filtro =
            p => p.Activo && p.StockMinimo > 0 && p.Stock <= p.StockMinimo;

        // Para datos ya cargados
        public static bool Cumple(bool activo, int stock, int stockMinimo) =>
            activo && stockMinimo > 0 && stock <= stockMinimo;
    }
}
