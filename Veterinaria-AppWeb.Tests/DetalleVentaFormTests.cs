using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class DetalleVentaFormTests
    {
        private const string Vista = "~/Views/Ventas/DetalleVentaForm.cshtml";

        [Theory]
        [InlineData("Detalles[0]")]
        [InlineData("Detalles[__index__]")] // plantilla que clona el script de Ventas/Create
        public async Task Renglon_PrecioConPuntoYSinMilesYLimitesConPunto(string prefijo)
        {
            var renglon = new DetalleVentaViewModel { Cantidad = 2, PrecioUnitario = 1234567.89m };

            var html = await RenderizadorDeVistas.RenderizarAsync(Vista, renglon, prefijo: prefijo);

            var precio = TextoHtml.Input(html, $"{prefijo}.PrecioUnitario");
            Assert.Equal("number", precio["type"]);
            Assert.Equal("1234567.89", precio["value"]);
            Assert.Equal("0.01", precio["data-val-range-min"]);
            Assert.Equal("9999999999", precio["data-val-range-max"]);
            Assert.Equal("2", TextoHtml.Input(html, $"{prefijo}.Cantidad")["value"]);
        }
    }
}
