using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ServiciosVistasTests
    {
        [Fact]
        public async Task Index_MuestraElPrecioSugeridoConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync<IEnumerable<ServicioViewModel>>(
                "~/Views/Servicios/Index.cshtml",
                new[] { Servicio(1500.25m), Servicio(1234567.89m) },
                datos => datos["Estado"] = "activos");

            Assert.Equal(new[] { "$ 1.500,25", "$ 1.234.567,89" }, TextoHtml.Importes(html));
        }

        [Theory]
        [InlineData(1500.25, "$ 1.500,25")]
        [InlineData(1234567.89, "$ 1.234.567,89")]
        public async Task Details_MuestraElPrecioSugeridoConComaDecimalYPuntoDeMiles(double precio, string esperado)
        {
            var html = await RenderizadorDeVistas.RenderizarAsync(
                "~/Views/Servicios/Details.cshtml", Servicio((decimal)precio));

            Assert.Equal(new[] { esperado }, TextoHtml.Importes(html));
        }

        private static ServicioViewModel Servicio(decimal precio) =>
            new() { Id_Servicio = 1, Nombre = "Cirugía", PrecioFinal = precio };
    }
}
