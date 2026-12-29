using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Inventario;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class StockServiceTests : IDisposable
    {
        private readonly BaseDeDatosDePrueba _base = new();

        public void Dispose() => _base.Dispose();

        // ---------- Entradas y salidas ----------

        [Fact]
        public async Task Entrada_SumaElStockYGuardaElMovimientoConCantidadPositiva()
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            var resultado = await Servicio().RegistrarEntradaAsync(alimento, 5, TipoMovimientoStock.Compra);

            AssertCorrecto(resultado, 15);
            Assert.Equal(15, StockDe(alimento));
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(alimento, movimiento.Id_Producto);
            Assert.Equal(TipoMovimientoStock.Compra, movimiento.Tipo);
            Assert.Equal(5, movimiento.Cantidad);
            Assert.Equal(15, movimiento.StockResultante);
        }

        [Fact]
        public async Task Salida_RestaElStockYGuardaElMovimientoConCantidadNegativa()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 7);

            var resultado = await Servicio().RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);

            AssertCorrecto(resultado, 7);
            Assert.Equal(7, StockDe(alimento));
            Assert.Equal(7, StockDe(collar));
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(alimento, movimiento.Id_Producto);
            Assert.Equal(TipoMovimientoStock.Venta, movimiento.Tipo);
            Assert.Equal(-3, movimiento.Cantidad);
            Assert.Equal(7, movimiento.StockResultante);
        }

        [Fact]
        public async Task Salida_IgualAlStock_DejaElStockEnCero()
        {
            var alimento = CrearProducto("Alimento", stock: 4);

            var resultado = await Servicio().RegistrarSalidaAsync(alimento, 4, TipoMovimientoStock.Venta);

            AssertCorrecto(resultado, 0);
            Assert.Equal(0, StockDe(alimento));
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(-4, movimiento.Cantidad);
            Assert.Equal(0, movimiento.StockResultante);
        }

        [Theory]
        [InlineData(TipoMovimientoStock.Venta)]
        [InlineData(TipoMovimientoStock.Ajuste)]
        [InlineData(TipoMovimientoStock.AnulacionCompra)]
        public async Task Salida_MayorAlStock_FallaYNoModificaNada(TipoMovimientoStock tipo)
        {
            var alimento = CrearProducto("Alimento", stock: 4);

            var resultado = await Servicio().RegistrarSalidaAsync(alimento, 5, tipo);

            AssertFallido(resultado);
            Assert.Equal(4, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Salida_DelMismoProductoDosVecesYLaSumaNoAlcanza_AlRevertirNoQuedaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 5);
            var contexto = _base.CrearContexto();
            var servicio = Servicio(contexto);

            await using (var transaccion = await contexto.Database.BeginTransactionAsync())
            {
                AssertCorrecto(await servicio.RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta), 2);
                AssertFallido(await servicio.RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta));
                await transaccion.RollbackAsync();
            }

            Assert.Equal(5, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- StockResultante ----------

        [Fact]
        public async Task StockResultante_EnOperacionesSeguidasConElMismoServicio_SigueElStockDeLaBase()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();

            AssertCorrecto(await servicio.RegistrarEntradaAsync(alimento, 5, TipoMovimientoStock.Compra), 15);
            AssertCorrecto(await servicio.RegistrarSalidaAsync(alimento, 12, TipoMovimientoStock.Venta), 3);
            AssertFallido(await servicio.RegistrarSalidaAsync(alimento, 4, TipoMovimientoStock.Venta));
            AssertCorrecto(await servicio.RegistrarEntradaAsync(alimento, 2, TipoMovimientoStock.AnulacionVenta), 5);
            AssertCorrecto(await servicio.RegistrarSalidaAsync(alimento, 5, TipoMovimientoStock.Ajuste), 0);

            Assert.Equal(0, StockDe(alimento));
            Assert.Equal(
                new[] { (5, 15), (-12, 3), (2, 5), (-5, 0) },
                Movimientos().Select(m => (m.Cantidad, m.StockResultante)));
        }

        [Theory]
        [InlineData(true, 23)]
        [InlineData(false, 17)]
        public async Task StockResultante_OtroContextoCambioElStockDespuesDeLeerlo_UsaElDeLaBase(
            bool esEntrada, int esperado)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();
            var leido = contexto.Productos.Single(p => p.Id_Producto == alimento);
            CambiarStock(alimento, 20);

            var resultado = esEntrada
                ? await Servicio(contexto).RegistrarEntradaAsync(alimento, 3, TipoMovimientoStock.Compra)
                : await Servicio(contexto).RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);

            AssertCorrecto(resultado, esperado);
            Assert.Equal(esperado, StockDe(alimento));
            Assert.Equal(esperado, Assert.Single(Movimientos()).StockResultante);
            Assert.Equal(esperado, leido.Stock);
        }

        [Fact]
        public async Task Salida_OtroContextoSeLlevoElStockDespuesDeLeerlo_FallaYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();
            _ = contexto.Productos.Single(p => p.Id_Producto == alimento);
            CambiarStock(alimento, 2);

            var resultado = await Servicio(contexto).RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);

            AssertFallido(resultado);
            Assert.Equal(2, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Transacciones ----------

        [Fact]
        public async Task TransaccionExterna_ConRollback_NoQuedaNiStockNiMovimiento()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var contexto = _base.CrearContexto();
            var servicio = Servicio(contexto);

            await using (var transaccion = await contexto.Database.BeginTransactionAsync())
            {
                AssertCorrecto(await servicio.RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta), 7);
                AssertCorrecto(await servicio.RegistrarEntradaAsync(collar, 2, TipoMovimientoStock.Compra), 7);

                // El servicio no la confirmó ni la cerró: la transacción sigue siendo de quien llama
                Assert.Same(transaccion, contexto.Database.CurrentTransaction);
                await transaccion.RollbackAsync();
            }

            Assert.Equal(10, StockDe(alimento));
            Assert.Equal(5, StockDe(collar));
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task TransaccionExterna_ConCommit_QuedanElStockYLosMovimientos()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var contexto = _base.CrearContexto();
            var servicio = Servicio(contexto);

            await using (var transaccion = await contexto.Database.BeginTransactionAsync())
            {
                await servicio.RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);
                await servicio.RegistrarEntradaAsync(collar, 2, TipoMovimientoStock.Compra);
                await transaccion.CommitAsync();
            }

            Assert.Equal(7, StockDe(alimento));
            Assert.Equal(7, StockDe(collar));
            Assert.Equal(new[] { -3, 2 }, Movimientos().Select(m => m.Cantidad));
        }

        // ---------- Casos borde ----------

        [Theory]
        [InlineData(true, 0)]
        [InlineData(true, -3)]
        [InlineData(false, 0)]
        [InlineData(false, -3)]
        public async Task Cantidad_CeroONegativa_LanzaArgumentOutOfRangeYNoModificaNada(
            bool esEntrada, int cantidad)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => esEntrada
                ? servicio.RegistrarEntradaAsync(alimento, cantidad, TipoMovimientoStock.Ajuste)
                : servicio.RegistrarSalidaAsync(alimento, cantidad, TipoMovimientoStock.Ajuste));

            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Operacion_ProductoInexistente_FallaYNoModificaNada(bool esEntrada)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();

            var resultado = esEntrada
                ? await servicio.RegistrarEntradaAsync(9999, 1, TipoMovimientoStock.Compra)
                : await servicio.RegistrarSalidaAsync(9999, 1, TipoMovimientoStock.Venta);

            AssertFallido(resultado);
            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Salida_PorVentaDeProductoInactivo_FallaYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10, activo: false);

            var resultado = await Servicio().RegistrarSalidaAsync(alimento, 1, TipoMovimientoStock.Venta);

            AssertFallido(resultado);
            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Salida_PorAjusteDeProductoInactivo_Funciona()
        {
            var alimento = CrearProducto("Alimento", stock: 10, activo: false);

            var resultado = await Servicio().RegistrarSalidaAsync(alimento, 4, TipoMovimientoStock.Ajuste);

            AssertCorrecto(resultado, 6);
            Assert.Equal(6, StockDe(alimento));
            Assert.Equal(-4, Assert.Single(Movimientos()).Cantidad);
        }

        [Fact]
        public async Task Entrada_PorAnulacionDeVentaDeProductoInactivo_Funciona()
        {
            var alimento = CrearProducto("Alimento", stock: 10, activo: false);

            var resultado = await Servicio()
                .RegistrarEntradaAsync(alimento, 3, TipoMovimientoStock.AnulacionVenta);

            AssertCorrecto(resultado, 13);
            Assert.Equal(13, StockDe(alimento));
            Assert.Equal(3, Assert.Single(Movimientos()).Cantidad);
        }

        // ---------- Falla al guardar el movimiento ----------

        // despuesDeInsertar: la falla llega con la fila del movimiento ya escrita
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task FallaAlGuardarElMovimiento_SinTransaccionExterna_NoModificaNada(bool despuesDeInsertar)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var falla = new FallaAlGuardar(despuesDeInsertar) { Activa = true };
            var contexto = _base.CrearContexto(falla);

            await Assert.ThrowsAsync<FalloSimuladoException>(() =>
                Servicio(contexto).RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta));

            Assert.Null(contexto.Database.CurrentTransaction);
            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());

            falla.Activa = false;
            await contexto.SaveChangesAsync();
            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task FallaAlGuardarElMovimiento_YQuienLlamaConfirmaIgual_SoloQuedaLoAnterior(
            bool despuesDeInsertar)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var collar = CrearProducto("Collar", stock: 5);
            var falla = new FallaAlGuardar(despuesDeInsertar);
            var contexto = _base.CrearContexto(falla);
            var servicio = Servicio(contexto);

            await using (var transaccion = await contexto.Database.BeginTransactionAsync())
            {
                await servicio.RegistrarSalidaAsync(alimento, 2, TipoMovimientoStock.Venta);
                falla.Activa = true;
                await Assert.ThrowsAsync<FalloSimuladoException>(() =>
                    servicio.RegistrarSalidaAsync(collar, 3, TipoMovimientoStock.Venta));
                falla.Activa = false;
                await transaccion.CommitAsync();
            }
            await contexto.SaveChangesAsync();

            Assert.Equal(8, StockDe(alimento));
            Assert.Equal(5, StockDe(collar));
            Assert.Equal(alimento, Assert.Single(Movimientos()).Id_Producto);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task LaBaseRechazaElMovimiento_NoCambiaElStock(bool conTransaccionExterna)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();
            await contexto.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RechazarMovimiento BEFORE INSERT ON MovimientosStock " +
                "BEGIN SELECT RAISE(ABORT, 'movimiento rechazado'); END");
            var transaccion = conTransaccionExterna
                ? await contexto.Database.BeginTransactionAsync()
                : null;

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                Servicio(contexto).RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta));
            if (transaccion != null)
            {
                await transaccion.CommitAsync();
                await transaccion.DisposeAsync();
            }

            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Producto ya rastreado por el contexto ----------

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task ProductoRastreado_UnSaveChangesPosterior_NoPisaElStockNuevo(
            bool marcadoConUpdate, bool conTransaccionExterna)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();
            var producto = contexto.Productos.Single(p => p.Id_Producto == alimento);
            if (marcadoConUpdate)
            {
                contexto.Productos.Update(producto);
            }
            var transaccion = conTransaccionExterna
                ? await contexto.Database.BeginTransactionAsync()
                : null;

            await Servicio(contexto).RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);
            producto.Nombre = "Alimento premium";
            await contexto.SaveChangesAsync();
            if (transaccion != null)
            {
                await transaccion.CommitAsync();
                await transaccion.DisposeAsync();
            }

            Assert.Equal(7, producto.Stock);
            Assert.Equal(7, StockDe(alimento));
            Assert.Equal("Alimento premium", NombreDe(alimento));
            Assert.Single(Movimientos());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ProductoRastreado_SiFallaElMovimiento_UnSaveChangesPosteriorNoCambiaElStock(
            bool despuesDeInsertar)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var falla = new FallaAlGuardar(despuesDeInsertar) { Activa = true };
            var contexto = _base.CrearContexto(falla);
            var producto = contexto.Productos.Single(p => p.Id_Producto == alimento);

            await Assert.ThrowsAsync<FalloSimuladoException>(() =>
                Servicio(contexto).RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta));
            falla.Activa = false;
            producto.Nombre = "Alimento premium";
            await contexto.SaveChangesAsync();

            Assert.Equal(10, producto.Stock);
            Assert.Equal(10, StockDe(alimento));
            Assert.Equal("Alimento premium", NombreDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Datos del movimiento ----------

        [Fact]
        public async Task Movimiento_ConUsuarioLogueado_GuardaSuIdYNombreCompleto()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var usuario = UsuarioLogueado(
                new Claim(ClaimTypes.NameIdentifier, "id-123"),
                new Claim(ClaimTypes.Name, "aperez"),
                new Claim(VeterinariaClaimsPrincipalFactory.ClaimNombreCompleto, "Ana Pérez"));

            await Servicio(usuario: usuario).RegistrarEntradaAsync(alimento, 1, TipoMovimientoStock.Compra);

            var movimiento = Assert.Single(Movimientos());
            Assert.Equal("id-123", movimiento.UsuarioId);
            Assert.Equal("Ana Pérez", movimiento.UsuarioNombre);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Movimiento_SinNombreCompleto_GuardaElNombreDeUsuario(string? nombreCompleto)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "id-123"),
                new(ClaimTypes.Name, "aperez")
            };
            if (nombreCompleto != null)
            {
                claims.Add(new(VeterinariaClaimsPrincipalFactory.ClaimNombreCompleto, nombreCompleto));
            }

            await Servicio(usuario: UsuarioLogueado(claims.ToArray()))
                .RegistrarSalidaAsync(alimento, 1, TipoMovimientoStock.Venta);

            var movimiento = Assert.Single(Movimientos());
            Assert.Equal("id-123", movimiento.UsuarioId);
            Assert.Equal("aperez", movimiento.UsuarioNombre);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Movimiento_SinUsuario_GuardaSistemaSinUsuarioId(bool conPeticionAnonima)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var anonimo = conPeticionAnonima ? new ClaimsPrincipal(new ClaimsIdentity()) : null;

            await Servicio(usuario: anonimo).RegistrarEntradaAsync(alimento, 1, TipoMovimientoStock.Ajuste);

            var movimiento = Assert.Single(Movimientos());
            Assert.Null(movimiento.UsuarioId);
            Assert.Equal("Sistema", movimiento.UsuarioNombre);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Movimiento_GuardaTipoMotivoReferenciaYFechaLocal(bool esEntrada)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();
            var antes = DateTime.Now;

            if (esEntrada)
            {
                await servicio.RegistrarEntradaAsync(
                    alimento, 2, TipoMovimientoStock.AnulacionVenta, "Venta anulada", "Venta", 123);
            }
            else
            {
                await servicio.RegistrarSalidaAsync(
                    alimento, 2, TipoMovimientoStock.AnulacionCompra, "Venta anulada", "Venta", 123);
            }

            var despues = DateTime.Now;
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(
                esEntrada ? TipoMovimientoStock.AnulacionVenta : TipoMovimientoStock.AnulacionCompra,
                movimiento.Tipo);
            Assert.Equal("Venta anulada", movimiento.Motivo);
            Assert.Equal("Venta", movimiento.ReferenciaTipo);
            Assert.Equal(123, movimiento.ReferenciaId);
            Assert.InRange(movimiento.Fecha, antes, despues);
        }

        [Fact]
        public async Task Movimiento_SinMotivoNiReferencia_LosGuardaVacios()
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            await Servicio().RegistrarEntradaAsync(alimento, 1, TipoMovimientoStock.Ajuste);

            var movimiento = Assert.Single(Movimientos());
            Assert.Null(movimiento.Motivo);
            Assert.Null(movimiento.ReferenciaTipo);
            Assert.Null(movimiento.ReferenciaId);
        }

        // ---------- Motivo ----------

        [Theory]
        [InlineData("entrada")]
        [InlineData("salida")]
        [InlineData("fijar")]
        public async Task Motivo_De200Caracteres_SeAceptaYSeGuardaCompleto(string operacion)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var motivo = new string('a', 200);

            var resultado = await Operar(Servicio(), operacion, alimento, motivo);

            Assert.True(resultado.Exitoso);
            Assert.Equal(motivo, Assert.Single(Movimientos()).Motivo);
        }

        [Theory]
        [InlineData("entrada")]
        [InlineData("salida")]
        [InlineData("fijar")]
        public async Task Motivo_De201Caracteres_LanzaArgumentExceptionYNoModificaNada(string operacion)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();

            await Assert.ThrowsAsync<ArgumentException>(
                () => Operar(servicio, operacion, alimento, new string('a', 201)));

            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Tipos según el sentido ----------

        [Theory]
        [InlineData(true, TipoMovimientoStock.Inicial, 11)]
        [InlineData(true, TipoMovimientoStock.Compra, 11)]
        [InlineData(true, TipoMovimientoStock.AnulacionVenta, 11)]
        [InlineData(true, TipoMovimientoStock.Ajuste, 11)]
        [InlineData(false, TipoMovimientoStock.Venta, 9)]
        [InlineData(false, TipoMovimientoStock.AnulacionCompra, 9)]
        [InlineData(false, TipoMovimientoStock.Ajuste, 9)]
        public async Task Tipo_QueCorrespondeAlSentido_SeAcepta(
            bool esEntrada, TipoMovimientoStock tipo, int esperado)
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            var resultado = esEntrada
                ? await Servicio().RegistrarEntradaAsync(alimento, 1, tipo)
                : await Servicio().RegistrarSalidaAsync(alimento, 1, tipo);

            AssertCorrecto(resultado, esperado);
            Assert.Equal(tipo, Assert.Single(Movimientos()).Tipo);
        }

        [Theory]
        [InlineData(true, TipoMovimientoStock.Venta)]
        [InlineData(true, TipoMovimientoStock.AnulacionCompra)]
        [InlineData(true, (TipoMovimientoStock)99)]
        [InlineData(false, TipoMovimientoStock.Inicial)]
        [InlineData(false, TipoMovimientoStock.Compra)]
        [InlineData(false, TipoMovimientoStock.AnulacionVenta)]
        [InlineData(false, (TipoMovimientoStock)99)]
        public async Task Tipo_QueContradiceElSentidoODesconocido_LanzaArgumentExceptionYNoModificaNada(
            bool esEntrada, TipoMovimientoStock tipo)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();

            await Assert.ThrowsAsync<ArgumentException>(() => esEntrada
                ? servicio.RegistrarEntradaAsync(alimento, 1, tipo)
                : servicio.RegistrarSalidaAsync(alimento, 1, tipo));

            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Fecha ----------

        [Theory]
        [InlineData("entrada")]
        [InlineData("salida")]
        [InlineData("fijar")]
        public async Task Fecha_DelMovimiento_EsPosteriorALaActualizacionDelStock(string operacion)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var demora = new DemoraDespuesDeActualizarProductos();

            await Operar(Servicio(_base.CrearContexto(demora)), operacion, alimento, null);

            Assert.NotNull(demora.Termino);
            Assert.True(Assert.Single(Movimientos()).Fecha >= demora.Termino,
                "El movimiento se fechó antes de actualizar el stock.");
        }

        // ---------- El stock cambia justo antes del UPDATE ----------

        // Falla si el stock nuevo se calcula sobre un valor leído antes, aunque sea en la misma operación
        [Theory]
        [InlineData(true, 23)]
        [InlineData(false, 17)]
        public async Task StockCambiadoJustoAntesDelUpdate_LaOperacionParteDelValorCambiado(
            bool esEntrada, int esperado)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var cambio = new CambioDeStockAntesDelUpdate(alimento, 20);
            var servicio = Servicio(_base.CrearContexto(cambio));

            var resultado = esEntrada
                ? await servicio.RegistrarEntradaAsync(alimento, 3, TipoMovimientoStock.Compra)
                : await servicio.RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertCorrecto(resultado, esperado);
            Assert.Equal(esperado, StockDe(alimento));
            Assert.Equal(esperado, Assert.Single(Movimientos()).StockResultante);
        }

        // La transacción es externa para que el cambio simulado sobreviva al fallo de la salida
        [Fact]
        public async Task StockCambiadoJustoAntesDelUpdate_SalidaQueYaNoAlcanza_FallaYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var cambio = new CambioDeStockAntesDelUpdate(alimento, 2);
            var contexto = _base.CrearContexto(cambio);

            await using (var transaccion = await contexto.Database.BeginTransactionAsync())
            {
                var resultado = await Servicio(contexto)
                    .RegistrarSalidaAsync(alimento, 3, TipoMovimientoStock.Venta);
                AssertFallido(resultado);
                await transaccion.CommitAsync();
            }

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            Assert.Equal(2, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Fijar el stock ----------

        [Theory]
        [InlineData(15, 5)]
        [InlineData(4, -6)]
        [InlineData(0, -10)]
        public async Task Fijar_OtroValor_DejaEseStockYRegistraUnAjusteConLaDiferencia(
            int stockNuevo, int diferencia)
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            var resultado = await Servicio().FijarStockAsync(alimento, stockNuevo, "Recuento", "Recuento", 7);

            AssertCorrecto(resultado, stockNuevo);
            Assert.Equal(stockNuevo, StockDe(alimento));
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(alimento, movimiento.Id_Producto);
            Assert.Equal(TipoMovimientoStock.Ajuste, movimiento.Tipo);
            Assert.Equal(diferencia, movimiento.Cantidad);
            Assert.Equal(stockNuevo, movimiento.StockResultante);
            Assert.Equal("Recuento", movimiento.Motivo);
            Assert.Equal("Recuento", movimiento.ReferenciaTipo);
            Assert.Equal(7, movimiento.ReferenciaId);
        }

        [Fact]
        public async Task Fijar_ElMismoValor_EsExitosoSinMovimientoYSincronizaElProductoRastreado()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();
            var producto = contexto.Productos.Single(p => p.Id_Producto == alimento);
            CambiarStock(alimento, 7);

            var resultado = await Servicio(contexto).FijarStockAsync(alimento, 7);

            AssertCorrecto(resultado, 7);
            Assert.Equal(7, producto.Stock);
            Assert.Empty(Movimientos());

            producto.Nombre = "Alimento premium";
            await contexto.SaveChangesAsync();
            Assert.Equal(7, StockDe(alimento));
        }

        [Fact]
        public async Task Fijar_ConElProductoRastreadoViejo_CalculaLaDiferenciaConElDeLaBase()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();
            var producto = contexto.Productos.Single(p => p.Id_Producto == alimento);
            CambiarStock(alimento, 7);

            var resultado = await Servicio(contexto).FijarStockAsync(alimento, 10);

            AssertCorrecto(resultado, 10);
            Assert.Equal(10, StockDe(alimento));
            Assert.Equal(10, producto.Stock);
            Assert.Equal(3, Assert.Single(Movimientos()).Cantidad);
        }

        [Fact]
        public async Task Fijar_Negativo_LanzaArgumentOutOfRangeYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var servicio = Servicio();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => servicio.FijarStockAsync(alimento, -1));

            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Fijar_ProductoInexistente_FallaYNoModificaNada()
        {
            var alimento = CrearProducto("Alimento", stock: 10);

            var resultado = await Servicio().FijarStockAsync(9999, 5);

            AssertFallido(resultado);
            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Fijar_ProductoInactivo_Funciona()
        {
            var alimento = CrearProducto("Alimento", stock: 10, activo: false);

            var resultado = await Servicio().FijarStockAsync(alimento, 3);

            AssertCorrecto(resultado, 3);
            Assert.Equal(3, StockDe(alimento));
            Assert.Equal(-7, Assert.Single(Movimientos()).Cantidad);
        }

        [Fact]
        public async Task Fijar_StockCambiadoJustoAntesDelPrimerUpdate_DejaElValorYLaDiferenciaCorrecta()
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var cambio = new CambioDeStockAntesDelUpdate(alimento, 20);

            var resultado = await Servicio(_base.CrearContexto(cambio)).FijarStockAsync(alimento, 15);

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertCorrecto(resultado, 15);
            Assert.Equal(15, StockDe(alimento));
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(-5, movimiento.Cantidad);
            Assert.Equal(15, movimiento.StockResultante);
        }

        [Theory]
        [InlineData(false, 10, 0)]
        [InlineData(true, 4, 1)]
        public async Task Fijar_EnTransaccionExterna_RespetaElRollbackOElCommit(
            bool confirmar, int stockFinal, int movimientos)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var contexto = _base.CrearContexto();

            await using (var transaccion = await contexto.Database.BeginTransactionAsync())
            {
                AssertCorrecto(await Servicio(contexto).FijarStockAsync(alimento, 4), 4);
                Assert.Same(transaccion, contexto.Database.CurrentTransaction);
                if (confirmar)
                {
                    await transaccion.CommitAsync();
                }
                else
                {
                    await transaccion.RollbackAsync();
                }
            }

            Assert.Equal(stockFinal, StockDe(alimento));
            Assert.Equal(movimientos, Movimientos().Count);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task Fijar_FallaAlGuardarElMovimiento_NoModificaNada(
            bool despuesDeInsertar, bool conTransaccionExterna)
        {
            var alimento = CrearProducto("Alimento", stock: 10);
            var falla = new FallaAlGuardar(despuesDeInsertar) { Activa = true };
            var contexto = _base.CrearContexto(falla);
            var transaccion = conTransaccionExterna
                ? await contexto.Database.BeginTransactionAsync()
                : null;

            await Assert.ThrowsAsync<FalloSimuladoException>(() =>
                Servicio(contexto).FijarStockAsync(alimento, 4));

            falla.Activa = false;
            if (transaccion != null)
            {
                // Aunque quien llama capture el error y confirme
                await transaccion.CommitAsync();
                await transaccion.DisposeAsync();
            }
            await contexto.SaveChangesAsync();

            Assert.Equal(10, StockDe(alimento));
            Assert.Empty(Movimientos());
        }

        // ---------- Registro en la app ----------

        [Fact]
        public void App_ResuelveStockServiceUnoPorAmbito()
        {
            using var app = new FabricaDeAppDePrueba();
            using var ambito = app.Services.CreateScope();
            using var otroAmbito = app.Services.CreateScope();

            var servicio = ambito.ServiceProvider.GetRequiredService<StockService>();

            Assert.Same(servicio, ambito.ServiceProvider.GetRequiredService<StockService>());
            Assert.NotSame(servicio, otroAmbito.ServiceProvider.GetRequiredService<StockService>());
        }

        // ---------- Preparación ----------

        // Entrada o salida de 1, o fijar en 5
        private static Task<ResultadoStock> Operar(
            StockService servicio, string operacion, int idProducto, string? motivo) => operacion switch
        {
            "entrada" => servicio.RegistrarEntradaAsync(idProducto, 1, TipoMovimientoStock.Compra, motivo),
            "salida" => servicio.RegistrarSalidaAsync(idProducto, 1, TipoMovimientoStock.Venta, motivo),
            _ => servicio.FijarStockAsync(idProducto, 5, motivo)
        };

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

        private void CambiarStock(int idProducto, int stock)
        {
            using var contexto = _base.CrearContexto();
            contexto.Productos.Single(p => p.Id_Producto == idProducto).Stock = stock;
            contexto.SaveChanges();
        }

        private StockService Servicio(VeterinariaContext? contexto = null, ClaimsPrincipal? usuario = null) =>
            new(contexto ?? _base.CrearContexto(), new AccesoHttpDePrueba(usuario));

        private static ClaimsPrincipal UsuarioLogueado(params Claim[] claims) =>
            new(new ClaimsIdentity(claims, authenticationType: "Prueba"));

        // ---------- Verificación ----------

        private int StockDe(int idProducto)
        {
            using var contexto = _base.CrearContexto();
            return contexto.Productos.Single(p => p.Id_Producto == idProducto).Stock;
        }

        private string NombreDe(int idProducto)
        {
            using var contexto = _base.CrearContexto();
            return contexto.Productos.Single(p => p.Id_Producto == idProducto).Nombre;
        }

        private List<MovimientoStock> Movimientos()
        {
            using var contexto = _base.CrearContexto();
            return contexto.MovimientosStock.OrderBy(m => m.Id_MovimientoStock).ToList();
        }

        private static void AssertCorrecto(ResultadoStock resultado, int stockResultante)
        {
            Assert.True(resultado.Exitoso);
            Assert.Equal(stockResultante, resultado.StockResultante);
        }

        private static void AssertFallido(ResultadoStock resultado)
        {
            Assert.False(resultado.Exitoso);
            Assert.Null(resultado.StockResultante);
        }

        // HttpContextAccessor real guarda el contexto en un AsyncLocal estático; este no comparte nada
        private sealed class AccesoHttpDePrueba : IHttpContextAccessor
        {
            public AccesoHttpDePrueba(ClaimsPrincipal? usuario)
            {
                HttpContext = usuario == null ? null : new DefaultHttpContext { User = usuario };
            }

            public HttpContext? HttpContext { get; set; }
        }

        // Anota cuándo terminó el último UPDATE de Productos. La demora separa ese momento
        // de cualquier fecha tomada antes.
        private sealed class DemoraDespuesDeActualizarProductos : DbCommandInterceptor
        {
            public DateTime? Termino { get; private set; }

            public override async ValueTask<int> NonQueryExecutedAsync(
                DbCommand command,
                CommandExecutedEventData eventData,
                int result,
                CancellationToken cancellationToken = default)
            {
                if (command.CommandText.Contains("UPDATE \"Productos\""))
                {
                    await Task.Delay(100, cancellationToken);
                    Termino = DateTime.Now;
                }
                return result;
            }
        }

        private sealed class FalloSimuladoException : Exception
        {
        }

        // Hace fallar el guardado del movimiento, cuando el stock ya se cambió
        private sealed class FallaAlGuardar : SaveChangesInterceptor
        {
            private readonly bool _despuesDeInsertar;

            public FallaAlGuardar(bool despuesDeInsertar) => _despuesDeInsertar = despuesDeInsertar;

            public bool Activa { get; set; }

            public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                if (Activa && !_despuesDeInsertar)
                {
                    throw new FalloSimuladoException();
                }
                return ValueTask.FromResult(result);
            }

            public override ValueTask<int> SavedChangesAsync(
                SaveChangesCompletedEventData eventData,
                int result,
                CancellationToken cancellationToken = default)
            {
                if (Activa && _despuesDeInsertar)
                {
                    throw new FalloSimuladoException();
                }
                return ValueTask.FromResult(result);
            }
        }
    }
}
