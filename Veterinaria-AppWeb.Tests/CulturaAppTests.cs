using System.Globalization;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class CulturaAppTests
    {
        [Theory]
        [InlineData("0", "$ 0,00")]
        [InlineData("999.99", "$ 999,99")]
        [InlineData("1000", "$ 1.000,00")]
        [InlineData("1500.25", "$ 1.500,25")]
        [InlineData("1234567.89", "$ 1.234.567,89")]
        public void Moneda_UsaComaDecimalYPuntoDeMiles(string importe, string esperado)
        {
            var valor = decimal.Parse(importe, CultureInfo.InvariantCulture);

            var texto = valor.ToString("C", CulturaApp.Crear());

            Assert.Equal(esperado, TextoHtml.Normalizar(texto));
        }

        [Fact]
        public void Numeros_UsanPuntoDecimal()
        {
            using var cultura = new CulturaDePrueba();

            Assert.Equal("10.5", 10.5m.ToString());
            Assert.Equal("1500.25", 1500.25m.ToString());
            Assert.Equal(1500.25m, decimal.Parse("1500.25"));
        }
    }
}
