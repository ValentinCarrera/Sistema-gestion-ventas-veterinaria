using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ProductoViewModelTests
    {
        [Theory]
        [InlineData(nameof(ProductoViewModel.CostoNeto), "-0.01")]
        [InlineData(nameof(ProductoViewModel.Precio), "-0.01")]
        [InlineData(nameof(ProductoViewModel.StockMinimo), "-1")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "27")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "-1")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "10.4")]
        public void Validacion_ValorNoPermitido_EsInvalidoSoloEseCampo(string campo, string valor)
        {
            var formulario = FormularioCon(campo, valor);

            var error = Assert.Single(Validar(formulario));

            Assert.Equal(campo, Assert.Single(error.MemberNames));
        }

        [Theory]
        [InlineData(nameof(ProductoViewModel.CostoNeto), "0")]
        [InlineData(nameof(ProductoViewModel.Precio), "0")]
        [InlineData(nameof(ProductoViewModel.StockMinimo), "0")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "21")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "10.5")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "0")]
        [InlineData(nameof(ProductoViewModel.AlicuotaIVA), "10.50")]
        public void Validacion_ValorPermitido_EsValido(string campo, string valor)
        {
            Assert.Empty(Validar(FormularioCon(campo, valor)));
        }

        [Fact]
        public void Validacion_CodigoDe50Caracteres_EsValido()
        {
            var formulario = Formulario();
            formulario.Codigo = new string('A', 50);

            Assert.Empty(Validar(formulario));
        }

        [Fact]
        public void Validacion_CodigoDe51Caracteres_EsInvalido()
        {
            var formulario = Formulario();
            formulario.Codigo = new string('A', 51);

            var error = Assert.Single(Validar(formulario));

            Assert.Equal(nameof(ProductoViewModel.Codigo), Assert.Single(error.MemberNames));
        }

        [Fact]
        public void Validacion_SinCodigo_EsValido()
        {
            Assert.Empty(Validar(Formulario()));
        }

        private static ProductoViewModel Formulario() =>
            new() { Nombre = "Alimento", Categoria = "General", Stock = 1, Precio = 100m };

        private static ProductoViewModel FormularioCon(string campo, string valor)
        {
            var formulario = Formulario();
            var propiedad = typeof(ProductoViewModel).GetProperty(campo)!;
            propiedad.SetValue(formulario,
                Convert.ChangeType(valor, propiedad.PropertyType, CultureInfo.InvariantCulture));
            return formulario;
        }

        private static List<ValidationResult> Validar(ProductoViewModel formulario)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(formulario, new ValidationContext(formulario), errores,
                validateAllProperties: true);
            return errores;
        }
    }
}
