using System.Globalization;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ServicioFormTests
    {
        [Theory]
        [InlineData("21.00", "21")]
        [InlineData("10.50", "10.5")]
        [InlineData("0.00", "0")]
        public async Task Desplegable_MarcaSoloLaOpcionDeLaAlicuota(string alicuota, string opcion)
        {
            var formulario = new ServicioViewModel
            {
                AlicuotaIVA = decimal.Parse(alicuota, CultureInfo.InvariantCulture)
            };

            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Servicios/ServicioForm.cshtml", formulario);

            Assert.Equal(opcion, Assert.Single(RenderizadorDeVistas.OpcionesSeleccionadas(html)));
        }

        [Fact]
        public async Task PrecioSugerido_ElValorDelInputSaleConPuntoYSinMiles()
        {
            var formulario = new ServicioViewModel { PrecioFinal = 1234567.89m };

            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Servicios/ServicioForm.cshtml", formulario);

            var input = TextoHtml.Input(html, "PrecioFinal");
            Assert.Equal("1234567.89", input["value"]);
            Assert.Equal("0", input["data-val-range-min"]);
            Assert.Equal("9999999999", input["data-val-range-max"]);
        }
    }
}
