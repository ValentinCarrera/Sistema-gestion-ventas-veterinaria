using System.Net;
using System.Text.RegularExpressions;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Lo que la app real manda al navegador para que valide los formularios: scripts y atributos data-val-*.
    // No ejecuta JavaScript.
    public sealed class ValidacionEnNavegadorHttpTests : IDisposable
    {
        private const string JQuery = "/lib/jquery/dist/jquery.min.js";

        // En este orden: cada uno usa lo que define el anterior
        private static readonly string[] ScriptsDeValidacion =
        {
            JQuery,
            "/lib/jquery-validation/dist/jquery.validate.min.js",
            "/js/validacion-es.js",
            "/lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.min.js"
        };

        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        // ---------- Scripts ----------

        [Fact]
        public async Task Login_SinSesion_CargaJQueryUnaVezYAntesDeLosScriptsDeValidacion()
        {
            using var cliente = _fabrica.CrearCliente();

            var html = await cliente.GetStringAsync("/Cuenta/Login");

            Assert.Equal(ScriptsDeValidacion, ScriptsDeJQueryYValidacion(html));
        }

        [Theory]
        [InlineData("/Cuenta/CambiarPassword")]
        [InlineData("/Productos/Create")]
        [InlineData("/Servicios/Create")]
        [InlineData("/Turnos/Create")]
        [InlineData("/Usuarios/Create")]
        [InlineData("/Ventas/Create")]
        public async Task Formulario_ConSesion_CargaJQueryUnaVezYAntesDeLosScriptsDeValidacion(string ruta)
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync(ruta);

            Assert.Equal(ScriptsDeValidacion, ScriptsDeJQueryYValidacion(html));
        }

        [Fact]
        public async Task ScriptsDeValidacion_PedidosSinSesion_RespondenJavaScriptNoVacio()
        {
            using var cliente = _fabrica.CrearCliente();
            // Las direcciones salen de la página, no de la lista de este test
            var direcciones = ScriptsDeJQueryYValidacion(await cliente.GetStringAsync("/Cuenta/Login"));
            Assert.Equal(ScriptsDeValidacion.Length, direcciones.Count);

            foreach (var direccion in direcciones)
            {
                var respuesta = await cliente.GetAsync(direccion);

                Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{direccion}: {respuesta.StatusCode}");
                Assert.Contains("javascript", respuesta.Content.Headers.ContentType?.MediaType);
                Assert.False(string.IsNullOrWhiteSpace(await respuesta.Content.ReadAsStringAsync()), direccion);
            }
        }

        [Theory]
        [InlineData("")]                                                                  // sin jQuery
        [InlineData("<!-- <script src=\"/lib/jquery/dist/jquery.min.js\"></script> -->")] // comentado
        [InlineData("<script src=\"/lib/jquery/dist/jquery.min.js\"></script>"            // repetido
            + "<script src=\"/lib/jquery/dist/jquery.min.js\"></script>")]
        public void Detector_SinJQueryOConJQueryRepetido_NoCoincideConLoEsperado(string lineaDeJQuery)
        {
            var validacion = string.Concat(ScriptsDeValidacion.Skip(1).Select(s => $"<script src=\"{s}\"></script>"));

            Assert.NotEqual(ScriptsDeValidacion, ScriptsDeJQueryYValidacion(lineaDeJQuery + validacion));
        }

        // Es a propósito: el script de esa pantalla bloquea el botón al enviar
        [Fact]
        public async Task AjustarStock_NoCargaLosScriptsDeValidacion()
        {
            var id = _fabrica.Guardar(new Producto { Nombre = "Alimento", Categoria = "General", Precio = 100m });
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync($"/Productos/AjustarStock/{id}");

            Assert.Contains("id=\"ajusteForm\"", html);
            // jQuery sí llega, porque lo pone el layout
            Assert.Equal(new[] { JQuery }, ScriptsDeJQueryYValidacion(html));
        }

        // ---------- Mensajes en español ----------

        [Fact]
        public async Task VentasCreate_LosMensajesDeCantidadYPrecioEstanEnEspanol()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync("/Ventas/Create");

            // El primer renglón y la plantilla de los que se agregan
            foreach (var renglon in new[] { "Detalles[0]", "Detalles[__index__]" })
            {
                var precio = TextoHtml.Input(html, $"{renglon}.PrecioUnitario");
                Assert.Equal("El precio unitario es obligatorio", precio["data-val-required"]);
                Assert.Equal("El campo Precio Unitario debe ser un número", precio["data-val-number"]);
                Assert.Equal("La cantidad es obligatoria",
                    TextoHtml.Input(html, $"{renglon}.Cantidad")["data-val-required"]);
            }
        }

        [Fact]
        public async Task TurnosCreate_LaFechaAnteriorAHoySeAvisaEnEspanol()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync("/Turnos/Create");

            var dia = TextoHtml.Input(html, "Dia");
            Assert.NotEmpty(dia["min"]); // sin min, el mensaje no se usaría
            Assert.Equal("La fecha no puede ser anterior a hoy", dia["data-msg-min"]);
        }

        // ---------- Renglones de ventas ----------

        [Fact]
        public async Task VentasCreate_LaPlantillaTraeReglasYLugarParaLosMensajesDeCadaCampo()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync("/Ventas/Create");

            foreach (var campo in new[] { "Cantidad", "PrecioUnitario" })
            {
                var input = TextoHtml.Input(html, $"Detalles[__index__].{campo}");
                Assert.Equal("true", input["data-val"]);
                Assert.NotEmpty(input["data-val-required"]);
                Assert.NotEmpty(input["data-val-range"]);
            }
            // MVC solo lo genera para los decimales; la cantidad es un entero
            Assert.NotEmpty(TextoHtml.Input(html, "Detalles[__index__].PrecioUnitario")["data-val-number"]);
            foreach (var campo in new[] { "Id_producto", "Id_servicio", "Cantidad", "PrecioUnitario" })
            {
                Assert.Single(Regex.Matches(html,
                    $@"<span\b[^>]*data-valmsg-for=""Detalles\[__index__\]\.{campo}"""));
            }
        }

        // Si estuviera adentro, sus campos vacíos se validarían y enviarían con la venta
        [Fact]
        public async Task VentasCreate_LaPlantillaQuedaFueraDelFormulario()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync("/Ventas/Create");

            var formulario = Assert.Single(
                Regex.Matches(html, @"<form\b[^>]*id=""ventaForm"".*?</form>", RegexOptions.Singleline)).Value;
            Assert.Contains("name=\"Detalles[0].Cantidad\"", formulario);
            Assert.DoesNotContain("__index__", formulario);
            Assert.Contains("name=\"Detalles[__index__].Cantidad\"", html);
        }

        // jquery-validate apaga la validación del navegador y solo aplica step si está escrito:
        // sin él, una cantidad como 2.5 se envía al servidor
        [Fact]
        public async Task VentasCreate_LaCantidadSoloAceptaEnteros()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync("/Ventas/Create");

            foreach (var renglon in new[] { "Detalles[0]", "Detalles[__index__]" })
            {
                Assert.Equal("1", TextoHtml.Input(html, $"{renglon}.Cantidad")["step"]);
            }
        }

        // ---------- Ayudas ----------

        // Los src de jQuery y de la validación, en el orden de la página y sin contar los comentados
        private static List<string> ScriptsDeJQueryYValidacion(string html) =>
            Regex.Matches(Regex.Replace(html, "<!--.*?-->", "", RegexOptions.Singleline),
                    @"<script\b[^>]*\bsrc=""([^""]*)""")
                .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))
                .Where(src => src.Contains("jquery") || src.Contains("validacion"))
                .ToList();
    }
}
