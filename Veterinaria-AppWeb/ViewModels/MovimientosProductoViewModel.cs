using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.ViewModels
{
    // Historial de stock de un producto, con sus filtros y la página pedida
    public class MovimientosProductoViewModel
    {
        public int Id_Producto { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public int Stock { get; set; }
        public int StockMinimo { get; set; }

        // Filtros aplicados: null si no se filtra
        public TipoMovimientoStock? Tipo { get; set; }
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }

        public int Pagina { get; set; } = 1;
        public int TotalPaginas { get; set; } = 1;
        public int TotalMovimientos { get; set; }

        public List<MovimientoStockViewModel> Movimientos { get; set; } = new();

        public bool HayFiltros => Tipo != null || Desde != null || Hasta != null;
    }

    public class MovimientoStockViewModel
    {
        public int Id_MovimientoStock { get; set; }
        public DateTime Fecha { get; set; }
        public TipoMovimientoStock Tipo { get; set; }

        // Con signo: entradas positivas, salidas negativas
        public int Cantidad { get; set; }

        public int StockResultante { get; set; }
        public string? Motivo { get; set; }
        public string? ReferenciaTipo { get; set; }
        public int? ReferenciaId { get; set; }

        // True si la referencia es una venta que sigue en la base (se borran físicamente)
        public bool VentaExiste { get; set; }

        public string UsuarioNombre { get; set; } = string.Empty;
    }
}
