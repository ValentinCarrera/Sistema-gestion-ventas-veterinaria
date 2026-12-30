using System.Globalization;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ProductoFormTests
    {
        [Theory]
        [InlineData("21.00", "21")]
        [InlineData("10.50", "10.5")]
        [InlineData("0.00", "0")]
        public async Task Desplegable_MarcaSoloLaOpcionDeLaAlicuota(string alicuota, string opcion)
        {
            var formulario = new ProductoViewModel
            {
                AlicuotaIVA = decimal.Parse(alicuota, CultureInfo.InvariantCulture)
            };

            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Productos/ProductoForm.cshtml", formulario);

            Assert.Equal(opcion, Assert.Single(RenderizadorDeVistas.OpcionesSeleccionadas(html)));
        }

        [Fact]
        public async Task Importes_ElValorDeLosInputsSaleConPuntoYSinMiles()
        {
            var formulario = new ProductoViewModel { CostoNeto = 1500.25m, Precio = 1234567.89m };

            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Productos/ProductoForm.cshtml", formulario);

            Assert.Equal("1500.25", TextoHtml.Input(html, "CostoNeto")["value"]);
            Assert.Equal("1234567.89", TextoHtml.Input(html, "Precio")["value"]);
        }

        [Theory]
        [InlineData("CostoNeto")]
        [InlineData("Precio")]
        public async Task ValidacionDelNavegador_LimitesDeImportesSinSeparadorDeMiles(string campo)
        {
            var html = await RenderizadorDeVistas.RenderizarAsync(
                "~/Views/Productos/ProductoForm.cshtml", new ProductoViewModel());

            var input = TextoHtml.Input(html, campo);
            Assert.Equal("0", input["data-val-range-min"]);
            Assert.Equal("9999999999", input["data-val-range-max"]);
        }
    }
}
