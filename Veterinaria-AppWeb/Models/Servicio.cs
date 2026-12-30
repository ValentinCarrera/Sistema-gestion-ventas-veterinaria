using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Veterinaria_AppWeb.Models
{
    public class Servicio
    {
        [Key]
        public int Id_Servicio { get; set; }

        [Required]
        [StringLength(100)]
        public string? Nombre { get; set; }

        [StringLength(200)]
        public string? Descripcion { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal AlicuotaIVA { get; set; } = AlicuotasIVA.General;

        // Precio sugerido, con IVA incluido
        [Column(TypeName = "decimal(18,2)")]
        public decimal? PrecioFinal { get; set; }

        public bool Activo { get; set; } = true;
    }
}
