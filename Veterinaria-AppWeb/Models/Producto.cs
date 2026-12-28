using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Veterinaria_AppWeb.Models
{
    public class Producto
    {
        [Key]
        public int Id_Producto { get; set; }

        // Opcional; único cuando está cargado (índice en VeterinariaContext)
        [StringLength(50)]
        public string? Codigo { get; set; }

        [Required]
        [StringLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Categoria { get; set; } = string.Empty;

        [Required]
        public int Stock { get; set; }

        // Precio final, con IVA incluido
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Precio { get; set; }

        // Sin IVA
        [Column(TypeName = "decimal(18,2)")]
        public decimal CostoNeto { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal AlicuotaIVA { get; set; } = AlicuotasIVA.General;

        public int StockMinimo { get; set; }

        public bool Activo { get; set; } = true;

    }
}
