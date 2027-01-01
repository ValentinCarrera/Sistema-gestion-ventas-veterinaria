using System.ComponentModel.DataAnnotations;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.ViewModels
{
    public class ProductoViewModel
    {
        public int Id_Producto { get; set; }

        [Display(Name = "Código")]
        [StringLength(50, ErrorMessage = "El código no puede superar los 50 caracteres")]
        public string? Codigo { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio")]
        [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres")]
        public string? Nombre { get; set; }

        [Required(ErrorMessage = "La categoría es obligatoria")]
        [StringLength(50, ErrorMessage = "La categoría no puede superar los 50 caracteres")]
        public string? Categoria { get; set; }

        [Required(ErrorMessage = "El stock es obligatorio")]
        [Range(0, int.MaxValue, ErrorMessage = "El stock debe ser 0 o mayor")]
        public int Stock { get; set; }

        [Display(Name = "Stock mínimo")]
        [Required(ErrorMessage = "El stock mínimo es obligatorio")]
        [Range(0, int.MaxValue, ErrorMessage = "El stock mínimo debe ser 0 o mayor")]
        public int StockMinimo { get; set; }

        [Display(Name = "Costo neto (sin IVA)")]
        [Required(ErrorMessage = "El costo es obligatorio")]
        [Range(typeof(decimal), "0", "9999999999", ErrorMessage = "El costo debe ser 0 o mayor")]
        [DataType(DataType.Currency)]
        public decimal CostoNeto { get; set; }

        private decimal _alicuotaIVA = AlicuotasIVA.General;

        // Se normaliza (21.00 -> 21) para que el desplegable marque la opción correcta
        [Display(Name = "Alícuota de IVA")]
        [AlicuotaIVAPermitida]
        public decimal AlicuotaIVA
        {
            get => _alicuotaIVA;
            set => _alicuotaIVA = AlicuotasIVA.Normalizar(value);
        }

        [Display(Name = "Precio final (IVA incluido)")]
        [Required(ErrorMessage = "El precio es obligatorio")]
        [Range(typeof(decimal), "0", "9999999999", ErrorMessage = "El precio debe ser 0 o mayor")]
        [DataType(DataType.Currency)]
        public decimal Precio { get; set; }

        // Solo para mostrar el estado: no se edita desde el formulario
        public bool Activo { get; set; } = true;

        public bool BajoMinimo => ReglaBajoMinimo.Cumple(Activo, Stock, StockMinimo);
    }
}
