using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Veterinaria_AppWeb.Tests
{
    // Pone la cultura de la app (o la indicada) como actual y restaura la anterior al liberarse.
    public sealed class CulturaDePrueba : IDisposable
    {
        private readonly CultureInfo _anterior = CultureInfo.CurrentCulture;
        private readonly CultureInfo _anteriorUI = CultureInfo.CurrentUICulture;

        public CulturaDePrueba(CultureInfo? cultura = null)
        {
            CultureInfo.CurrentCulture = cultura ?? CulturaApp.Crear();
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _anterior;
            CultureInfo.CurrentUICulture = _anteriorUI;
        }
    }

    public static class TextoHtml
    {
        // Decodifica entidades (&#xA0;), cambia el espacio duro por uno común y junta los blancos
        public static string Normalizar(string texto) =>
            Regex.Replace(WebUtility.HtmlDecode(texto).Replace('\u00A0', ' '), @"\s+", " ");

        // Todos los importes que aparecen en el texto, en orden
        public static List<string> Importes(string html) =>
            Regex.Matches(Normalizar(html), @"-?\$ ?-?\d[\d.,]*")
                .Select(m => m.Value)
                .ToList();

        // Atributos del único <input> con ese name
        public static Dictionary<string, string> Input(string html, string nombre) =>
            Assert.Single(Inputs(html), i => i.GetValueOrDefault("name") == nombre);

        public static List<Dictionary<string, string>> Inputs(string html) =>
            Regex.Matches(html, @"<input\b[^>]*>")
                .Select(m => Regex.Matches(m.Value, "([\\w-]+)=\"([^\"]*)\"")
                    .ToDictionary(a => a.Groups[1].Value, a => WebUtility.HtmlDecode(a.Groups[2].Value)))
                .ToList();
    }
}
