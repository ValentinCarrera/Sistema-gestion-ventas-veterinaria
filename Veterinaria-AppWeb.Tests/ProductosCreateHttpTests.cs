using System.Net;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Alta de productos a través de la app real: permisos y antiforgery.
    public sealed class ProductosCreateHttpTests : IDisposable
    {
        private const string Ruta = "/Productos/Create";

        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        [Fact]
        public async Task SinSesion_Post_MandaAlLoginYNoCreaNada()
        {
            using var cliente = _fabrica.CrearCliente();

            var respuesta = await Enviar(cliente, token: null);

            AssertRedirigeA("/Cuenta/Login", respuesta);
            AssertNoSeCreoNada();
        }

        [Fact]
        public async Task Empleado_PostConTokenValido_NoAccedeYNoCreaNada()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);
            var token = SesionDePrueba.Token(await cliente.GetStringAsync("/Cuenta/CambiarPassword"));

            var respuesta = await Enviar(cliente, token);

            AssertRedirigeA("/Cuenta/AccesoDenegado", respuesta);
            AssertNoSeCreoNada();
        }

        [Fact]
        public async Task Administrador_PostSinAntiforgery_SeRechazaYNoCreaNada()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var respuesta = await Enviar(cliente, token: null);

            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            AssertNoSeCreoNada();
        }

        // Control: los mismos datos, con permiso y token, sí crean el producto
        [Fact]
        public async Task Administrador_PostConToken_CreaElProductoConSuMovimientoInicial()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);
            var token = SesionDePrueba.Token(await cliente.GetStringAsync(Ruta));

            var respuesta = await Enviar(cliente, token);

            AssertRedirigeA("/Productos", respuesta);
            _fabrica.EnBase(c =>
            {
                Assert.Equal(4, Assert.Single(c.Productos).Stock);
                Assert.Equal(TipoMovimientoStock.Inicial, Assert.Single(c.MovimientosStock).Tipo);
            });
        }

        private static Task<HttpResponseMessage> Enviar(HttpClient cliente, string? token)
        {
            var campos = new Dictionary<string, string>
            {
                ["Nombre"] = "Alimento",
                ["Categoria"] = "General",
                ["Stock"] = "4",
                ["StockMinimo"] = "1",
                ["CostoNeto"] = "50",
                ["AlicuotaIVA"] = "21",
                ["Precio"] = "100"
            };
            if (token != null) campos["__RequestVerificationToken"] = token;
            return cliente.PostAsync(Ruta, new FormUrlEncodedContent(campos));
        }

        private void AssertNoSeCreoNada() =>
            _fabrica.EnBase(c =>
            {
                Assert.Empty(c.Productos);
                Assert.Empty(c.MovimientosStock);
                Assert.Empty(c.Ventas);
            });

        private static void AssertRedirigeA(string ruta, HttpResponseMessage respuesta)
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var destino = new Uri(new Uri("https://localhost"), respuesta.Headers.Location!);
            Assert.Equal(ruta, destino.AbsolutePath);
        }
    }
}
