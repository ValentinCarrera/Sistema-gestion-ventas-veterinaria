using Microsoft.AspNetCore.Mvc.Rendering;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ReportesVistasTests
    {
        [Fact]
        public async Task Index_MuestraImportesDelDiaYDelMesConComaDecimalYPuntoDeMiles()
        {
            var reporte = new ReporteMensualViewModel
            {
                Año = 2026,
                Mes = 3,
                DetallePorDia = new()
                {
                    new ReporteDia
                    {
                        Dia = new DateTime(2026, 3, 15),
                        Total = 1236067.89m, Efectivo = 1500.25m, Debito = 1000m,
                        Credito = 1233067.39m, Transferencia = 500.25m
                    }
                },
                TotalMes = 2000000.50m,
                TotalEfectivo = 2500.25m,
                TotalDebito = 3000m,
                TotalCredito = 1994000m,
                TotalTransferencia = 500.25m
            };

            var html = await RenderizadorDeVistas.RenderizarAsync("~/Views/Reportes/Index.cshtml", reporte,
                datos =>
                {
                    datos["Meses"] = new List<SelectListItem> { new("marzo", "3", true) };
                    datos["Años"] = new List<SelectListItem> { new("2026", "2026", true) };
                });

            Assert.Equal(new[]
            {
                "$ 1.236.067,89", "$ 1.500,25", "$ 1.000,00", "$ 1.233.067,39", "$ 500,25",
                "$ 2.000.000,50", "$ 2.500,25", "$ 3.000,00", "$ 1.994.000,00", "$ 500,25"
            }, TextoHtml.Importes(html));
        }
    }
}
