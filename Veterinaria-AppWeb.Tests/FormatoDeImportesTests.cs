using System.Text.RegularExpressions;

namespace Veterinaria_AppWeb.Tests
{
    // Los importes se muestran siempre con "C". Con un formato de número ("N", "F", "#,##0.00")
    // o con toFixed, en la cultura de la app el punto sería decimal y de miles a la vez.
    public sealed class FormatoDeImportesTests
    {
        private static readonly Regex[] FormatosDeNumero =
        {
            new(@"\bToString\(\s*[$@]?""[NnFf]\d*"""),                 // ToString("N2")
            new(@"\{[^{}""]*[\w\)\]\?]:[NnFf]\d*\}"),                  // {0:N2}, {precio:F2}
            new(@"DataFormatString\s*=\s*""[NnFf]\d*"""),               // [DisplayFormat]
            new(@"(ToString\(\s*""|:)[#0]*(#,#|,##0|0\.00)[#0.,]*[""}]"), // "#,##0.00", "0.00"
            new(@"\.toFixed\(")                                          // en los scripts
        };

        [Theory]
        [InlineData("@p.Precio.ToString(\"N2\")")]
        [InlineData("@total.ToString(\"n\", ars)")]
        [InlineData("x.ToString(\"F2\")")]
        [InlineData("[DisplayFormat(DataFormatString = \"{0:N2}\")]")]
        [InlineData("Text = $\"{p.Nombre} - ${p.Precio:F2}\"")]
        [InlineData("string.Format(\"{0:#,##0.00}\", total)")]
        [InlineData("total.ToString(\"0.00\")")]
        [InlineData("elemento.textContent = total.toFixed(2);")]
        public void Detector_ReconoceUnFormatoDeNumero(string linea)
        {
            Assert.True(TieneFormatoDeNumero(linea));
        }

        [Theory]
        [InlineData("@p.Precio.ToString(\"C\")")]
        [InlineData("[DisplayFormat(DataFormatString = \"{0:C}\")]")]
        [InlineData("alicuota.ToString(\"0.##\", CultureInfo.InvariantCulture)")]
        [InlineData("@v.Fecha.ToString(\"dd/MM/yyyy HH:mm\")")]
        [InlineData("@t.Horario.ToString(@\"hh\\:mm\")")]
        public void Detector_NoMarcaMonedaAlicuotasNiFechas(string linea)
        {
            Assert.False(TieneFormatoDeNumero(linea));
        }

        [Fact]
        public void App_NingunaVistaNiClaseUsaFormatoDeNumero()
        {
            var app = CarpetaDeLaApp();
            var archivos = Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories)
                .Select(ruta => (Ruta: ruta, Relativa: Path.GetRelativePath(app, ruta).Replace('\\', '/')))
                .Where(a => a.Relativa.EndsWith(".cs") || a.Relativa.EndsWith(".cshtml")
                    || (a.Relativa.StartsWith("wwwroot/js/") && a.Relativa.EndsWith(".js")))
                .Where(a => !a.Relativa.Split('/').Any(c => c is "bin" or "obj" or "Migrations" or "lib"))
                .ToList();
            // Para que no pase en verde por no haber encontrado los archivos
            Assert.Contains(archivos, a => a.Relativa == "Views/Ventas/Create.cshtml");
            Assert.Contains(archivos, a => a.Relativa == "Controllers/VentasController.cs");

            var encontrados = archivos
                .SelectMany(a => File.ReadLines(a.Ruta)
                    .Select((texto, indice) => (texto, linea: indice + 1))
                    .Where(l => TieneFormatoDeNumero(l.texto))
                    .Select(l => $"{a.Relativa}:{l.linea}: {l.texto.Trim()}"))
                .ToList();

            Assert.True(encontrados.Count == 0,
                "Hay formatos de número; los importes van con \"C\":\n" + string.Join("\n", encontrados));
        }

        private static bool TieneFormatoDeNumero(string linea) =>
            FormatosDeNumero.Any(formato => formato.IsMatch(linea));

        private static string CarpetaDeLaApp()
        {
            var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
            while (carpeta != null && !File.Exists(Path.Combine(carpeta.FullName, "Veterinaria-AppWeb.sln")))
            {
                carpeta = carpeta.Parent;
            }
            Assert.NotNull(carpeta);
            return Path.Combine(carpeta.FullName, "Veterinaria-AppWeb");
        }
    }
}
