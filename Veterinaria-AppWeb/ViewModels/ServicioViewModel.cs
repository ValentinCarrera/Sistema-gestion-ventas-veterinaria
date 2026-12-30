using System.ComponentModel.DataAnnotations;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.ViewModels
{
    public class ServicioViewModel
    {
        public int Id_Servicio { get; set; }

        [Required(ErrorMessage = "El nombre del servicio es obligatorio")]
        [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres")]
        public string? Nombre { get; set; }

        [StringLength(200, ErrorMessage = "La descripción no puede superar los 200 caracteres")]
        public string? Descripcion { get; set; }

        [Display(Name = "Precio sugerido (IVA incluido)")]
        [Range(typeof(decimal), "0", "9999999999", ErrorMessage = "El precio sugerido debe ser 0 o mayor")]
        [DataType(DataType.Currency)]
        public decimal? PrecioFinal { get; set; }

        private decimal _alicuotaIVA = AlicuotasIVA.General;

        // Se normaliza (21.00 -> 21) para que el desplegable marque la opción correcta
        [Display(Name = "Alícuota de IVA")]
        [AlicuotaIVAPermitida]
        public decimal AlicuotaIVA
        {
            get => _alicuotaIVA;
            set => _alicuotaIVA = AlicuotasIVA.Normalizar(value);
        }

        // Solo para mostrar el estado: no se edita desde el formulario
        public bool Activo { get; set; } = true;
    }
}
