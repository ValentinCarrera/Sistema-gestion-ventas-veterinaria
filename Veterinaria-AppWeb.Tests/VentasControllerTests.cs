using System.Data.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Veterinaria_AppWeb.Controllers;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class VentasControllerTests : IDisposable
    {
        private readonly BaseDeDatosDePrueba _base = new();

        public void Dispose() => _base.Dispose();

        // ---------- Crear venta ----------

        [Fact]
        public async Task Venta_ConStockSuficiente_DescuentaStockYGuardaVentaConDetalleYTotal()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var antes = DateTime.Now;

            var (_, resultado) = await Vender("Débito",
                RenglonProducto(alimento, 3, 99.99m),
                RenglonProducto(collar, 2, 1250.50m));

            AssertRedirigeAIndex(resultado);
            Assert.Equal(7, StockDe(alimento));
            Assert.Equal(3, StockDe(collar));

            var venta = Assert.Single(VentasGuardadas());
            Assert.Equal("Débito", venta.FormaDePago);
            Assert.Equal(2800.97m, venta.MontoTotal);
            Assert.InRange(venta.Fecha, antes, DateTime.Now);

            Assert.Collection(venta.Detalles.OrderBy(d => d.Id_producto),
                d =>
                {
                    Assert.Equal(alimento, d.Id_producto);
                    Assert.Null(d.Id_servicio);
                    Assert.Equal(3, d.Cantidad);
                    Assert.Equal(99.99m, d.PrecioUnitario);
                    Assert.Equal(299.97m, d.Subtotal);
                },
                d =>
                {
                    Assert.Equal(collar, d.Id_producto);
                    Assert.Null(d.Id_servicio);
                    Assert.Equal(2, d.Cantidad);
                    Assert.Equal(1250.50m, d.PrecioUnitario);
                    Assert.Equal(2501.00m, d.Subtotal);
                });
        }

        [Fact]
        public async Task Venta_CantidadIgualAlStock_SeGuardaYElStockQuedaEnCero()
        {
            var alimento = CrearProducto("Alimento", stock: 4);

            var (_, resultado) = await Vender("Efectivo", RenglonProducto(alimento, 4, 100m));

            AssertRedirigeAIndex(resultado);
            Assert.Equal(0, StockDe(alimento));
            var venta = Assert.Single(VentasGuardadas());
            Assert.Equal(400m, venta.MontoTotal);
        }

        [Fact]
        public async Task Venta_CantidadMayorAlStock_FallaYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 4);

            var (controlador, resultado) = await Vender("Efectivo", RenglonProducto(alimento, 5, 100m));

            AssertVuelveAlFormularioConError(controlador, resultado, "Stock insuficiente para Alimento");
            AssertNoSeGuardoNada();
            Assert.Equal(4, StockDe(alimento));
        }

        [Fact]
        public async Task Venta_DosProductosYSoloUnoNoAlcanza_NoGuardaNadaNiDescuentaNinguno()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 1);

            var (controlador, resultado) = await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 2, 50m));

            AssertVuelveAlFormularioConError(controlador, resultado, "Stock insuficiente para Collar");
            AssertNoSeGuardoNada();
            Assert.Equal(10, StockDe(alimento));
            Assert.Equal(1, StockDe(collar));
        }

        [Fact]
        public async Task Venta_StockCambiaDespuesDeValidar_RevierteLoYaDescontadoYNoGuardaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            // Simula otra venta que se lleva el stock del segundo producto entre la validación y el descuento
            var otraVenta = new CambioDeStockAntesDeLaTransaccion(collar, stockNuevo: 1);

            var (controlador, resultado) = await Vender("Efectivo", new IInterceptor[] { otraVenta },
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 2, 50m));

            Assert.True(otraVenta.SeEjecuto, "No se llegó a simular la venta simultánea.");
            AssertVuelveAlFormularioConError(controlador, resultado, "El stock cambió");
            AssertNoSeGuardoNada();
            Assert.Equal(10, StockDe(alimento));
            Assert.Equal(1, StockDe(collar));
        }

        [Fact]
        public async Task Venta_MismoProductoEnDosRenglonesYLaSumaAlcanza_DescuentaLaSumaYConservaLosRenglones()
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            var (_, resultado) = await Vender("Crédito",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(alimento, 4, 90m));

            AssertRedirigeAIndex(resultado);
            Assert.Equal(3, StockDe(alimento));

            var venta = Assert.Single(VentasGuardadas());
            Assert.Equal(660m, venta.MontoTotal);
            Assert.Collection(venta.Detalles.OrderBy(d => d.Cantidad),
                d =>
                {
                    Assert.Equal(alimento, d.Id_producto);
                    Assert.Equal(3, d.Cantidad);
                    Assert.Equal(300m, d.Subtotal);
                },
                d =>
                {
                    Assert.Equal(alimento, d.Id_producto);
                    Assert.Equal(4, d.Cantidad);
                    Assert.Equal(360m, d.Subtotal);
                });
        }

        [Fact]
        public async Task Venta_MismoProductoEnDosRenglonesYLaSumaNoAlcanza_FallaYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 5);

            var (controlador, resultado) = await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(alimento, 3, 100m));

            AssertVuelveAlFormularioConError(controlador, resultado, "Stock insuficiente para Alimento");
            AssertNoSeGuardoNada();
            Assert.Equal(5, StockDe(alimento));
        }

        [Fact]
        public async Task Venta_ProductoInactivoConStock_NoSeVendeYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10, activo: false);

            var (controlador, resultado) = await Vender("Efectivo", RenglonProducto(alimento, 1, 100m));

            AssertVuelveAlFormularioConError(controlador, resultado, "está inactivo");
            AssertNoSeGuardoNada();
            Assert.Equal(10, StockDe(alimento));
        }

        [Fact]
        public async Task Venta_SoloDeServicios_SeGuardaYNoCambiaElStock()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var consulta = CrearServicio("Consulta");

            var (_, resultado) = await Vender("Transferencia", RenglonServicio(consulta, 2, 1500.25m));

            AssertRedirigeAIndex(resultado);
            Assert.Equal(10, StockDe(alimento));

            var venta = Assert.Single(VentasGuardadas());
            Assert.Equal("Transferencia", venta.FormaDePago);
            Assert.Equal(3000.50m, venta.MontoTotal);
            var detalle = Assert.Single(venta.Detalles);
            Assert.Equal(consulta, detalle.Id_servicio);
            Assert.Null(detalle.Id_producto);
            Assert.Equal(2, detalle.Cantidad);
            Assert.Equal(3000.50m, detalle.Subtotal);
        }

        [Fact]
        public async Task Venta_FallaElGuardadoDeLaVenta_NoCambiaElStockYNoGuardaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var falla = new FallaAlGuardar();
            var contexto = _base.CrearContexto(falla);
            var controlador = Controladores.Ventas(contexto);

            await Assert.ThrowsAsync<FalloDeGuardadoSimuladoException>(() => controlador.Create(new VentaViewModel
            {
                FormaDePago = "Efectivo",
                Detalles = new List<DetalleVentaViewModel> { RenglonProducto(alimento, 3, 100m) }
            }));
            // Como al terminar la petición: se cierra cualquier transacción que haya quedado pendiente
            await contexto.DisposeAsync();

            Assert.True(falla.SeEjecuto, "No se llegó a simular la falla al guardar.");
            Assert.Equal(10, StockDe(alimento));
            AssertNoSeGuardoNada();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task Venta_CantidadCeroONegativa_NoSeVendeYNoModificaNada(int cantidad)
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            var (controlador, resultado) = await Vender("Efectivo", RenglonProducto(alimento, cantidad, 100m));

            AssertVuelveAlFormularioConError(controlador, resultado, "Debe agregar al menos un ítem válido");
            AssertNoSeGuardoNada();
            Assert.Equal(10, StockDe(alimento));
        }

        // ---------- Formulario de venta ----------

        [Fact]
        public void NuevaVenta_ElComboMuestraElPrecioConComaDecimalYPuntoDeMiles()
        {
            using (var contexto = _base.CrearContexto())
            {
                contexto.Productos.Add(new Producto
                {
                    Nombre = "Alimento", Categoria = "General", Stock = 3, Precio = 1500.25m
                });
                contexto.Productos.Add(new Producto
                {
                    Nombre = "Equipo", Categoria = "General", Stock = 1, Precio = 1234567.89m
                });
                contexto.SaveChanges();
            }
            using var cultura = new CulturaDePrueba();

            var vista = Assert.IsType<ViewResult>(Controladores.Ventas(_base.CrearContexto()).Create());

            var formulario = Assert.IsType<VentaViewModel>(vista.Model);
            var esperados = new[]
            {
                "Alimento (Stock: 3 - $ 1.500,25)",
                "Equipo (Stock: 1 - $ 1.234.567,89)"
            };
            Assert.Equal(esperados, formulario.Productos.Select(o => TextoHtml.Normalizar(o.Text)));
            Assert.Equal(esperados,
                Assert.Single(formulario.Detalles).ProductosDisponibles.Select(o => TextoHtml.Normalizar(o.Text)));
        }

        // ---------- Eliminar venta ----------

        [Fact]
        public async Task EliminarVenta_ProductoDesactivadoDespuesDeVenderlo_ReponeElStockYSigueInactivo()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            await Vender("Efectivo", RenglonProducto(alimento, 3, 100m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            Assert.Equal(7, StockDe(alimento));
            Desactivar(alimento);

            var resultado = await Eliminar(idVenta);

            AssertRedirigeAIndex(resultado);
            Assert.Equal(10, StockDe(alimento));
            Assert.False(EstaActivo(alimento));
            AssertNoSeGuardoNada();
        }

        [Fact]
        public async Task EliminarVenta_ReponeElStockYBorraLaVentaConSusDetalles()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var consulta = CrearServicio("Consulta");

            // Otra venta que tiene que quedar intacta
            await Vender("Efectivo", RenglonProducto(alimento, 1, 100m));
            var idOtraVenta = Assert.Single(VentasGuardadas()).Id_venta;

            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 2, 50m),
                RenglonServicio(consulta, 1, 500m));
            var idVenta = Assert.Single(VentasGuardadas(), v => v.Id_venta != idOtraVenta).Id_venta;
            Assert.Equal(6, StockDe(alimento));
            Assert.Equal(3, StockDe(collar));

            var resultado = await Eliminar(idVenta);

            AssertRedirigeAIndex(resultado);
            Assert.Equal(9, StockDe(alimento));
            Assert.Equal(5, StockDe(collar));

            var quedo = Assert.Single(VentasGuardadas());
            Assert.Equal(idOtraVenta, quedo.Id_venta);
            var detalle = Assert.Single(DetallesGuardados());
            Assert.Equal(idOtraVenta, detalle.Id_venta);
        }

        [Fact]
        public async Task EliminarVenta_MismoProductoEnDosRenglones_ReponeLaSuma()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(alimento, 4, 90m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            Assert.Equal(3, StockDe(alimento));

            var resultado = await Eliminar(idVenta);

            AssertRedirigeAIndex(resultado);
            Assert.Equal(10, StockDe(alimento));
            AssertNoSeGuardoNada();
        }

        [Fact]
        public async Task EliminarVenta_Inexistente_Devuelve404YNoCambiaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            await Vender("Efectivo", RenglonProducto(alimento, 3, 100m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;

            var resultado = await Eliminar(idVenta + 1);

            Assert.IsType<NotFoundResult>(resultado);
            Assert.Equal(7, StockDe(alimento));
            Assert.Equal(idVenta, Assert.Single(VentasGuardadas()).Id_venta);
            Assert.Single(Movimientos());
        }

        [Fact]
        public async Task EliminarVenta_LaEliminaOtraPeticionDespuesDeLeerla_AvisaYReponeUnaSolaVez()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 2, 50m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            // Antes de la transacción: la otra petición confirma lo suyo y el rollback no lo deshace
            var otraPeticion = new AntesDeLaTransaccion(async () =>
                AssertRedirigeAIndex(await Eliminar(idVenta)));
            var controlador = Controladores.Ventas(_base.CrearContexto(otraPeticion));

            var resultado = await controlador.DeleteConfirmed(idVenta);

            Assert.True(otraPeticion.SeEjecuto, "No se llegó a simular la otra petición.");
            AssertRedirigeAIndex(resultado);
            Assert.Equal("La venta ya había sido eliminada. No se hicieron cambios.",
                controlador.TempData["ErrorMessage"]);
            Assert.Equal(10, StockDe(alimento));
            Assert.Equal(5, StockDe(collar));
            AssertNoSeGuardoNada();
            Assert.Collection(Movimientos(),
                m => AssertMovimiento(m, alimento, TipoMovimientoStock.Venta, -3, 7, idVenta),
                m => AssertMovimiento(m, collar, TipoMovimientoStock.Venta, -2, 3, idVenta),
                m => AssertMovimiento(m, alimento, TipoMovimientoStock.AnulacionVenta, 3, 10, idVenta),
                m => AssertMovimiento(m, collar, TipoMovimientoStock.AnulacionVenta, 2, 5, idVenta));
        }

        [Fact]
        public async Task EliminarVenta_ConflictoDeConcurrenciaConLaVentaTodaviaExistente_RelanzaYNoCambiaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var consulta = CrearServicio("Consulta");
            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonServicio(consulta, 1, 500m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            // Otra operación borra un renglón ya leído, pero la venta sigue
            var otraOperacion = new AntesDeLaTransaccion(async () =>
            {
                using var otro = _base.CrearContexto();
                Assert.Equal(1,
                    await otro.DetallesVenta.Where(d => d.Id_servicio == consulta).ExecuteDeleteAsync());
            });
            var controlador = Controladores.Ventas(_base.CrearContexto(otraOperacion));

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => controlador.DeleteConfirmed(idVenta));

            Assert.True(otraOperacion.SeEjecuto, "No se llegó a simular la otra operación.");
            Assert.False(controlador.TempData.ContainsKey("ErrorMessage"));
            Assert.Equal(7, StockDe(alimento));
            Assert.Equal(idVenta, Assert.Single(VentasGuardadas()).Id_venta);
            Assert.Equal(alimento, Assert.Single(DetallesGuardados()).Id_producto);
            AssertMovimiento(Assert.Single(Movimientos()), alimento, TipoMovimientoStock.Venta, -3, 7, idVenta);
        }

        // ---------- Movimientos de stock ----------

        [Fact]
        public async Task Venta_RegistraUnMovimientoVentaPorProductoConReferenciaALaVenta()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var consulta = CrearServicio("Consulta");

            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 5, 50m),
                RenglonServicio(consulta, 1, 500m));

            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            Assert.Collection(Movimientos(),
                m => AssertMovimiento(m, alimento, TipoMovimientoStock.Venta, -3, 7, idVenta),
                m => AssertMovimiento(m, collar, TipoMovimientoStock.Venta, -5, 0, idVenta));
        }

        [Fact]
        public async Task Venta_MismoProductoEnDosRenglones_RegistraUnSoloMovimientoConLaSuma()
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(alimento, 4, 90m));

            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            AssertMovimiento(Assert.Single(Movimientos()), alimento, TipoMovimientoStock.Venta, -7, 3, idVenta);
        }

        [Fact]
        public async Task Venta_SoloDeServicios_NoRegistraMovimientos()
        {
            var consulta = CrearServicio("Consulta");

            var (_, resultado) = await Vender("Efectivo", RenglonServicio(consulta, 1, 500m));

            AssertRedirigeAIndex(resultado);
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Venta_StockCambiaDespuesDeValidar_NoQuedanMovimientosYMuestraElMensaje()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var otraVenta = new CambioDeStockAntesDeLaTransaccion(collar, stockNuevo: 1);

            var (controlador, resultado) = await Vender("Efectivo", new IInterceptor[] { otraVenta },
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 2, 50m));

            Assert.True(otraVenta.SeEjecuto, "No se llegó a simular la venta simultánea.");
            AssertVuelveAlFormularioConError(controlador, resultado,
                "El stock cambió mientras se registraba la venta. Revise las cantidades e intente de nuevo.");
            AssertNoSeGuardoNada();
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Venta_FallaElGuardadoDelMovimientoConElStockYaDescontado_NoQuedaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var stockAlFallar = -1;
            var falla = new FallaAlGuardarCuando(
                FallaAlGuardarCuando.SeAgregaUnMovimiento,
                c => stockAlFallar = StockPorSql.Leer(c, alimento));
            var contexto = _base.CrearContexto(falla);

            await Assert.ThrowsAsync<FalloSimuladoAlGuardarException>(() =>
                Controladores.Ventas(contexto).Create(new VentaViewModel
                {
                    FormaDePago = "Efectivo",
                    Detalles = new List<DetalleVentaViewModel> { RenglonProducto(alimento, 3, 100m) }
                }));
            // Como al terminar la petición
            await contexto.DisposeAsync();

            Assert.True(falla.SeEjecuto, "No se llegó a simular la falla al guardar el movimiento.");
            Assert.Equal(7, stockAlFallar);
            Assert.Equal(10, StockDe(alimento));
            AssertNoSeGuardoNada();
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task EliminarVenta_RegistraLaAnulacionPorProductoYConservaLosMovimientosDeVenta()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(alimento, 4, 90m),
                RenglonProducto(collar, 2, 50m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            Desactivar(collar);

            AssertRedirigeAIndex(await Eliminar(idVenta));

            Assert.Equal(10, StockDe(alimento));
            Assert.Equal(5, StockDe(collar));
            Assert.Collection(Movimientos(),
                m => AssertMovimiento(m, alimento, TipoMovimientoStock.Venta, -7, 3, idVenta),
                m => AssertMovimiento(m, collar, TipoMovimientoStock.Venta, -2, 3, idVenta),
                m => AssertMovimiento(m, alimento, TipoMovimientoStock.AnulacionVenta, 7, 10, idVenta),
                m => AssertMovimiento(m, collar, TipoMovimientoStock.AnulacionVenta, 2, 5, idVenta));
        }

        [Fact]
        public async Task EliminarVenta_FallaLaReposicionDelSegundoProducto_NoCambiaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var stockDelPrimero = -1;
            var falla = new FallaAlGuardarCuando(
                c => c.ChangeTracker.Entries<MovimientoStock>()
                    .Any(e => e.State == EntityState.Added && e.Entity.Id_Producto == collar),
                c => stockDelPrimero = StockPorSql.Leer(c, alimento));

            await EliminarFallandoYComprobarQueNoCambiaNada(alimento, collar, falla);

            Assert.Equal(10, stockDelPrimero); // el primero ya estaba repuesto
        }

        [Fact]
        public async Task EliminarVenta_FallaElBorradoDespuesDeReponer_NoCambiaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var repuestos = (Alimento: -1, Collar: -1);
            var falla = new FallaAlGuardarCuando(
                c => c.ChangeTracker.Entries<Venta>().Any(e => e.State == EntityState.Deleted),
                c => repuestos = (StockPorSql.Leer(c, alimento), StockPorSql.Leer(c, collar)));

            await EliminarFallandoYComprobarQueNoCambiaNada(alimento, collar, falla);

            Assert.Equal((10, 5), repuestos);
        }

        private async Task EliminarFallandoYComprobarQueNoCambiaNada(
            int alimento, int collar, FallaAlGuardarCuando falla)
        {
            await Vender("Efectivo",
                RenglonProducto(alimento, 3, 100m),
                RenglonProducto(collar, 2, 50m));
            var idVenta = Assert.Single(VentasGuardadas()).Id_venta;
            var contexto = _base.CrearContexto(falla);

            await Assert.ThrowsAsync<FalloSimuladoAlGuardarException>(() =>
                Controladores.Ventas(contexto).DeleteConfirmed(idVenta));
            await contexto.DisposeAsync();

            Assert.True(falla.SeEjecuto, "No se llegó a simular la falla.");
            Assert.Equal(idVenta, Assert.Single(VentasGuardadas()).Id_venta);
            Assert.Equal(2, DetallesGuardados().Count);
            Assert.Equal(7, StockDe(alimento));
            Assert.Equal(3, StockDe(collar));
            Assert.Collection(Movimientos(),
                m => AssertMovimiento(m, alimento, TipoMovimientoStock.Venta, -3, 7, idVenta),
                m => AssertMovimiento(m, collar, TipoMovimientoStock.Venta, -2, 3, idVenta));
        }

        // ---------- Preparación ----------

        private int CrearProducto(string nombre, int stock, bool activo = true)
        {
            using var contexto = _base.CrearContexto();
            var producto = new Producto
            {
                Nombre = nombre,
                Categoria = "General",
                Stock = stock,
                Precio = 100m,
                Activo = activo
            };
            contexto.Productos.Add(producto);
            contexto.SaveChanges();
            return producto.Id_Producto;
        }

        private void Desactivar(int idProducto)
        {
            using var contexto = _base.CrearContexto();
            contexto.Productos.Single(p => p.Id_Producto == idProducto).Activo = false;
            contexto.SaveChanges();
        }

        private int CrearServicio(string nombre)
        {
            using var contexto = _base.CrearContexto();
            var servicio = new Servicio { Nombre = nombre, Descripcion = "De prueba" };
            contexto.Servicio.Add(servicio);
            contexto.SaveChanges();
            return servicio.Id_Servicio;
        }

        private static DetalleVentaViewModel RenglonProducto(int idProducto, int cantidad, decimal precio) =>
            new() { Id_producto = idProducto, Cantidad = cantidad, PrecioUnitario = precio };

        private static DetalleVentaViewModel RenglonServicio(int idServicio, int cantidad, decimal precio) =>
            new() { Id_servicio = idServicio, Cantidad = cantidad, PrecioUnitario = precio };

        // ---------- Ejecución ----------

        private Task<(VentasController, IActionResult)> Vender(
            string formaDePago, params DetalleVentaViewModel[] renglones) =>
            Vender(formaDePago, Array.Empty<IInterceptor>(), renglones);

        private async Task<(VentasController, IActionResult)> Vender(
            string formaDePago, IInterceptor[] interceptores, params DetalleVentaViewModel[] renglones)
        {
            var controlador = Controladores.Ventas(_base.CrearContexto(interceptores));
            var resultado = await controlador.Create(new VentaViewModel
            {
                FormaDePago = formaDePago,
                Detalles = renglones.ToList()
            });
            return (controlador, resultado);
        }

        private Task<IActionResult> Eliminar(int idVenta) =>
            Controladores.Ventas(_base.CrearContexto()).DeleteConfirmed(idVenta);

        // ---------- Verificación ----------

        private int StockDe(int idProducto)
        {
            using var contexto = _base.CrearContexto();
            return contexto.Productos.Single(p => p.Id_Producto == idProducto).Stock;
        }

        private bool EstaActivo(int idProducto)
        {
            using var contexto = _base.CrearContexto();
            return contexto.Productos.Single(p => p.Id_Producto == idProducto).Activo;
        }

        private List<Venta> VentasGuardadas()
        {
            using var contexto = _base.CrearContexto();
            return contexto.Ventas.Include(v => v.Detalles).ToList();
        }

        private List<DetalleVenta> DetallesGuardados()
        {
            using var contexto = _base.CrearContexto();
            return contexto.DetallesVenta.ToList();
        }

        private List<MovimientoStock> Movimientos()
        {
            using var contexto = _base.CrearContexto();
            return contexto.MovimientosStock.OrderBy(m => m.Id_MovimientoStock).ToList();
        }

        private static void AssertMovimiento(MovimientoStock movimiento, int idProducto,
            TipoMovimientoStock tipo, int cantidad, int stockResultante, int idVenta)
        {
            Assert.Equal(idProducto, movimiento.Id_Producto);
            Assert.Equal(tipo, movimiento.Tipo);
            Assert.Equal(cantidad, movimiento.Cantidad);
            Assert.Equal(stockResultante, movimiento.StockResultante);
            Assert.Equal("Venta", movimiento.ReferenciaTipo);
            Assert.Equal(idVenta, movimiento.ReferenciaId);
        }

        private void AssertNoSeGuardoNada()
        {
            Assert.Empty(VentasGuardadas());
            Assert.Empty(DetallesGuardados());
        }

        private static void AssertRedirigeAIndex(IActionResult resultado)
        {
            var redireccion = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal("Index", redireccion.ActionName);
        }

        private static void AssertVuelveAlFormularioConError(
            VentasController controlador, IActionResult resultado, string parteDelMensaje)
        {
            var vista = Assert.IsType<ViewResult>(resultado);
            Assert.Equal("Create", vista.ViewName);
            Assert.False(controlador.ModelState.IsValid);
            var errores = controlador.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            Assert.Contains(errores, e => e.Contains(parteDelMensaje));
        }

        private sealed class FalloDeGuardadoSimuladoException : Exception
        {
        }

        // Hace fallar el primer guardado: el de la venta, antes del descuento
        private sealed class FallaAlGuardar : SaveChangesInterceptor
        {
            public bool SeEjecuto { get; private set; }

            public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                SeEjecuto = true;
                throw new FalloDeGuardadoSimuladoException();
            }
        }

        // Cambia el stock justo antes de que se abra la transacción de la venta, por fuera de ella
        private sealed class CambioDeStockAntesDeLaTransaccion : DbTransactionInterceptor
        {
            private readonly int _idProducto;
            private readonly int _stockNuevo;

            public CambioDeStockAntesDeLaTransaccion(int idProducto, int stockNuevo)
            {
                _idProducto = idProducto;
                _stockNuevo = stockNuevo;
            }

            public bool SeEjecuto { get; private set; }

            public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
                DbConnection connection,
                TransactionStartingEventData eventData,
                InterceptionResult<DbTransaction> result,
                CancellationToken cancellationToken = default)
            {
                await using var comando = connection.CreateCommand();
                comando.CommandText =
                    $"UPDATE Productos SET Stock = {_stockNuevo} WHERE Id_Producto = {_idProducto}";
                await comando.ExecuteNonQueryAsync(cancellationToken);
                SeEjecuto = true;
                return result;
            }
        }
    }
}
