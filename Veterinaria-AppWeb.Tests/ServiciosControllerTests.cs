using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Controllers;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ServiciosControllerTests : IDisposable
    {
        private readonly BaseDeDatosDePrueba _base = new();

        public void Dispose() => _base.Dispose();

        // ---------- Crear y editar ----------

        [Theory]
        [InlineData("0", "1500.25")]
        [InlineData("10.5", "299.97")]
        [InlineData("21", null)]
        [InlineData("21", "0")]
        public async Task Crear_GuardaAlicuotaYPrecioSugeridoComoSeIngresaron(string alicuota, string? precio)
        {
            var resultado = await new ServiciosController(_base.CrearContexto())
                .Create(Formulario(Decimal(alicuota), DecimalOpcional(precio)));

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal(Decimal(alicuota), guardado.AlicuotaIVA);
            Assert.Equal(DecimalOpcional(precio), guardado.PrecioFinal);
        }

        [Theory]
        [InlineData("21", null, "10.5", "299.97")]
        [InlineData("21", "100", "0", "1500.25")]
        [InlineData("10.5", "299.97", "21", null)]
        [InlineData("0", "100", "0", "0")]
        public async Task Editar_GuardaAlicuotaYPrecioSugeridoNuevos(
            string alicuotaAnterior, string? precioAnterior, string alicuota, string? precio)
        {
            var id = Sembrar(Decimal(alicuotaAnterior), DecimalOpcional(precioAnterior));
            var formulario = Formulario(Decimal(alicuota), DecimalOpcional(precio));
            formulario.Id_Servicio = id;

            var resultado = await new ServiciosController(_base.CrearContexto()).Edit(id, formulario);

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal(Decimal(alicuota), guardado.AlicuotaIVA);
            Assert.Equal(DecimalOpcional(precio), guardado.PrecioFinal);
        }

        // ---------- Valores por defecto ----------

        [Fact]
        public async Task ServicioNuevoSinAlicuota_TieneAlicuota21YSinPrecioSugerido()
        {
            var entidad = new Servicio();
            var formulario = new ServicioViewModel { Nombre = "Consulta" };
            var vistaCrear = Assert.IsType<ViewResult>(new ServiciosController(_base.CrearContexto()).Create());

            Assert.Equal(21m, entidad.AlicuotaIVA);
            Assert.Null(entidad.PrecioFinal);
            Assert.Equal(21m, formulario.AlicuotaIVA);
            Assert.Null(formulario.PrecioFinal);
            Assert.Equal(21m, Assert.IsType<ServicioViewModel>(vistaCrear.Model).AlicuotaIVA);

            await new ServiciosController(_base.CrearContexto()).Create(formulario);
            Assert.Equal(21m, Assert.Single(Guardados()).AlicuotaIVA);
        }

        // ---------- Listado, Edit GET y Details ----------

        [Theory]
        [InlineData("10.5", "299.97")]
        [InlineData("0", null)]
        public async Task Index_DevuelveAlicuotaYPrecioSugerido(string alicuota, string? precio)
        {
            Sembrar(Decimal(alicuota), DecimalOpcional(precio));

            var resultado = await new ServiciosController(_base.CrearContexto()).Index(null, null);

            var vista = Assert.IsType<ViewResult>(resultado);
            var servicio = Assert.Single(Assert.IsType<List<ServicioViewModel>>(vista.Model));
            Assert.Equal(Decimal(alicuota), servicio.AlicuotaIVA);
            Assert.Equal(DecimalOpcional(precio), servicio.PrecioFinal);
        }

        [Theory]
        [InlineData("10.5", "299.97")]
        [InlineData("0", null)]
        public async Task EditarGet_DevuelveAlicuotaYPrecioSugerido(string alicuota, string? precio)
        {
            var id = Sembrar(Decimal(alicuota), DecimalOpcional(precio));

            var servicio = Modelo(await new ServiciosController(_base.CrearContexto()).Edit(id));

            Assert.Equal(Decimal(alicuota), servicio.AlicuotaIVA);
            Assert.Equal(DecimalOpcional(precio), servicio.PrecioFinal);
        }

        [Theory]
        [InlineData("10.5", "299.97")]
        [InlineData("0", null)]
        public async Task Details_DevuelveAlicuotaYPrecioSugerido(string alicuota, string? precio)
        {
            var id = Sembrar(Decimal(alicuota), DecimalOpcional(precio));

            var servicio = Modelo(await new ServiciosController(_base.CrearContexto()).Details(id));

            Assert.Equal(Decimal(alicuota), servicio.AlicuotaIVA);
            Assert.Equal(DecimalOpcional(precio), servicio.PrecioFinal);
        }

        [Theory]
        [InlineData("21.00", "21")]
        [InlineData("10.50", "10.5")]
        [InlineData("0.00", "0")]
        public async Task EditarGet_AlicuotaLeidaConEscala_QuedaIgualALaOpcionDelDesplegable(
            string enLaBase, string opcion)
        {
            var id = Sembrar(21m, null);
            using (var contexto = _base.CrearContexto())
            {
                // SQL Server devuelve un decimal(5,2) con dos decimales. SQLite los recorta en una
                // columna numérica, salvo que el texto se guarde como BLOB.
                contexto.Database.ExecuteSqlInterpolated(
                    $"UPDATE Servicio SET AlicuotaIVA = CAST({enLaBase} AS BLOB) WHERE Id_Servicio = {id}");
            }
            Assert.Equal(enLaBase, Assert.Single(Guardados()).AlicuotaIVA.ToString(CultureInfo.InvariantCulture));

            var servicio = Modelo(await new ServiciosController(_base.CrearContexto()).Edit(id));

            Assert.Equal(opcion, servicio.AlicuotaIVA.ToString(CultureInfo.InvariantCulture));
        }

        // ---------- Preparación y verificación ----------

        private static decimal Decimal(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

        private static decimal? DecimalOpcional(string? texto) => texto == null ? null : Decimal(texto);

        private static ServicioViewModel Formulario(decimal alicuota, decimal? precio) =>
            new() { Nombre = "Consulta", Descripcion = "De prueba", AlicuotaIVA = alicuota, PrecioFinal = precio };

        private int Sembrar(decimal alicuota, decimal? precio)
        {
            using var contexto = _base.CrearContexto();
            var servicio = new Servicio { Nombre = "Consulta", AlicuotaIVA = alicuota, PrecioFinal = precio };
            contexto.Servicio.Add(servicio);
            contexto.SaveChanges();
            return servicio.Id_Servicio;
        }

        private List<Servicio> Guardados()
        {
            using var contexto = _base.CrearContexto();
            return contexto.Servicio.ToList();
        }

        private static ServicioViewModel Modelo(IActionResult resultado)
        {
            var vista = Assert.IsType<ViewResult>(resultado);
            return Assert.IsType<ServicioViewModel>(vista.Model);
        }

        private static void AssertRedirigeAIndex(IActionResult resultado)
        {
            var redireccion = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal("Index", redireccion.ActionName);
        }
    }
}
