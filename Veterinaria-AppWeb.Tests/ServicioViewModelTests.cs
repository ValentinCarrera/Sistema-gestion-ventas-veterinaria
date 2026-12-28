using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ServicioViewModelTests
    {
        [Theory]
        [InlineData("-0.01")]
        [InlineData("-100")]
        public void Validacion_PrecioSugeridoNegativo_EsInvalido(string precio)
        {
            var formulario = Formulario();
            formulario.PrecioFinal = Decimal(precio);

            AssertSoloError(formulario, nameof(ServicioViewModel.PrecioFinal));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("0")]
        [InlineData("299.97")]
        public void Validacion_PrecioSugeridoVacioCeroOPositivo_EsValido(string? precio)
        {
            var formulario = Formulario();
            formulario.PrecioFinal = precio == null ? null : Decimal(precio);

            Assert.Empty(Validar(formulario));
        }

        [Theory]
        [InlineData("21")]
        [InlineData("10.5")]
        [InlineData("0")]
        public void Validacion_AlicuotaPermitida_EsValida(string alicuota)
        {
            var formulario = Formulario();
            formulario.AlicuotaIVA = Decimal(alicuota);

            Assert.Empty(Validar(formulario));
        }

        [Theory]
        [InlineData("27")]
        [InlineData("-1")]
        [InlineData("10.4")]
        public void Validacion_AlicuotaNoPermitida_EsInvalida(string alicuota)
        {
            var formulario = Formulario();
            formulario.AlicuotaIVA = Decimal(alicuota);

            AssertSoloError(formulario, nameof(ServicioViewModel.AlicuotaIVA));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)] // como lo manda el navegador, con el campo __Invariant
        public async Task Formulario_PrecioSugeridoYAlicuotaConPunto_SeLeenSinPerderLosDecimales(bool conInvariant)
        {
            var campos = new List<(string, string)>
            {
                ("Nombre", "Consulta"), ("PrecioFinal", "1500.25"), ("AlicuotaIVA", "10.5")
            };
            if (conInvariant)
            {
                campos.Add(("__Invariant", "PrecioFinal"));
            }

            var lectura = await LectorDeFormularios.LeerAsync<ServicioViewModel>(campos.ToArray());

            Assert.True(lectura.Estado.IsValid, string.Join(", ", lectura.CamposConError()));
            Assert.Equal(1500.25m, lectura.Modelo.PrecioFinal);
            Assert.Equal(10.5m, lectura.Modelo.AlicuotaIVA);
        }

        private static decimal Decimal(string texto) =>decimal.Parse(texto, CultureInfo.InvariantCulture);

        private static ServicioViewModel Formulario() => new() { Nombre = "Consulta" };

        private static void AssertSoloError(ServicioViewModel formulario, string campo)
        {
            var error = Assert.Single(Validar(formulario));
            Assert.Equal(campo, Assert.Single(error.MemberNames));
        }

        private static List<ValidationResult> Validar(ServicioViewModel formulario)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(formulario, new ValidationContext(formulario), errores,
                validateAllProperties: true);
            return errores;
        }
    }
}
