using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ReglaBajoMinimoTests : IDisposable
    {
        private readonly BaseDeDatosDePrueba _base = new();

        public void Dispose() => _base.Dispose();

        [Theory]
        [InlineData(true, 5, 5, true)]
        [InlineData(true, 4, 5, true)]
        [InlineData(true, 0, 1, true)]
        [InlineData(true, 6, 5, false)]
        [InlineData(true, 0, 0, false)]
        [InlineData(true, 1, 0, false)]
        [InlineData(false, 0, 5, false)]
        [InlineData(false, 5, 5, false)]
        public void Cumple_SoloActivoConMinimoYStockQueNoLoSupera(
            bool activo, int stock, int minimo, bool esperado)
        {
            Assert.Equal(esperado, ReglaBajoMinimo.Cumple(activo, stock, minimo));
        }

        [Fact]
        public void Filtro_EnLaBaseCoincideConCumpleEnTodasLasCombinaciones()
        {
            int[] valores = { int.MinValue, -1, 0, 1, 2, 3, int.MaxValue };
            var productos = (
                from activo in new[] { true, false }
                from stock in valores
                from minimo in valores
                select new Producto
                {
                    Nombre = $"{activo} {stock} {minimo}", Categoria = "General",
                    Activo = activo, Stock = stock, StockMinimo = minimo
                }).ToList();
            var preparacion = _base.CrearContexto();
            preparacion.Productos.AddRange(productos);
            preparacion.SaveChanges();

            var porFiltro = _base.CrearContexto().Productos
                .Where(ReglaBajoMinimo.Filtro)
                .Select(p => p.Nombre)
                .ToList();

            var porCumple = productos
                .Where(p => ReglaBajoMinimo.Cumple(p.Activo, p.Stock, p.StockMinimo))
                .Select(p => p.Nombre);
            Assert.Equal(porCumple.Order(), porFiltro.Order());
            Assert.NotEmpty(porFiltro);
        }
    }
}
