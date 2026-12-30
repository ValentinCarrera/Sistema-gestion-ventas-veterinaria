using System.Globalization;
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

        // La semana sembrada va del lunes 09/03/2026 al domingo 15/03/2026
        [Theory]
        [InlineData("2026-03-09T00:00:00")] // lunes, apenas empezado
        [InlineData("2026-03-09T12:00:00")] // lunes
        [InlineData("2026-03-11T12:00:00")] // miércoles
        [InlineData("2026-03-15T00:00:00")] // domingo
        [InlineData("2026-03-15T23:59:00")] // domingo, último minuto (en UTC ya es lunes)
        public async Task Index_TurnosDeLaSemanaOrdenadosPorDiaYHorario(string ahora)
        {
            FijarReloj(ahora);
            SembrarTurnos();

            var turnos = await TurnosDeLaSemana();

            Assert.Equal(
                new[]
                {
                    "09/03/2026 09:00|lunes temprano|123|Baño",
                    "09/03/2026 12:45|lunes mediodía|123|Baño",
                    "09/03/2026 15:30|lunes tarde|123|Baño",
                    "15/03/2026 08:00|domingo|123|Baño"
                },
                turnos);
        }

        [Theory]
        [InlineData("2026-03-16T00:00:00", "16/03/2026 10:00|semana siguiente|123|Baño")]
        [InlineData("2026-03-08T23:59:00", "08/03/2026 10:00|semana anterior|123|Baño")]
        public async Task Index_AlCambiarDeSemana_MuestraLosTurnosDeLaNueva(string ahora, string esperado)
        {
            FijarReloj(ahora);
            SembrarTurnos();

            var turnos = await TurnosDeLaSemana();

            Assert.Equal(new[] { esperado }, turnos);
        }

        private void SembrarTurnos() =>
            _fabrica.EnBase(c =>
            {
                var servicio = new Servicio { Nombre = "Baño" };
                Turno De(string cliente, int dia, int hora, int minuto = 0) => new()
                {
                    NombreCliente = cliente, Telefono = "123", Dia = new DateTime(2026, 3, dia),
                    Horario = new TimeSpan(hora, minuto, 0), Servicio = servicio
                };
                c.Turnos.AddRange(
                    De("domingo", 15, 8),
                    De("lunes tarde", 9, 15, 30),
                    De("semana anterior", 8, 10),
                    De("lunes temprano", 9, 9),
                    De("semana siguiente", 16, 10),
                    De("lunes mediodía", 9, 12, 45));
                c.SaveChanges();
            });

        // La app cree que es esa fecha y hora local. Va antes de sembrar, que ya arranca la app.
        private void FijarReloj(string ahora) =>
            _fabrica.Reloj = new RelojFijo(DateTime.Parse(ahora, CultureInfo.InvariantCulture));

        // Filas de la tabla de turnos.
        // El login se hace con el mismo reloj fijo.
        private async Task<List<string>> TurnosDeLaSemana()
        {
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await cliente.GetStringAsync("/");

            return Tabla(html, "Fecha y hora").Select(f => string.Join('|', f)).ToList();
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
