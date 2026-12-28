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
    }
}
