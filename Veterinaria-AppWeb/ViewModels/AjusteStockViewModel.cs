using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Veterinaria_AppWeb.ViewModels
{
    public enum ModoAjusteStock
    {
        SumarORestar,
        Inventario
    }

    // Motivos que se pueden elegir al ajustar el stock. Se guardan con este mismo texto,
    // salvo "Otro", que se guarda como "Otro: {texto}".
    public static class MotivosAjusteStock
    {
        public const string Inventario = "Inventario";
        public const string Otro = "Otro";
        public const string PrefijoOtro = Otro + ": ";

        // Con el prefijo no puede superar los 200 caracteres de MovimientoStock.Motivo
        public const int LargoMaximoOtro = 194;

        public static readonly IReadOnlyList<string> Todos =
            new[] { "Merma", "Rotura", Inventario, "Reposición", Otro };
    }

    // Las reglas dependen del modo y del stock de la base: las valida ProductosController.AjustarStock
    public class AjusteStockViewModel
    {
        public int Id_Producto { get; set; }

        // Solo para mostrar: lo completa el controlador
        [BindNever]
        public string? Nombre { get; set; }

        // Al enviar el formulario trae el stock que mostraba la pantalla,
        // para detectar si cambió mientras se contaba
        public int? StockActual { get; set; }

        // Sin valor por defecto: si no llega, se rechaza
        [Display(Name = "Modo")]
        public ModoAjusteStock? Modo { get; set; }

        // Solo en el modo SumarORestar. Con signo: positiva suma, negativa resta
        [Display(Name = "Cantidad")]
        public int? Cantidad { get; set; }

        // Solo en el modo Inventario
        [Display(Name = "Cantidad contada")]
        public int? Contado { get; set; }

        [Display(Name = "Motivo")]
        public string? Motivo { get; set; }

        // Solo con el motivo "Otro"
        [Display(Name = "Detalle del motivo")]
        public string? MotivoOtro { get; set; }
    }
}
