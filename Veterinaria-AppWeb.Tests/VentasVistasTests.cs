using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class VentasVistasTests
    {
        [Fact]
        public async Task Index_MuestraTotalesVentasYPreciosConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync<IEnumerable<Venta>>(
                "~/Views/Ventas/Index.cshtml", new[] { Venta() },
                datos =>
                {
                    datos["FechaFiltro"] = "2026-03-15";
                    datos["TotalDia"] = 1236068.14m;
                    datos["TotalEfectivo"] = 1500.25m;
                    datos["TotalDebito"] = 2000m;
                    datos["TotalCredito"] = 1234567.89m;
                    datos["TotalTransferencia"] = 0m;
                });

            Assert.Equal(new[]
            {
                // Totales del día
                "$ 1.236.068,14", "$ 1.500,25", "$ 2.000,00", "$ 1.234.567,89", "$ 0,00",
                // Fila de la venta y sus renglones
                "$ 1.236.068,14", "$ 1.500,25", "$ 1.233.067,39"
            }, TextoHtml.Importes(html));
        }

        [Fact]
        public async Task Details_MuestraTotalPreciosYSubtotalesConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Ventas/Details.cshtml", Venta());

            Assert.Equal(new[]
            {
                "$ 1.236.068,14",
                "$ 1.500,25", "$ 3.000,50",
                "$ 1.233.067,39", "$ 1.233.067,39"
            }, TextoHtml.Importes(html));
        }

        [Fact]
        public async Task Delete_MuestraElTotalConComaDecimalYPuntoDeMiles()
        {
            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Ventas/Delete.cshtml", Venta());

            Assert.Equal(new[] { "$ 1.236.068,14" }, TextoHtml.Importes(html));
        }

        // Total que arma el servidor; en el navegador lo vuelve a escribir el script de la vista
        [Fact]
        public async Task Create_TotalInicialConComaDecimalYPuntoDeMilesEInputsConPunto()
        {
            var formulario = new VentaViewModel
            {
                Detalles = new()
                {
                    new DetalleVentaViewModel { Cantidad = 2, PrecioUnitario = 1500.25m },
                    new DetalleVentaViewModel { Cantidad = 1, PrecioUnitario = 1233067.39m }
                }
            };

            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Ventas/Create.cshtml", formulario);

            Assert.Equal(new[] { "$ 1.236.067,89" }, TextoHtml.Importes(html));
            Assert.Equal("1500.25", TextoHtml.Input(html, "Detalles[0].PrecioUnitario")["value"]);
            Assert.Equal("1233067.39", TextoHtml.Input(html, "Detalles[1].PrecioUnitario")["value"]);
            Assert.Equal("0.01",
                TextoHtml.Input(html, "Detalles[__index__].PrecioUnitario")["data-val-range-min"]);
        }

        // 2 x 1500,25 = 3000,50; más 1233067,39 = 1236067,89 en renglones.
        // El total guardado es un dato aparte: 1236068,14.
        private static Venta Venta() => new()
        {
            Id_venta = 7,
            Fecha = new DateTime(2026, 3, 15, 10, 30, 0),
            FormaDePago = "Efectivo",
            MontoTotal = 1236068.14m,
            Detalles = new List<DetalleVenta>
            {
                new()
                {
                    Id_producto = 1, Producto = new Producto { Nombre = "Alimento" },
                    Cantidad = 2, PrecioUnitario = 1500.25m
                },
                new()
                {
                    Id_servicio = 2, Servicio = new Servicio { Nombre = "Cirugía" },
                    Cantidad = 1, PrecioUnitario = 1233067.39m
                }
            }
        };
    }
}
