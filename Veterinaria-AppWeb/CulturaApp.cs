using System.Globalization;

namespace Veterinaria_AppWeb
{
    /// <summary>
    /// Cultura es-AR de la aplicación, con separadores decimales distintos en moneda y en números.
    /// </summary>
    public static class CulturaApp
    {
        // Moneda: coma decimal y punto de miles ($ 1.500,25).
        // Números: punto decimal, porque así envían los decimales los <input type="number">
        // y así están escritos los límites de los [Range].
        // Los importes se muestran siempre con "C", nunca con "N": con "N" el punto
        // sería separador decimal y de miles a la vez.
        public static CultureInfo Crear()
        {
            // Sin las personalizaciones regionales del Windows donde corre la app.
            var cultura = new CultureInfo("es-AR", useUserOverride: false);
            cultura.NumberFormat.NumberDecimalSeparator = ".";
            cultura.NumberFormat.CurrencyDecimalSeparator = ",";
            cultura.NumberFormat.CurrencyGroupSeparator = ".";
            return cultura;
        }
    }
}
