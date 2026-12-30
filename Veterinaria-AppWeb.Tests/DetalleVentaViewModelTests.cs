using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class DetalleVentaViewModelTests
    {
        [Theory]
        [InlineData("0.01", "0.01")]
        [InlineData("0.50", "0.50")]
        [InlineData("1500.25", "1500.25")]
        public async Task PrecioUnitario_DesdeUnCentavo_EsValido(string enviado, string esperado)
        {
            var lectura = await Leer(enviado);

            Assert.True(lectura.Estado.IsValid, string.Join(", ", lectura.CamposConError()));
            Assert.Equal(decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture),
                lectura.Modelo.PrecioUnitario);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("0.00")]
        [InlineData("-1500.25")]
        public async Task PrecioUnitario_CeroONegativo_EsInvalido(string enviado)
        {
            var lectura = await Leer(enviado);

            Assert.Equal("PrecioUnitario", Assert.Single(lectura.CamposConError()));
        }

        private static Task<Lectura<DetalleVentaViewModel>> Leer(string precio) =>
            LectorDeFormularios.LeerAsync<DetalleVentaViewModel>(
                ("Id_producto", "1"), ("Cantidad", "1"), ("PrecioUnitario", precio));
    }
}
