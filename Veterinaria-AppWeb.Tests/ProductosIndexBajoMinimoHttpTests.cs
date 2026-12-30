using System.Text.RegularExpressions;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Insignia "Bajo mínimo" y botón Movimientos del listado, a través de la app real
    public sealed class ProductosIndexBajoMinimoHttpTests : IDisposable
    {
        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        [Theory]
        [InlineData(true, 5, 5, true)]
        [InlineData(true, 4, 5, true)]
        [InlineData(true, 0, 5, true)]
        [InlineData(true, 6, 5, false)]
        [InlineData(true, 0, 0, false)]
        [InlineData(true, 3, 0, false)]
        [InlineData(false, 0, 5, false)]
        [InlineData(false, 5, 5, false)]
        public async Task Index_InsigniaBajoMinimo(bool activo, int stock, int minimo, bool esperada)
        {
            Producto("Alimento", activo, stock, minimo);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var fila = Assert.Single(Filas(await cliente.GetStringAsync("/Productos?estado=todos")));

            Assert.Equal(esperada, fila.Contains("Bajo mínimo"));
        }

        [Theory]
        [InlineData(Roles.Administrador)]
        [InlineData(Roles.Empleado)]
        public async Task Index_BotonMovimientosEnActivosEInactivos(string rol)
        {
            var activo = Producto("Alimento", true, 10, 0);
            var inactivo = Producto("Collar", false, 10, 0);
            using var cliente = await _fabrica.IniciarSesion(rol);

            var html = await cliente.GetStringAsync("/Productos?estado=todos");

            var enlaces = Regex
                .Matches(html, "<a\\b[^>]*href=\"/Productos/Movimientos/(\\d+)\"[^>]*>Movimientos</a>")
                .Select(m => int.Parse(m.Groups[1].Value));
            Assert.Equal(new[] { activo, inactivo }.Order(), enlaces.Order());
        }

        private int Producto(string nombre, bool activo, int stock, int minimo) =>
            _fabrica.Guardar(new Producto
            {
                Nombre = nombre, Categoria = "General", Stock = stock, StockMinimo = minimo,
                Precio = 100m, Activo = activo
            });

        private static List<string> Filas(string html) =>
            Regex.Matches(Regex.Match(html, "<tbody>(.*?)</tbody>", RegexOptions.Singleline).Groups[1].Value,
                    "<tr>.*?</tr>", RegexOptions.Singleline)
                .Select(m => TextoHtml.Normalizar(m.Value))
                .ToList();
    }
}
