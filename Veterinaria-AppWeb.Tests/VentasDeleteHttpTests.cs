using System.Net;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Eliminar una venta a través de la app real: permisos, antiforgery y el aviso en el listado.
    public sealed class VentasDeleteHttpTests : IDisposable
    {
        private const string Aviso = "La venta ya había sido eliminada. No se hicieron cambios.";

        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        // ---------- Permisos ----------

        [Fact]
        public async Task SinSesion_Post_MandaAlLoginYNoModificaNada()
        {
            var (venta, producto) = Sembrar();
            using var cliente = _fabrica.CrearCliente();

            var respuesta = await Enviar(cliente, venta, token: null);

            AssertRedirigeA("/Cuenta/Login", respuesta);
            AssertSinCambios(venta, producto);
        }

        [Fact]
        public async Task Empleado_PostConTokenValido_NoAccedeYNoModificaNada()
        {
            var (venta, producto) = Sembrar();
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);
            var token = SesionDePrueba.Token(await cliente.GetStringAsync("/Cuenta/CambiarPassword"));

            var respuesta = await Enviar(cliente, venta, token);

            AssertRedirigeA("/Cuenta/AccesoDenegado", respuesta);
            AssertSinCambios(venta, producto);
        }

        [Fact]
        public async Task Administrador_PostSinAntiforgery_SeRechazaYNoModificaNada()
        {
            var (venta, producto) = Sembrar();
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var respuesta = await Enviar(cliente, venta, token: null);

            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            AssertSinCambios(venta, producto);
        }

        // ---------- Venta eliminada por otra petición ----------

        [Fact]
        public async Task Administrador_LaVentaSeEliminaMientrasTanto_ElListadoMuestraElAvisoUnaVez()
        {
            var (venta, producto) = Sembrar();
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);
            var token = SesionDePrueba.Token(await cliente.GetStringAsync($"/Ventas/Delete/{venta}"));
            var otraPeticion = new AntesDeLaTransaccion(() =>
            {
                _fabrica.EnBase(c =>
                {
                    c.Ventas.Remove(c.Ventas.Single(v => v.Id_venta == venta));
                    c.SaveChanges();
                });
                return Task.CompletedTask;
            });
            // Se activa recién acá: cada contexto nuevo de la app toma los interceptores vigentes
            _fabrica.Interceptores = new[] { otraPeticion };

            var respuesta = await Enviar(cliente, venta, token);

            Assert.True(otraPeticion.SeEjecuto, "No se llegó a simular la otra petición.");
            AssertRedirigeA("/Ventas", respuesta);
            var listado = await cliente.GetStringAsync(respuesta.Headers.Location);
            Assert.Contains($"<div class=\"alert alert-danger\">{Aviso}</div>", TextoHtml.Normalizar(listado));
            Assert.DoesNotContain(Aviso, TextoHtml.Normalizar(await cliente.GetStringAsync("/Ventas")));
            // La reposición de esta petición se deshizo
            _fabrica.EnBase(c =>
            {
                Assert.Empty(c.Ventas);
                Assert.Equal(7, c.Productos.Single(p => p.Id_Producto == producto).Stock);
                Assert.Empty(c.MovimientosStock);
            });
        }

        // ---------- Preparación y verificación ----------

        // Venta de 3 unidades de un producto al que le quedan 7
        private (int Venta, int Producto) Sembrar()
        {
            var producto = _fabrica.Guardar(new Producto
            {
                Nombre = "Alimento", Categoria = "General", Stock = 7, Precio = 100m
            });
            var venta = new Venta
            {
                FormaDePago = "Efectivo",
                MontoTotal = 300m,
                Detalles = new List<DetalleVenta>
                {
                    new() { Id_producto = producto, Cantidad = 3, PrecioUnitario = 100m, Subtotal = 300m }
                }
            };
            _fabrica.EnBase(c =>
            {
                c.Ventas.Add(venta);
                c.SaveChanges();
            });
            return (venta.Id_venta, producto);
        }

        private static Task<HttpResponseMessage> Enviar(HttpClient cliente, int venta, string? token)
        {
            var campos = new Dictionary<string, string> { ["Id_venta"] = venta.ToString() };
            if (token != null) campos["__RequestVerificationToken"] = token;
            return cliente.PostAsync($"/Ventas/Delete/{venta}", new FormUrlEncodedContent(campos));
        }

        private void AssertSinCambios(int venta, int producto) =>
            _fabrica.EnBase(c =>
            {
                var guardada = Assert.Single(c.Ventas.Include(v => v.Detalles).ToList());
                Assert.Equal(venta, guardada.Id_venta);
                Assert.Single(guardada.Detalles);
                Assert.Equal(7, c.Productos.Single(p => p.Id_Producto == producto).Stock);
                Assert.Empty(c.MovimientosStock);
            });

        private static void AssertRedirigeA(string ruta, HttpResponseMessage respuesta)
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var destino = new Uri(new Uri("https://localhost"), respuesta.Headers.Location!);
            Assert.Equal(ruta, destino.AbsolutePath);
        }
    }
}
