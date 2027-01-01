using System.Text.RegularExpressions;

namespace Veterinaria_AppWeb.Tests
{
    // Todo layout que deje a las vistas agregar scripts tiene que cargar jQuery antes: la validación
    // del navegador depende de eso. Lee los archivos, para alcanzar también a un layout nuevo.
    public sealed class LayoutsJQueryTests
    {
        private static readonly Regex SeccionScripts = new(@"RenderSection(Async)?\(\s*""Scripts""");

        private static readonly Regex ScriptDeJQuery =
            new(@"<script\b[^>]*\bsrc=""~?/lib/jquery/dist/jquery(\.min)?\.js""");

        [Fact]
        public void Layouts_ConSeccionScripts_CarganJQueryUnaVezYAntes()
        {
            var app = CarpetaDeLaApp();
            var layouts = Directory.EnumerateFiles(app, "*.cshtml", SearchOption.AllDirectories)
                .Select(ruta => (Relativa: Path.GetRelativePath(app, ruta).Replace('\\', '/'),
                    Texto: File.ReadAllText(ruta)))
                .Where(a => !a.Relativa.Split('/').Any(c => c is "bin" or "obj"))
                .Where(a => SeccionScripts.IsMatch(a.Texto))
                .ToList();
            // Para que no pase en verde por no haber encontrado los archivos
            Assert.Contains(layouts, a => a.Relativa == "Views/Shared/_Layout.cshtml");
            Assert.Contains(layouts, a => a.Relativa == "Views/Shared/_LayoutCuenta.cshtml");

            var sinJQuery = layouts.Where(a => !CargaJQueryAntes(a.Texto)).Select(a => a.Relativa).ToList();

            Assert.True(sinJQuery.Count == 0,
                "Estos layouts no cargan jQuery una sola vez antes de la sección Scripts: "
                + string.Join(", ", sinJQuery));
        }

        [Theory]
        [InlineData("<script src=\"~/lib/jquery/dist/jquery.min.js\"></script>\n@RenderSection(\"Scripts\", false)")]
        [InlineData("<script src=\"~/lib/jquery/dist/jquery.js\"></script>\n@await RenderSectionAsync(\"Scripts\")")]
        public void Detector_ReconoceUnLayoutConJQuery(string layout)
        {
            Assert.True(CargaJQueryAntes(layout));
        }

        [Theory]
        // sin jQuery
        [InlineData("@RenderSection(\"Scripts\", false)")]
        // solo el validador
        [InlineData("<script src=\"~/lib/jquery-validation/dist/jquery.validate.min.js\"></script>\n"
            + "@RenderSection(\"Scripts\", false)")]
        // comentado con Razor y con HTML
        [InlineData("@* <script src=\"~/lib/jquery/dist/jquery.min.js\"></script> *@\n@RenderSection(\"Scripts\", false)")]
        [InlineData("<!-- <script src=\"~/lib/jquery/dist/jquery.min.js\"></script> -->\n@RenderSection(\"Scripts\", false)")]
        // después de los scripts de la vista
        [InlineData("@RenderSection(\"Scripts\", false)\n<script src=\"~/lib/jquery/dist/jquery.min.js\"></script>")]
        // repetido
        [InlineData("<script src=\"~/lib/jquery/dist/jquery.min.js\"></script>\n"
            + "<script src=\"~/lib/jquery/dist/jquery.min.js\"></script>\n@RenderSection(\"Scripts\", false)")]
        public void Detector_MarcaUnLayoutQueNoCargaBienJQuery(string layout)
        {
            Assert.False(CargaJQueryAntes(layout));
        }

        private static bool CargaJQueryAntes(string layout)
        {
            var sinComentarios = Regex.Replace(layout, @"@\*.*?\*@|<!--.*?-->", "", RegexOptions.Singleline);
            var scripts = ScriptDeJQuery.Matches(sinComentarios);
            var seccion = SeccionScripts.Match(sinComentarios);
            return scripts.Count == 1 && seccion.Success && scripts[0].Index < seccion.Index;
        }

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
