using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Veterinaria_AppWeb.Controllers;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class ProductosControllerTests : IDisposable
    {
        private readonly BaseDeDatosDePrueba _base = new();

        public void Dispose() => _base.Dispose();

        // ---------- Crear y editar ----------

        [Fact]
        public async Task Crear_ConTodosLosCamposNuevos_LosGuardaYElPrecioQuedaComoSeIngreso()
        {
            var (_, resultado) = await Crear(Formulario("Alimento", p =>
            {
                p.Codigo = "ALI-001";
                p.CostoNeto = 150.75m;
                p.AlicuotaIVA = 10.5m;
                p.StockMinimo = 4;
                p.Precio = 299.97m;
            }));

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal("ALI-001", guardado.Codigo);
            Assert.Equal(150.75m, guardado.CostoNeto);
            Assert.Equal(10.5m, guardado.AlicuotaIVA);
            Assert.Equal(4, guardado.StockMinimo);
            Assert.Equal(299.97m, guardado.Precio);
            Assert.True(guardado.Activo);
        }

        [Fact]
        public async Task Editar_ConTodosLosCamposNuevos_LosGuardaYElPrecioQuedaComoSeIngreso()
        {
            var id = Sembrar("Alimento", codigo: "VIEJO", costo: 1m, alicuota: 21m, stockMinimo: 1, precio: 100m);

            var (_, resultado) = await Editar(Formulario("Alimento", p =>
            {
                p.Id_Producto = id;
                p.Codigo = "NUEVO";
                p.CostoNeto = 80.10m;
                p.AlicuotaIVA = 10.5m;
                p.StockMinimo = 7;
                p.Precio = 299.97m;
            }));

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal("NUEVO", guardado.Codigo);
            Assert.Equal(80.10m, guardado.CostoNeto);
            Assert.Equal(10.5m, guardado.AlicuotaIVA);
            Assert.Equal(7, guardado.StockMinimo);
            Assert.Equal(299.97m, guardado.Precio);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("10.5")]
        [InlineData("21")]
        public async Task Crear_ConCadaAlicuota_GuardaEsaAlicuota(string texto)
        {
            var alicuota = Decimal(texto);

            await Crear(Formulario("Alimento", p => p.AlicuotaIVA = alicuota));

            Assert.Equal(alicuota, Assert.Single(Guardados()).AlicuotaIVA);
        }

        [Theory]
        [InlineData("21", "0")]
        [InlineData("21", "10.5")]
        [InlineData("0", "21")]
        public async Task Editar_CambiandoLaAlicuota_GuardaLaNueva(string anterior, string nueva)
        {
            var id = Sembrar("Alimento", alicuota: Decimal(anterior));

            await Editar(Formulario("Alimento", p =>
            {
                p.Id_Producto = id;
                p.AlicuotaIVA = Decimal(nueva);
            }));

            Assert.Equal(Decimal(nueva), Assert.Single(Guardados()).AlicuotaIVA);
        }

        // ---------- Valores por defecto ----------

        [Fact]
        public async Task ProductoNuevoSinAlicuota_TieneAlicuota21YCamposNuevosEnCero()
        {
            var entidad = new Producto();
            var formulario = new ProductoViewModel();
            var vistaCrear = Assert.IsType<ViewResult>(Controladores.Productos(_base.CrearContexto()).Create());

            Assert.Equal(21m, entidad.AlicuotaIVA);
            Assert.Equal(0m, entidad.CostoNeto);
            Assert.Equal(0, entidad.StockMinimo);
            Assert.Null(entidad.Codigo);
            Assert.Equal(21m, formulario.AlicuotaIVA);
            Assert.Equal(21m, Assert.IsType<ProductoViewModel>(vistaCrear.Model).AlicuotaIVA);

            await Crear(Formulario("Alimento"));
            Assert.Equal(21m, Assert.Single(Guardados()).AlicuotaIVA);
        }

        // ---------- Código ----------

        [Fact]
        public async Task Crear_CodigoConEspaciosEnLosExtremos_SeGuardaSinEllos()
        {
            await Crear(Formulario("Alimento", p => p.Codigo = "  AB 12  "));

            Assert.Equal("AB 12", Assert.Single(Guardados()).Codigo);
        }

        [Fact]
        public async Task Editar_CodigoConEspaciosEnLosExtremos_SeGuardaSinEllos()
        {
            var id = Sembrar("Alimento");

            await Editar(Formulario("Alimento", p => { p.Id_Producto = id; p.Codigo = "  AB12 "; }));

            Assert.Equal("AB12", Assert.Single(Guardados()).Codigo);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Crear_CodigoVacio_SeGuardaNullYConvivenVariosSinCodigo(string? codigo)
        {
            var (_, primero) = await Crear(Formulario("Alimento", p => p.Codigo = codigo));
            var (_, segundo) = await Crear(Formulario("Collar", p => p.Codigo = codigo));

            AssertRedirigeAIndex(primero);
            AssertRedirigeAIndex(segundo);
            var guardados = Guardados();
            Assert.Equal(2, guardados.Count);
            Assert.All(guardados, p => Assert.Null(p.Codigo));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Editar_BorrandoElCodigo_QuedaNullAunqueHayaOtroSinCodigo(string codigo)
        {
            Sembrar("Collar");
            var id = Sembrar("Alimento", codigo: "ALI-001");

            var (_, resultado) = await Editar(Formulario("Alimento", p => { p.Id_Producto = id; p.Codigo = codigo; }));

            AssertRedirigeAIndex(resultado);
            Assert.All(Guardados(), p => Assert.Null(p.Codigo));
        }

        [Theory]
        [InlineData("ALI-001")]
        [InlineData("  ALI-001  ")]
        [InlineData("ali-001")]
        [InlineData(" Ali-001 ")]
        public async Task Crear_CodigoRepetido_MuestraErrorYNoGuarda(string codigo)
        {
            Sembrar("Collar", codigo: "ALI-001");

            var (controlador, resultado) = await Crear(Formulario("Alimento", p => p.Codigo = codigo));

            var error = AssertErrorEnCodigo(controlador, resultado);
            Assert.DoesNotContain("inactivo", error);
            Assert.Equal("Collar", Assert.Single(Guardados()).Nombre);
        }

        [Fact]
        public async Task Crear_CodigoDeUnProductoInactivo_AvisaQueEstaInactivoYNoGuarda()
        {
            Sembrar("Collar", codigo: "ALI-001", activo: false);

            var (controlador, resultado) = await Crear(Formulario("Alimento", p => p.Codigo = " ali-001 "));

            Assert.Contains("inactivo", AssertErrorEnCodigo(controlador, resultado));
            Assert.Single(Guardados());
        }

        [Theory]
        [InlineData("ALI-001")]
        [InlineData("  ALI-001  ")]
        [InlineData("ali-001")]
        public async Task Editar_CodigoDeOtroProducto_MuestraErrorYNoModificaNada(string codigo)
        {
            Sembrar("Collar", codigo: "ALI-001");
            var id = Sembrar("Alimento", codigo: "ALI-002", precio: 100m);

            var (controlador, resultado) = await Editar(Formulario("Alimento", p =>
            {
                p.Id_Producto = id;
                p.Codigo = codigo;
                p.Precio = 555m;
            }));

            var error = AssertErrorEnCodigo(controlador, resultado);
            Assert.DoesNotContain("inactivo", error);
            var guardado = Guardados().Single(p => p.Id_Producto == id);
            Assert.Equal("ALI-002", guardado.Codigo);
            Assert.Equal(100m, guardado.Precio);
        }

        [Fact]
        public async Task Editar_CodigoDeUnProductoInactivo_AvisaQueEstaInactivoYNoModificaNada()
        {
            Sembrar("Collar", codigo: "ALI-001", activo: false);
            var id = Sembrar("Alimento", codigo: "ALI-002");

            var (controlador, resultado) = await Editar(Formulario("Alimento", p =>
            {
                p.Id_Producto = id;
                p.Codigo = "ALI-001";
            }));

            Assert.Contains("inactivo", AssertErrorEnCodigo(controlador, resultado));
            Assert.Equal("ALI-002", Guardados().Single(p => p.Id_Producto == id).Codigo);
        }

        [Theory]
        [InlineData("ALI-001", "ALI-001")]
        [InlineData(" ALI-001 ", "ALI-001")]
        [InlineData("ali-001", "ali-001")]
        public async Task Editar_ConservandoElPropioCodigo_Guarda(string ingresado, string esperado)
        {
            var id = Sembrar("Alimento", codigo: "ALI-001", precio: 100m);

            var (_, resultado) = await Editar(Formulario("Alimento", p =>
            {
                p.Id_Producto = id;
                p.Codigo = ingresado;
                p.Precio = 555m;
            }));

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal(esperado, guardado.Codigo);
            Assert.Equal(555m, guardado.Precio);
        }

        [Fact]
        public void Base_DosProductosConElMismoCodigo_RechazaElSegundo()
        {
            Sembrar("Collar", codigo: "ALI-001");

            Assert.Throws<DbUpdateException>(() => Sembrar("Alimento", codigo: "ALI-001"));
            Assert.Single(Guardados());
        }

        [Fact]
        public void Base_VariosProductosConCodigoNull_LosAcepta()
        {
            Sembrar("Collar");
            Sembrar("Alimento");

            Assert.Equal(2, Guardados().Count);
        }

        // ---------- Listado y búsqueda ----------

        [Theory]
        [InlineData("XK-9", "Collar")]
        [InlineData("Alimen", "Alimento")]
        [InlineData("Higiene", "Shampoo")]
        public async Task Index_BuscaPorCodigoNombreOCategoriaAunqueHayaCodigosNull(string busqueda, string esperado)
        {
            Sembrar("Alimento", categoria: "Comida");
            Sembrar("Collar", codigo: "XK-900", categoria: "Accesorios");
            Sembrar("Shampoo", categoria: "Higiene");

            var productos = await Listar(busqueda);

            Assert.Equal(esperado, Assert.Single(productos).Nombre);
        }

        [Fact]
        public async Task Index_DevuelveLosCamposNuevos()
        {
            Sembrar("Alimento", codigo: "ALI-001", costo: 150.75m, alicuota: 10.5m, stockMinimo: 4, precio: 299.97m);

            var producto = Assert.Single(await Listar(null));

            AssertCamposNuevos(producto);
        }

        // ---------- Edit GET y Details ----------

        [Fact]
        public async Task EditarGet_DevuelveLosCamposNuevos()
        {
            var id = Sembrar("Alimento", codigo: "ALI-001", costo: 150.75m, alicuota: 10.5m, stockMinimo: 4, precio: 299.97m);

            var resultado = await Controladores.Productos(_base.CrearContexto()).Edit(id);

            AssertCamposNuevos(Modelo(resultado));
        }

        [Fact]
        public async Task Details_DevuelveLosCamposNuevos()
        {
            var id = Sembrar("Alimento", codigo: "ALI-001", costo: 150.75m, alicuota: 10.5m, stockMinimo: 4, precio: 299.97m);

            var resultado = await Controladores.Productos(_base.CrearContexto()).Details(id);

            AssertCamposNuevos(Modelo(resultado));
        }

        [Theory]
        [InlineData("21.00", "21")]
        [InlineData("10.50", "10.5")]
        [InlineData("0.00", "0")]
        public async Task EditarGet_AlicuotaLeidaConEscala_QuedaIgualALaOpcionDelDesplegable(
            string enLaBase, string opcion)
        {
            var id = Sembrar("Alimento");
            using (var contexto = _base.CrearContexto())
            {
                // SQL Server devuelve un decimal(5,2) con dos decimales. SQLite los recorta en una
                // columna numérica, salvo que el texto se guarde como BLOB.
                contexto.Database.ExecuteSqlInterpolated(
                    $"UPDATE Productos SET AlicuotaIVA = CAST({enLaBase} AS BLOB) WHERE Id_Producto = {id}");
            }
            Assert.Equal(enLaBase, Assert.Single(Guardados()).AlicuotaIVA.ToString(CultureInfo.InvariantCulture));

            var resultado = await Controladores.Productos(_base.CrearContexto()).Edit(id);

            Assert.Equal(opcion, Modelo(resultado).AlicuotaIVA.ToString(CultureInfo.InvariantCulture));
        }

        // ---------- Stock inicial ----------

        [Fact]
        public async Task Crear_ConStock_RegistraUnUnicoMovimientoInicial()
        {
            var (_, resultado) = await Crear(Formulario("Alimento", p => p.Stock = 8));

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal(8, guardado.Stock);
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(guardado.Id_Producto, movimiento.Id_Producto);
            Assert.Equal(TipoMovimientoStock.Inicial, movimiento.Tipo);
            Assert.Equal("Stock inicial", movimiento.Motivo);
            Assert.Equal(8, movimiento.Cantidad);
            Assert.Equal(8, movimiento.StockResultante);
        }

        [Fact]
        public async Task Crear_ConStockCero_NoRegistraMovimientos()
        {
            var (_, resultado) = await Crear(Formulario("Alimento", p => p.Stock = 0));

            AssertRedirigeAIndex(resultado);
            Assert.Equal(0, Assert.Single(Guardados()).Stock);
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Crear_FallaElGuardadoDelMovimiento_NoQuedaNadaYVuelveAlFormularioConError()
        {
            var falla = new FallaAlGuardarCuando(FallaAlGuardarCuando.SeAgregaUnMovimiento);
            var controlador = Controladores.Productos(_base.CrearContexto(falla));

            var resultado = await controlador.Create(Formulario("Alimento", p => p.Stock = 8));

            Assert.True(falla.SeEjecuto, "No se llegó a simular la falla al guardar el movimiento.");
            Assert.Equal(8, Modelo(resultado).Stock);
            var error = Assert.Single(controlador.ModelState[""]!.Errors);
            Assert.Contains("Error al crear el producto", error.ErrorMessage);
            Assert.Empty(Guardados());
            Assert.Empty(Movimientos());
        }

        // ---------- El stock no se edita ----------

        [Theory]
        [InlineData(0)]
        [InlineData(999)]
        [InlineData(-5)]
        public async Task Editar_ConOtroStock_LoIgnoraYGuardaLosDemasCampos(int stockRecibido)
        {
            var id = Sembrar("Alimento");

            var (_, resultado) = await Editar(Formulario("Alimento premium", p =>
            {
                p.Id_Producto = id;
                p.Stock = stockRecibido;
                p.Precio = 299.97m;
            }));

            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal(10, guardado.Stock);
            Assert.Equal("Alimento premium", guardado.Nombre);
            Assert.Equal(299.97m, guardado.Precio);
            Assert.Empty(Movimientos());
        }

        [Fact]
        public async Task Editar_ConErrorDeStockEnElModelState_GuardaIgual()
        {
            var id = Sembrar("Alimento");
            var controlador = Controladores.Productos(_base.CrearContexto());
            controlador.ModelState.AddModelError("Stock", "El stock es obligatorio");

            var resultado = await controlador.Edit(id,
                Formulario("Alimento premium", p => p.Id_Producto = id));

            AssertRedirigeAIndex(resultado);
            Assert.Equal("Alimento premium", Assert.Single(Guardados()).Nombre);
        }

        [Fact]
        public async Task Editar_ConNombreRepetido_VuelveAlFormularioConElStockDeLaBase()
        {
            Sembrar("Collar");
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Editar(Formulario("Collar", p =>
            {
                p.Id_Producto = id;
                p.Stock = 999;
            }));

            Assert.Equal(10, Modelo(resultado).Stock);
            Assert.False(controlador.ModelState.IsValid);
        }

        [Fact]
        public async Task Editar_ProductoInexistente_DevuelveNotFound()
        {
            var (_, resultado) = await Editar(Formulario("Alimento", p => p.Id_Producto = 9999));

            Assert.IsType<NotFoundResult>(resultado);
            Assert.Empty(Guardados());
        }

        [Fact]
        public async Task Editar_OtraOperacionCambiaElStockAntesDeGuardar_NoLoPisa()
        {
            var id = Sembrar("Alimento");
            var cambio = new CambioDeStockAntesDeGuardar(id, 3);

            var resultado = await Controladores.Productos(_base.CrearContexto(cambio))
                .Edit(id, Formulario("Alimento premium", p => p.Id_Producto = id));

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.Equal("Alimento premium", guardado.Nombre);
            Assert.Equal(3, guardado.Stock);
        }

        [Fact]
        public async Task Desactivar_OtraOperacionCambiaElStockAntesDeGuardar_NoLoPisa()
        {
            var id = Sembrar("Alimento");
            var cambio = new CambioDeStockAntesDeGuardar(id, 3);

            var resultado = await Controladores.Productos(_base.CrearContexto(cambio)).DeleteConfirmed(id);

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertRedirigeAIndex(resultado);
            var guardado = Assert.Single(Guardados());
            Assert.False(guardado.Activo);
            Assert.Equal(3, guardado.Stock);
        }

        // ---------- Ajustar stock: formulario ----------

        [Fact]
        public async Task AjustarStockGet_MuestraNombreYStockConModoSumarORestar()
        {
            var id = Sembrar("Alimento");

            var resultado = await Controladores.Productos(_base.CrearContexto()).AjustarStock(id);

            var modelo = ModeloAjuste(resultado);
            Assert.Equal(id, modelo.Id_Producto);
            Assert.Equal("Alimento", modelo.Nombre);
            Assert.Equal(10, modelo.StockActual);
            Assert.Equal(ModoAjusteStock.SumarORestar, modelo.Modo);
        }

        [Fact]
        public async Task AjustarStockGet_ProductoInexistente_DevuelveNotFound()
        {
            var resultado = await Controladores.Productos(_base.CrearContexto()).AjustarStock(9999);

            Assert.IsType<NotFoundResult>(resultado);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task AjustarStock_ProductoInexistente_DevuelveNotFound(bool formularioValido)
        {
            var formulario = formularioValido ? Sumar(9999, 5) : new AjusteStockViewModel { Id_Producto = 9999 };

            var (_, resultado) = await Ajustar(formulario);

            Assert.IsType<NotFoundResult>(resultado);
            Assert.Empty(Movimientos());
        }

        // ---------- Ajustar stock: sumar o restar ----------

        [Theory]
        [InlineData(5, 15)]
        [InlineData(-4, 6)]
        [InlineData(-10, 0)]
        [InlineData(int.MaxValue - 10, int.MaxValue)]
        public async Task AjustarStock_SumarORestar_CambiaElStockYRegistraUnAjuste(int cantidad, int stockFinal)
        {
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Ajustar(Sumar(id, cantidad, "Rotura"));

            AssertAjustado(controlador, resultado, id, stockFinal, cantidad, "Rotura");
        }

        [Theory]
        [InlineData(null, "Ingresá la cantidad a sumar o restar.")]
        [InlineData(0, "La cantidad no puede ser 0.")]
        [InlineData(-11, "No se pueden restar 11 unidades: el stock actual es 10.")]
        [InlineData(int.MinValue, "No se pueden restar 2147483648 unidades: el stock actual es 10.")]
        [InlineData(int.MaxValue - 9, "El stock no puede superar 2147483647.")]
        [InlineData(int.MaxValue, "El stock no puede superar 2147483647.")]
        public async Task AjustarStock_CantidadNoPermitida_NoModificaNada(int? cantidad, string mensaje)
        {
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Ajustar(Sumar(id, cantidad));

            AssertRechazado(controlador, resultado, "Cantidad", mensaje);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(null)]
        public async Task AjustarStock_SumarORestarConStockMostradoViejo_SeAplicaSobreElDeLaBase(int? stockMostrado)
        {
            var id = Sembrar("Alimento");
            var formulario = Sumar(id, -4);
            formulario.StockActual = stockMostrado;
            formulario.Contado = -1; // del otro modo: no molesta

            var (controlador, resultado) = await Ajustar(formulario);

            AssertAjustado(controlador, resultado, id, 6, -4, "Merma");
        }

        // ---------- Ajustar stock: inventario ----------

        [Theory]
        [InlineData(0, -10)]
        [InlineData(4, -6)]
        [InlineData(25, 15)]
        public async Task AjustarStock_Inventario_DejaLoContadoYRegistraLaDiferencia(int contado, int diferencia)
        {
            var id = Sembrar("Alimento");
            var formulario = Contar(id, contado, stockMostrado: 10);
            formulario.Cantidad = 0; // del otro modo: no molesta

            var (controlador, resultado) = await Ajustar(formulario);

            AssertAjustado(controlador, resultado, id, contado, diferencia, "Inventario");
        }

        [Fact]
        public async Task AjustarStock_InventarioSinDiferencia_NoRegistraMovimientoYLoAvisa()
        {
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Ajustar(Contar(id, 10, stockMostrado: 10));

            AssertRedirigeAIndex(resultado);
            Assert.Equal(10, Assert.Single(Guardados()).Stock);
            Assert.Empty(Movimientos());
            Assert.Equal("✅ El stock de Alimento coincide con lo contado: 10.",
                controlador.TempData["SuccessMessage"]);
        }

        [Theory]
        [InlineData(null, "Ingresá la cantidad contada (puede ser 0).")]
        [InlineData(-1, "La cantidad contada debe ser 0 o mayor.")]
        [InlineData(int.MinValue, "La cantidad contada debe ser 0 o mayor.")]
        public async Task AjustarStock_ContadoNoPermitido_NoModificaNada(int? contado, string mensaje)
        {
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Ajustar(Contar(id, contado, stockMostrado: 10));

            AssertRechazado(controlador, resultado, "Contado", mensaje);
        }

        [Theory]
        [InlineData(null, 7)]
        [InlineData(8, 7)]
        [InlineData(12, 12)]
        public async Task AjustarStock_InventarioConStockMostradoDistintoDelDeLaBase_AvisaYNoGuarda(
            int? stockMostrado, int contado)
        {
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Ajustar(Contar(id, contado, stockMostrado));

            AssertRechazado(controlador, resultado, "", MensajeStockCambiado(10));
            Assert.Equal(contado, ModeloAjuste(resultado).Contado);
        }

        // ---------- Ajustar stock: modo y motivo ----------

        [Theory]
        [InlineData(null)]
        [InlineData(99)]
        public async Task AjustarStock_ModoAusenteOInvalido_NoModificaNada(int? modo)
        {
            var id = Sembrar("Alimento");
            var formulario = Sumar(id, 5);
            formulario.Modo = (ModoAjusteStock?)modo;
            formulario.Contado = 5;
            formulario.StockActual = 10;

            var (controlador, resultado) = await Ajustar(formulario);

            AssertRechazado(controlador, resultado, "Modo", "Elegí un modo de ajuste válido.");
        }

        [Theory]
        [InlineData("Merma")]
        [InlineData("Rotura")]
        [InlineData("Inventario")]
        [InlineData("Reposición")]
        public async Task AjustarStock_MotivoDeLaLista_SeGuardaTalCualEIgnoraElDetalle(string motivo)
        {
            var id = Sembrar("Alimento");
            var formulario = Sumar(id, 1, motivo);
            formulario.MotivoOtro = new string('x', 500);

            var (controlador, resultado) = await Ajustar(formulario);

            AssertAjustado(controlador, resultado, id, 11, 1, motivo);
        }

        [Theory]
        [InlineData(null, "El motivo es obligatorio.")]
        [InlineData("", "El motivo es obligatorio.")]
        [InlineData("   ", "El motivo es obligatorio.")]
        [InlineData("Robo", "Elegí un motivo de la lista.")]
        [InlineData("merma", "Elegí un motivo de la lista.")]
        [InlineData("Otro: robo", "Elegí un motivo de la lista.")]
        public async Task AjustarStock_MotivoAusenteOFueraDeLaLista_NoModificaNada(string? motivo, string mensaje)
        {
            var id = Sembrar("Alimento");

            var (controlador, resultado) = await Ajustar(Sumar(id, 5, motivo));

            AssertRechazado(controlador, resultado, "Motivo", mensaje);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task AjustarStock_MotivoOtroSinTexto_NoModificaNada(string? detalle)
        {
            var id = Sembrar("Alimento");
            var formulario = Sumar(id, 5, "Otro");
            formulario.MotivoOtro = detalle;

            var (controlador, resultado) = await Ajustar(formulario);

            AssertRechazado(controlador, resultado, "MotivoOtro", "Escribí el motivo.");
        }

        [Fact]
        public async Task AjustarStock_MotivoOtro_SeGuardaRecortadoConElPrefijo()
        {
            var id = Sembrar("Alimento");
            var formulario = Sumar(id, -2, "Otro");
            formulario.MotivoOtro = "  Muestra gratis  ";

            var (controlador, resultado) = await Ajustar(formulario);

            AssertAjustado(controlador, resultado, id, 8, -2, "Otro: Muestra gratis");
        }

        [Fact]
        public async Task AjustarStock_MotivoOtroDe194Caracteres_SeGuardaCon200EnTotal()
        {
            var id = Sembrar("Alimento");
            var texto = new string('a', 194);
            var formulario = Sumar(id, 1, "Otro");
            formulario.MotivoOtro = $"  {texto}  "; // los espacios de los extremos no cuentan

            var (_, resultado) = await Ajustar(formulario);

            AssertRedirigeAIndex(resultado);
            var motivo = Assert.Single(Movimientos()).Motivo!;
            Assert.Equal("Otro: " + texto, motivo);
            Assert.Equal(200, motivo.Length);
        }

        [Fact]
        public async Task AjustarStock_MotivoOtroDe195Caracteres_NoModificaNada()
        {
            var id = Sembrar("Alimento");
            var formulario = Sumar(id, 1, "Otro");
            formulario.MotivoOtro = new string('a', 195);

            var (controlador, resultado) = await Ajustar(formulario);

            AssertRechazado(controlador, resultado, "MotivoOtro", "El motivo no puede superar los 194 caracteres.");
        }

        // ---------- Ajustar stock: cambios de otra operación y fallas ----------

        [Theory]
        [InlineData(3, 25)]
        [InlineData(3, 10)] // sin diferencia contra lo que mostraba la pantalla
        [InlineData(15, 4)]
        public async Task AjustarStock_InventarioYElStockCambiaAntesDeGuardar_NoLoPisa(int stockNuevo, int contado)
        {
            var id = Sembrar("Alimento");
            var cambio = new CambioDeStockAntesDeLaTransaccion(id, stockNuevo);

            var (controlador, resultado) = await Ajustar(Contar(id, contado, stockMostrado: 10), cambio);

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertRechazado(controlador, resultado, "", MensajeStockCambiado(stockNuevo), stockNuevo);
        }

        [Fact]
        public async Task AjustarStock_RestarYElStockBajaAntesDeGuardar_NoDejaNegativo()
        {
            var id = Sembrar("Alimento");
            var cambio = new CambioDeStockAntesDeLaTransaccion(id, 1);

            var (controlador, resultado) = await Ajustar(Sumar(id, -5), cambio);

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertRechazado(controlador, resultado, "Cantidad",
                "No se pueden restar 5 unidades: el stock actual es 1.", stockEnBase: 1);
        }

        [Theory]
        [InlineData(5, 3, 8)]
        [InlineData(-5, 7, 2)]
        public async Task AjustarStock_SumarORestarYElStockCambiaAntesDeGuardar_SeAplicaSobreElNuevo(
            int cantidad, int stockNuevo, int stockFinal)
        {
            var id = Sembrar("Alimento");
            var cambio = new CambioDeStockAntesDeLaTransaccion(id, stockNuevo);

            var (controlador, resultado) = await Ajustar(Sumar(id, cantidad), cambio);

            Assert.True(cambio.SeEjecuto, "No se llegó a simular el cambio de stock.");
            AssertAjustado(controlador, resultado, id, stockFinal, cantidad, "Merma");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AjustarStock_FallaElGuardadoDelMovimiento_NoQuedaNadaAMedias(bool inventario)
        {
            var id = Sembrar("Alimento");
            var falla = new FallaAlGuardarCuando(FallaAlGuardarCuando.SeAgregaUnMovimiento);
            var formulario = inventario ? Contar(id, 4, stockMostrado: 10) : Sumar(id, -6);

            await Assert.ThrowsAsync<FalloSimuladoAlGuardarException>(() => Ajustar(formulario, falla));

            Assert.True(falla.SeEjecuto, "No se llegó a simular la falla al guardar el movimiento.");
            Assert.Equal(10, Assert.Single(Guardados()).Stock);
            Assert.Empty(Movimientos());
        }

        // ---------- Preparación ----------

        private static decimal Decimal(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

        private static ProductoViewModel Formulario(string nombre, Action<ProductoViewModel>? cambios = null)
        {
            var formulario = new ProductoViewModel
            {
                Nombre = nombre,
                Categoria = "General",
                Stock = 10,
                Precio = 100m
            };
            cambios?.Invoke(formulario);
            return formulario;
        }

        private int Sembrar(string nombre, string? codigo = null, string categoria = "General",
            decimal costo = 0m, decimal alicuota = 21m, int stockMinimo = 0, decimal precio = 100m,
            bool activo = true)
        {
            using var contexto = _base.CrearContexto();
            var producto = new Producto
            {
                Nombre = nombre,
                Codigo = codigo,
                Categoria = categoria,
                Stock = 10,
                CostoNeto = costo,
                AlicuotaIVA = alicuota,
                StockMinimo = stockMinimo,
                Precio = precio,
                Activo = activo
            };
            contexto.Productos.Add(producto);
            contexto.SaveChanges();
            return producto.Id_Producto;
        }

        // ---------- Ejecución ----------

        private async Task<(ProductosController, IActionResult)> Crear(ProductoViewModel formulario)
        {
            var controlador = Controladores.Productos(_base.CrearContexto());
            return (controlador, await controlador.Create(formulario));
        }

        private async Task<(ProductosController, IActionResult)> Editar(ProductoViewModel formulario)
        {
            var controlador = Controladores.Productos(_base.CrearContexto());
            return (controlador, await controlador.Edit(formulario.Id_Producto, formulario));
        }

        private static AjusteStockViewModel Sumar(int id, int? cantidad, string? motivo = "Merma") =>
            new() { Id_Producto = id, Modo = ModoAjusteStock.SumarORestar, Cantidad = cantidad, Motivo = motivo };

        private static AjusteStockViewModel Contar(int id, int? contado, int? stockMostrado) =>
            new()
            {
                Id_Producto = id, Modo = ModoAjusteStock.Inventario, Contado = contado,
                StockActual = stockMostrado, Motivo = "Inventario"
            };

        private async Task<(ProductosController, IActionResult)> Ajustar(
            AjusteStockViewModel formulario, params IInterceptor[] interceptores)
        {
            var controlador = Controladores.Productos(_base.CrearContexto(interceptores));
            return (controlador, await controlador.AjustarStock(formulario));
        }

        private async Task<List<ProductoViewModel>> Listar(string? busqueda)
        {
            var resultado = await Controladores.Productos(_base.CrearContexto()).Index(busqueda, null);
            var vista = Assert.IsType<ViewResult>(resultado);
            return Assert.IsType<List<ProductoViewModel>>(vista.Model);
        }

        // ---------- Verificación ----------

        private List<Producto> Guardados()
        {
            using var contexto = _base.CrearContexto();
            return contexto.Productos.ToList();
        }

        private List<MovimientoStock> Movimientos()
        {
            using var contexto = _base.CrearContexto();
            return contexto.MovimientosStock.OrderBy(m => m.Id_MovimientoStock).ToList();
        }

        private static ProductoViewModel Modelo(IActionResult resultado)
        {
            var vista = Assert.IsType<ViewResult>(resultado);
            return Assert.IsType<ProductoViewModel>(vista.Model);
        }

        private static AjusteStockViewModel ModeloAjuste(IActionResult resultado)
        {
            var vista = Assert.IsType<ViewResult>(resultado);
            return Assert.IsType<AjusteStockViewModel>(vista.Model);
        }

        private static string MensajeStockCambiado(int stock) =>
            $"El stock cambió desde que se abrió la pantalla: ahora es {stock}. " +
            "Revisá la cantidad contada y volvé a confirmar.";

        private void AssertAjustado(ProductosController controlador, IActionResult resultado,
            int id, int stockFinal, int cantidad, string motivo)
        {
            AssertRedirigeAIndex(resultado);
            Assert.Equal(stockFinal, Assert.Single(Guardados()).Stock);
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(id, movimiento.Id_Producto);
            Assert.Equal(TipoMovimientoStock.Ajuste, movimiento.Tipo);
            Assert.Equal(cantidad, movimiento.Cantidad);
            Assert.Equal(stockFinal, movimiento.StockResultante);
            Assert.Equal(motivo, movimiento.Motivo);
            Assert.Equal($"✅ Se ajustó el stock de Alimento. Stock actual: {stockFinal}",
                controlador.TempData["SuccessMessage"]);
        }

        // Un único error en ese campo, sin cambios en la base y con el formulario mostrando el stock de la base
        private void AssertRechazado(ProductosController controlador, IActionResult resultado,
            string campo, string mensaje, int stockEnBase = 10)
        {
            var modelo = ModeloAjuste(resultado);
            Assert.Equal("Alimento", modelo.Nombre);
            Assert.Equal(stockEnBase, modelo.StockActual);
            var conError = Assert.Single(controlador.ModelState, e => e.Value!.Errors.Count > 0);
            Assert.Equal(campo, conError.Key);
            Assert.Equal(mensaje, Assert.Single(conError.Value!.Errors).ErrorMessage);
            Assert.Equal(stockEnBase, Assert.Single(Guardados()).Stock);
            Assert.Empty(Movimientos());
            Assert.Null(controlador.TempData["SuccessMessage"]);
        }

        private static void AssertCamposNuevos(ProductoViewModel producto)
        {
            Assert.Equal("ALI-001", producto.Codigo);
            Assert.Equal(150.75m, producto.CostoNeto);
            Assert.Equal(10.5m, producto.AlicuotaIVA);
            Assert.Equal(4, producto.StockMinimo);
            Assert.Equal(299.97m, producto.Precio);
        }

        private static void AssertRedirigeAIndex(IActionResult resultado)
        {
            var redireccion = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal("Index", redireccion.ActionName);
        }

        private static string AssertErrorEnCodigo(ProductosController controlador, IActionResult resultado)
        {
            Assert.IsType<ViewResult>(resultado);
            Assert.False(controlador.ModelState.IsValid);
            return Assert.Single(controlador.ModelState["Codigo"]!.Errors).ErrorMessage;
        }
    }
}
