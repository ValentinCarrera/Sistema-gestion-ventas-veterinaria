using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ProductosVistasTests
    {
        [Fact]
        public async Task Index_MuestraCostoYPrecioConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync<IEnumerable<ProductoViewModel>>(
                "~/Views/Productos/Index.cshtml", new[] { Producto() },
                datos => datos["Estado"] = "activos");

            Assert.Equal(new[] { "$ 1.500,25", "$ 1.234.567,89" }, TextoHtml.Importes(html));
        }

        [Fact]
        public async Task Details_MuestraCostoYPrecioConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Productos/Details.cshtml", Producto());

            Assert.Equal(new[] { "$ 1.500,25", "$ 1.234.567,89" }, TextoHtml.Importes(html));
        }

        [Fact]
        public async Task Delete_MuestraElPrecioConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Productos/Delete.cshtml", Producto());

            Assert.Equal(new[] { "$ 1.234.567,89" }, TextoHtml.Importes(html));
        }

        private static ProductoViewModel Producto() => new()
        {
            Id_Producto = 1, Nombre = "Equipo", Categoria = "General", Stock = 1,
            CostoNeto = 1500.25m, Precio = 1234567.89m
        };
    }
}
