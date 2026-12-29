using System.ComponentModel.DataAnnotations;

namespace Veterinaria_AppWeb.Models
{
    // Historial de stock. Los movimientos los crea StockService junto con el cambio de Producto.Stock.
    public class MovimientoStock
    {
        [Key]
        public int Id_MovimientoStock { get; set; }

        public int Id_Producto { get; set; }
        public Producto? Producto { get; set; }

        public DateTime Fecha { get; set; } = DateTime.Now;

        public TipoMovimientoStock Tipo { get; set; }

        // Con signo: entradas positivas, salidas negativas
        public int Cantidad { get; set; }

        // Stock del producto después del movimiento
        public int StockResultante { get; set; }

        [StringLength(200)]
        public string? Motivo { get; set; }

        // Origen del movimiento, si tiene (por ejemplo "Venta" y 123)
        [StringLength(50)]
        public string? ReferenciaTipo { get; set; }

        public int? ReferenciaId { get; set; }

        // Datos históricos del usuario, sin FK. Null si lo generó el sistema.
        [StringLength(450)]
        public string? UsuarioId { get; set; }

        // 256: si falta el nombre completo se guarda el UserName, que admite ese largo
        [Required]
        [StringLength(256)]
        public string UsuarioNombre { get; set; } = string.Empty;
    }
}
