using System.Text.RegularExpressions;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Página de inicio a través de la app real: productos bajo el mínimo y turnos de la semana
    public sealed class HomeControllerTests : IDisposable
    {
        private const string Ninguno = "Ningún producto está bajo el mínimo.";

        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        // ---------- Bajo el mínimo ----------

        [Theory]
        [InlineData(Roles.Administrador)]
        [InlineData(Roles.Empleado)]
        public async Task Index_SoloActivosConMinimoYStockQueNoLoSupera(string rol)
        {
            Producto("Igual", stock: 5, minimo: 5);
            Producto("Debajo", stock: 3, minimo: 5);
            Producto("Encima", stock: 6, minimo: 5);
            Producto("SinMinimo", stock: 0, minimo: 0);
            Producto("Inactivo", stock: 0, minimo: 5, activo: false);
            using var cliente = await _fabrica.IniciarSesion(rol);

            var html = await cliente.GetStringAsync("/");

            Assert.Equal(
                new[] { "Debajo|3|5|2", "Igual|5|5|0" },
                Tabla(html, "Faltante").Select(f => string.Join('|', f)));
            Assert.DoesNotContain("Mostrando", html);
            Assert.DoesNotContain(Ninguno, TextoHtml.Normalizar(html));
        }

        [Fact]
        public async Task Index_OrdenaPorFaltanteDescendenteYLuegoPorNombre()
        {
            Producto("Correa", stock: 8, minimo: 10);    // faltan 2
            Producto("Bozal", stock: 0, minimo: 7);      // faltan 7
            Producto("Alimento", stock: 18, minimo: 20); // faltan 2
            Producto("Shampoo", stock: 1, minimo: 4);    // faltan 3
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await cliente.GetStringAsync("/");

            Assert.Equal(
                new[] { "Bozal", "Shampoo", "Alimento", "Correa" },
                Tabla(html, "Faltante").Select(f => f[0]));
        }

        [Theory]
        [InlineData(9, 9, null)]
        [InlineData(10, 10, null)]
        [InlineData(11, 10, "Mostrando 10 de 11")]
        [InlineData(23, 10, "Mostrando 10 de 23")]
        public async Task Index_MuestraComoMaximo10YAvisaCuantosSon(int cantidad, int filas, string? aviso)
        {
            // El producto i tiene faltante i: se siembran de menor a mayor
            for (var i = 1; i <= cantidad; i++)
            {
                Producto($"P{i:00}", stock: 0, minimo: i);
            }
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await cliente.GetStringAsync("/");

            Assert.Equal(
                Enumerable.Range(0, filas).Select(n => $"P{cantidad - n:00}"),
                Tabla(html, "Faltante").Select(f => f[0]));
            var texto = TextoHtml.Normalizar(html);
            if (aviso == null) Assert.DoesNotContain("Mostrando", texto);
            else Assert.Contains(aviso, texto);
        }

        [Fact]
        public async Task Index_SinProductosBajoMinimo_LoDiceYNoMuestraLaTabla()
        {
            Producto("Encima", stock: 6, minimo: 5);
            Producto("SinMinimo", stock: 0, minimo: 0);
            Producto("Inactivo", stock: 0, minimo: 5, activo: false);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await cliente.GetStringAsync("/");

            Assert.Contains(Ninguno, TextoHtml.Normalizar(html));
            Assert.Empty(Tabla(html, "Faltante"));
        }

        // ---------- Turnos ----------

        [Fact]
        public async Task Index_TurnosDeLaSemanaOrdenadosPorDiaYHorario()
        {
            // De lunes a domingo de la semana actual
            var lunes = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
            var domingo = lunes.AddDays(6);
            _fabrica.EnBase(c =>
            {
                var servicio = new Servicio { Nombre = "Baño" };
                Turno De(string cliente, DateTime dia, int hora, int minuto = 0) => new()
                {
                    NombreCliente = cliente, Telefono = "123", Dia = dia,
                    Horario = new TimeSpan(hora, minuto, 0), Servicio = servicio
                };
                c.Turnos.AddRange(
                    De("domingo", domingo, 8),
                    De("lunes tarde", lunes, 15, 30),
                    De("semana anterior", lunes.AddDays(-1), 10),
                    De("lunes temprano", lunes, 9),
                    De("semana siguiente", lunes.AddDays(7), 10),
                    De("lunes mediodía", lunes, 12, 45));
                c.SaveChanges();
            });
            using var clienteHttp = await _fabrica.IniciarSesion(Roles.Empleado);

            var turnos = Tabla(await clienteHttp.GetStringAsync("/"), "Fecha y hora");

            Assert.Equal(
                new[] { "lunes temprano", "lunes mediodía", "lunes tarde", "domingo" },
                turnos.Select(f => f[1]));
            Assert.Equal(lunes.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) + " 09:00",
                turnos[0][0]);
            Assert.Equal("Baño", turnos[0][3]);
        }

        // ---------- Preparación y lectura ----------

        private void Producto(string nombre, int stock, int minimo, bool activo = true) =>
            _fabrica.Guardar(new Producto
            {
                Nombre = nombre, Categoria = "General", Stock = stock, StockMinimo = minimo,
                Precio = 100m, Activo = activo
            });

        // Celdas de las filas de la tabla que tiene ese encabezado; vacío si la tabla no está
        private static List<string[]> Tabla(string html, string encabezado)
        {
            var tabla = Regex.Matches(html, "<table\\b.*?</table>", RegexOptions.Singleline)
                .Select(m => m.Value)
                .SingleOrDefault(t => Regex.IsMatch(t, $"<th[^>]*>{encabezado}</th>"));
            if (tabla == null) return new();

            return Regex.Matches(tabla, "<tr\\b[^>]*>(.*?)</tr>", RegexOptions.Singleline)
                .Select(fila => Regex.Matches(fila.Groups[1].Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
                    .Select(celda => TextoHtml.Normalizar(celda.Groups[1].Value).Trim())
                    .ToArray())
                .Where(celdas => celdas.Length > 0)
                .ToList();
        }
    }
}
