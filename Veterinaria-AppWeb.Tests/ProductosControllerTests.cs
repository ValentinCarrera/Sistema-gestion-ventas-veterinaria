using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
            var vistaCrear = Assert.IsType<ViewResult>(new ProductosController(_base.CrearContexto()).Create());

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

            var resultado = await new ProductosController(_base.CrearContexto()).Edit(id);

            AssertCamposNuevos(Modelo(resultado));
        }

        [Fact]
        public async Task Details_DevuelveLosCamposNuevos()
        {
            var id = Sembrar("Alimento", codigo: "ALI-001", costo: 150.75m, alicuota: 10.5m, stockMinimo: 4, precio: 299.97m);

            var resultado = await new ProductosController(_base.CrearContexto()).Details(id);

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

            var resultado = await new ProductosController(_base.CrearContexto()).Edit(id);

            Assert.Equal(opcion, Modelo(resultado).AlicuotaIVA.ToString(CultureInfo.InvariantCulture));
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
            var controlador = new ProductosController(_base.CrearContexto());
            return (controlador, await controlador.Create(formulario));
        }

        private async Task<(ProductosController, IActionResult)> Editar(ProductoViewModel formulario)
        {
            var controlador = new ProductosController(_base.CrearContexto());
            return (controlador, await controlador.Edit(formulario.Id_Producto, formulario));
        }

        private async Task<List<ProductoViewModel>> Listar(string? busqueda)
        {
            var resultado = await new ProductosController(_base.CrearContexto()).Index(busqueda, null);
            var vista = Assert.IsType<ViewResult>(resultado);
            return Assert.IsType<List<ProductoViewModel>>(vista.Model);
        }

        // ---------- Verificación ----------

        private List<Producto> Guardados()
        {
            using var contexto = _base.CrearContexto();
            return contexto.Productos.ToList();
        }

        private static ProductoViewModel Modelo(IActionResult resultado)
        {
            var vista = Assert.IsType<ViewResult>(resultado);
            return Assert.IsType<ProductoViewModel>(vista.Model);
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
