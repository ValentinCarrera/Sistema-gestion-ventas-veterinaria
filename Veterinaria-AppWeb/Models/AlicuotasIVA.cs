using System.Globalization;

namespace Veterinaria_AppWeb.Models
{
    // Único lugar donde se definen las alícuotas de IVA de productos y servicios.
    public static class AlicuotasIVA
    {
        public const decimal General = 21m;

        public static readonly IReadOnlyList<decimal> Permitidas = [General, 10.5m, 0m];

        // La base devuelve 21.00, 10.50 y 0.00, y el desplegable compara como texto:
        // se devuelve el valor tal como figura en Permitidas para que quede seleccionado.
        public static decimal Normalizar(decimal alicuota)
        {
            foreach (var permitida in Permitidas)
            {
                if (permitida == alicuota) return permitida;
            }
            return alicuota;
        }

        // Texto para mostrar, con coma decimal: "21 %", "10,5 %", "0 %"
        public static string Texto(decimal alicuota) =>
            alicuota.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',') + " %";
    }
}
