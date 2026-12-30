using System.Net;
using System.Text.RegularExpressions;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Productos/Movimientos a través de la app real: permisos, model binding, consulta y vista.
    // El motivo identifica a cada movimiento sembrado.
    public sealed class ProductosMovimientosHttpTests : IDisposable
    {
        private const string SinMovimientos = "Este producto todavía no tiene movimientos.";
        private const string SinResultados = "No hay movimientos para los filtros elegidos.";

        private static readonly DateTime Base = new(2026, 3, 10, 12, 0, 0);

        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        // ---------- Permisos y producto ----------

        [Fact]
        public async Task SinSesion_MandaAlLogin()
        {
            var id = Producto();
            using var cliente = _fabrica.CrearCliente();

            var respuesta = await cliente.GetAsync($"/Productos/Movimientos/{id}");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Cuenta/Login", respuesta.Headers.Location!.AbsolutePath);
        }

        [Theory]
        [InlineData(Roles.Administrador)]
        [InlineData(Roles.Empleado)]
        public async Task AmbosRoles_VenElHistorialYNoVenElCosto(string rol)
        {
            var id = Producto(costo: 4321.98m);
            Movimiento(id, "carga");
            using var cliente = await _fabrica.IniciarSesion(rol);

            var html = await Pagina(cliente, id);

            Assert.Equal(new[] { "carga" }, Motivos(html));
            var texto = TextoHtml.Normalizar(html);
            Assert.DoesNotContain("4321", texto);
            Assert.DoesNotContain("4.321", texto);
            Assert.DoesNotContain("Costo", texto);
        }

        [Theory]
        [InlineData("/Productos/Movimientos/999")]
        [InlineData("/Productos/Movimientos/0")]
        [InlineData("/Productos/Movimientos/abc")]
        [InlineData("/Productos/Movimientos")]
        public async Task ProductoInexistente_Devuelve404(string ruta)
        {
            Producto();
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        }

        [Fact]
        public async Task ProductoInactivo_MuestraSuHistorialYLaInsigniaInactivo()
        {
            var id = Producto(activo: false);
            Movimiento(id, "carga");
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id);

            Assert.Equal(new[] { "carga" }, Motivos(html));
            Assert.Contains(">Inactivo</span>", html);
        }

        // ---------- Contenido ----------

        [Fact]
        public async Task Encabezado_MuestraElStockActualYElStockMinimoDelProducto()
        {
            var id = _fabrica.Guardar(new Producto
            {
                Nombre = "Alimento", Categoria = "General", Stock = 37, StockMinimo = 12, Precio = 100m
            });
            // El historial dice otro stock: el encabezado muestra el del producto
            Movimiento(id, "carga", cantidad: 3, resultante: 5);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var texto = TextoHtml.Normalizar(await Pagina(cliente, id));

            Assert.Equal("37", Regex.Match(texto, @"Stock actual:</strong> ?(-?\d+)").Groups[1].Value);
            Assert.Equal("12", Regex.Match(texto, @"Stock mínimo:</strong> ?(-?\d+)").Groups[1].Value);
        }

        [Fact]
        public async Task Fila_MuestraFechaTipoCantidadStockMotivoReferenciaYUsuario()
        {
            var id = Producto();
            Movimiento(id, "Rotura <b>", new DateTime(2026, 2, 3, 14, 5, 59), TipoMovimientoStock.Ajuste,
                cantidad: -3, resultante: 7);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var fila = Assert.Single(Filas(await Pagina(cliente, id)));

            Assert.Equal(
                new[] { "03/02/2026 14:05", "Ajuste", "-3", "7", "Rotura <b>", "—", "Ana Pérez" },
                fila);
        }

        [Theory]
        [InlineData(TipoMovimientoStock.Inicial, 5, "Inicial", "+5")]
        [InlineData(TipoMovimientoStock.Compra, 5, "Compra", "+5")]
        [InlineData(TipoMovimientoStock.Venta, -3, "Venta", "-3")]
        [InlineData(TipoMovimientoStock.Ajuste, -3, "Ajuste", "-3")]
        [InlineData(TipoMovimientoStock.AnulacionVenta, 5, "Anulación de venta", "+5")]
        [InlineData(TipoMovimientoStock.AnulacionCompra, -3, "Anulación de compra", "-3")]
        public async Task Fila_TipoEnEspanolYCantidadConSigno(
            TipoMovimientoStock tipo, int cantidad, string texto, string conSigno)
        {
            var id = Producto();
            Movimiento(id, "m", tipo: tipo, cantidad: cantidad);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var fila = Assert.Single(Filas(await Pagina(cliente, id)));

            Assert.Equal(texto, fila[1]);
            Assert.Equal(conSigno, fila[2]);
        }

        [Fact]
        public async Task SoloDelProducto_OrdenadosPorFechaDescendenteYAIgualFechaPorId()
        {
            var id = Producto();
            var otro = Producto("Collar");
            Movimiento(id, "medio", Base);
            Movimiento(id, "viejo", Base.AddDays(-1));
            Movimiento(otro, "ajeno", Base.AddDays(5));
            Movimiento(id, "empate primero", Base.AddDays(1));
            Movimiento(id, "empate segundo", Base.AddDays(1));
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id);

            Assert.Equal(new[] { "empate segundo", "empate primero", "medio", "viejo" }, Motivos(html));
        }

        // ---------- Referencias ----------

        [Fact]
        public async Task Referencia_VentaExistenteEliminadaSinReferenciaYDeOtroTipo()
        {
            var id = Producto();
            var venta = new Venta { FormaDePago = "Efectivo", MontoTotal = 100m };
            _fabrica.EnBase(c =>
            {
                c.Ventas.Add(venta);
                c.SaveChanges();
            });
            var v = venta.Id_venta;
            Movimiento(id, "existe", Base.AddMinutes(4), referenciaTipo: "Venta", referenciaId: v);
            Movimiento(id, "eliminada", Base.AddMinutes(3), referenciaTipo: "Venta", referenciaId: 9999);
            Movimiento(id, "sin", Base.AddMinutes(2));
            Movimiento(id, "otra", Base.AddMinutes(1), referenciaTipo: "Compra", referenciaId: v);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id);

            Assert.Equal(
                new[] { $"Venta #{v}", "Venta #9999 (eliminada)", "—", $"Compra #{v}" },
                Filas(html).Select(f => f[5]));
            var enlace = Assert.Single(Regex.Matches(html, "<a\\b[^>]*href=\"(/Ventas/Details/[^\"]*)\""));
            Assert.Equal($"/Ventas/Details/{v}", enlace.Groups[1].Value);
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(enlace.Groups[1].Value)).StatusCode);
        }

        [Fact]
        public async Task Referencia_ConTipoYSinNumero_MuestraSoloElTipoSinEnlace()
        {
            var id = Producto();
            Movimiento(id, "venta", Base.AddMinutes(1), referenciaTipo: "Venta");
            Movimiento(id, "compra", Base, referenciaTipo: "Compra");
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id);

            // La celda completa: sin "#" ni "(eliminada)"
            Assert.Equal(new[] { "Venta", "Compra" }, Filas(html).Select(f => f[5]));
            Assert.DoesNotContain("/Ventas/Details", html);
        }

        [Fact]
        public async Task DePuntaAPunta_VenderYEliminarLaVenta_AmbosMovimientosQuedanComoVentaEliminada()
        {
            var id = Producto(stock: 10);
            using var cliente = await _fabrica.IniciarSesion(Roles.Administrador);

            var alta = await Enviar(cliente, "/Ventas/Create", "/Ventas/Create", new()
            {
                ["FormaDePago"] = "Efectivo",
                ["Detalles[0].Id_producto"] = id.ToString(),
                ["Detalles[0].Cantidad"] = "3",
                ["Detalles[0].PrecioUnitario"] = "100"
            });
            Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
            var venta = 0;
            _fabrica.EnBase(c => venta = c.Ventas.Single().Id_venta);

            var conVenta = await Pagina(cliente, id);
            Assert.Equal(new[] { "Venta", "-3", "7" }, Filas(conVenta).Single().Skip(1).Take(3));
            Assert.Contains($"href=\"/Ventas/Details/{venta}\"", conVenta);

            var baja = await Enviar(cliente, $"/Ventas/Delete/{venta}", $"/Ventas/Delete/{venta}", new());
            Assert.Equal(HttpStatusCode.Redirect, baja.StatusCode);

            var html = await Pagina(cliente, id);
            var filas = Filas(html);
            Assert.Equal(new[] { "Anulación de venta", "+3", "10" }, filas[0].Skip(1).Take(3));
            Assert.Equal(new[] { "Venta", "-3", "7" }, filas[1].Skip(1).Take(3));
            Assert.All(filas, f => Assert.Equal($"Venta #{venta} (eliminada)", f[5]));
            Assert.All(filas, f => Assert.Equal("Usuario de prueba", f[6]));
            Assert.DoesNotContain("/Ventas/Details/", html);
        }

        // ---------- Filtros ----------

        [Theory]
        [InlineData("tipo=Compra", "despues,fin,compra ini,antes")]
        [InlineData("tipo=4", "despues,fin,compra ini,antes")]
        [InlineData("desde=2026-03-10", "despues,fin,venta,compra ini")]
        [InlineData("hasta=2026-03-10", "fin,venta,compra ini,antes")]
        [InlineData("desde=2026-03-10&hasta=2026-03-10", "fin,venta,compra ini")]
        [InlineData("tipo=Compra&desde=2026-03-10", "despues,fin,compra ini")]
        [InlineData("tipo=Compra&hasta=2026-03-10", "fin,compra ini,antes")]
        [InlineData("tipo=Venta&desde=2026-03-10&hasta=2026-03-10", "venta")]
        [InlineData("hasta=9999-12-31", "despues,fin,venta,compra ini,antes")]
        [InlineData("desde=0001-01-01&hasta=9999-12-31", "despues,fin,venta,compra ini,antes")]
        // La hora recibida se descarta: se filtra por día completo
        [InlineData("desde=2026-03-10T18:00:00&hasta=2026-03-10T01:00:00", "fin,venta,compra ini")]
        // Un filtro inválido se ignora
        [InlineData("tipo=99", "despues,fin,venta,compra ini,antes")]
        [InlineData("tipo=-1", "despues,fin,venta,compra ini,antes")]
        [InlineData("tipo=abc", "despues,fin,venta,compra ini,antes")]
        [InlineData("desde=abc&hasta=2026-13-45", "despues,fin,venta,compra ini,antes")]
        [InlineData("desde=10000-01-01", "despues,fin,venta,compra ini,antes")]
        [InlineData("tipo=&desde=&hasta=", "despues,fin,venta,compra ini,antes")]
        [InlineData("tipo=abc&desde=2026-03-11", "despues")]
        public async Task Filtros_SolosYCombinados(string consulta, string esperados)
        {
            var id = Producto();
            var dia = new DateTime(2026, 3, 10);
            Movimiento(id, "antes", dia.AddTicks(-1), TipoMovimientoStock.Compra);
            Movimiento(id, "compra ini", dia, TipoMovimientoStock.Compra);
            Movimiento(id, "venta", dia.AddHours(12), TipoMovimientoStock.Venta, cantidad: -1);
            Movimiento(id, "fin", new DateTime(2026, 3, 10, 23, 59, 59), TipoMovimientoStock.Compra);
            Movimiento(id, "despues", dia.AddDays(1), TipoMovimientoStock.Compra);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id, consulta);

            Assert.Equal(esperados.Split(','), Motivos(html));
        }

        [Fact]
        public async Task Filtros_QuedanCargadosEnElFormulario()
        {
            var id = Producto();
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id, "tipo=AnulacionVenta&desde=2026-03-01&hasta=2026-03-31");

            Assert.Equal("2026-03-01", TextoHtml.Input(html, "desde")["value"]);
            Assert.Equal("2026-03-31", TextoHtml.Input(html, "hasta")["value"]);
            var elegida = Assert.Single(Regex.Matches(html, "<option\\b[^>]*selected[^>]*>"));
            Assert.Contains("value=\"AnulacionVenta\"", elegida.Value);
        }

        [Theory]
        [InlineData("", SinMovimientos)]
        [InlineData("tipo=99&desde=abc", SinMovimientos)]
        [InlineData("tipo=&desde=&hasta=", SinMovimientos)]
        [InlineData("tipo=Compra", SinResultados)]
        [InlineData("desde=2026-01-01", SinResultados)]
        [InlineData("hasta=2026-01-01", SinResultados)]
        public async Task SinFilas_ElMensajeDistingueSiHayFiltros(string consulta, string mensaje)
        {
            var id = Producto();
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var texto = TextoHtml.Normalizar(await Pagina(cliente, id, consulta));

            Assert.Contains(mensaje, texto);
            Assert.DoesNotContain(mensaje == SinMovimientos ? SinResultados : SinMovimientos, texto);
        }

        [Fact]
        public async Task DesdePosteriorAHasta_NoMuestraNada()
        {
            var id = Producto();
            Movimiento(id, "carga", Base);
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id, "desde=2026-03-11&hasta=2026-03-09");

            Assert.Contains(SinResultados, TextoHtml.Normalizar(html));
            Assert.Empty(Motivos(html));
        }

        // ---------- Paginación ----------

        [Theory]
        [InlineData(0, new[] { 0 })]
        [InlineData(25, new[] { 25 })]
        [InlineData(26, new[] { 25, 1 })]
        [InlineData(51, new[] { 25, 25, 1 })]
        public async Task Paginas_De25SinRepetidosNiFaltantes(int cantidad, int[] porPagina)
        {
            var id = Producto();
            // De a tres con la misma fecha, para que el corte de página caiga en un empate
            Sembrar(id, cantidad, i => Base.AddMinutes((i - 1) / 3));
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var vistos = new List<string>();
            for (var pagina = 1; pagina <= porPagina.Length; pagina++)
            {
                var html = await Pagina(cliente, id, $"pagina={pagina}");
                var motivos = Motivos(html);
                Assert.Equal(porPagina[pagina - 1], motivos.Count);
                vistos.AddRange(motivos);

                var texto = TextoHtml.Normalizar(html);
                if (porPagina.Length == 1)
                {
                    Assert.DoesNotContain("Páginas de movimientos", texto);
                }
                else
                {
                    Assert.Contains($"Página {pagina} de {porPagina.Length} ({cantidad} movimientos)", texto);
                    Assert.Equal(pagina > 1, Enlace(html, "Anterior") != null);
                    Assert.Equal(pagina < porPagina.Length, Enlace(html, "Siguiente") != null);
                }
            }

            // Del último sembrado al primero
            Assert.Equal(Enumerable.Range(1, cantidad).Reverse().Select(i => $"n{i}"), vistos);
        }

        [Theory]
        [InlineData("", 1)]
        [InlineData("pagina=0", 1)]
        [InlineData("pagina=-5", 1)]
        [InlineData("pagina=-2147483648", 1)]
        [InlineData("pagina=abc", 1)]
        [InlineData("pagina=4", 3)]
        [InlineData("pagina=2147483647", 3)]
        public async Task PaginaFueraDeRango_VaALaPrimeraOALaUltima(string consulta, int esperada)
        {
            var id = Producto();
            Sembrar(id, 51, i => Base.AddMinutes(i));
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var html = await Pagina(cliente, id, consulta);

            Assert.Contains($"Página {esperada} de 3 (51 movimientos)", TextoHtml.Normalizar(html));
            Assert.Equal(esperada == 1 ? "n51" : "n1", Motivos(html)[0]);
        }

        [Fact]
        public async Task EnlacesDePaginacion_ConservanLosFiltros()
        {
            var id = Producto();
            Sembrar(id, 30, i => Base.AddMinutes(i));
            // Los que los filtros dejan afuera
            Movimiento(id, "otro tipo", Base, TipoMovimientoStock.Venta, cantidad: -1);
            Movimiento(id, "antes", Base.AddDays(-30));
            Movimiento(id, "despues", Base.AddDays(30));
            using var cliente = await _fabrica.IniciarSesion(Roles.Empleado);

            var primera = await Pagina(cliente, id, "tipo=Compra&desde=2026-03-10&hasta=2026-03-10");
            var siguiente = Enlace(primera, "Siguiente");
            Assert.NotNull(siguiente);
            var segunda = await cliente.GetStringAsync(siguiente);
            var anterior = Enlace(segunda, "Anterior");
            Assert.NotNull(anterior);
            var vuelta = await cliente.GetStringAsync(anterior);

            foreach (var parte in new[] { "tipo=Compra", "desde=2026-03-10", "hasta=2026-03-10" })
            {
                Assert.Contains(parte, siguiente);
                Assert.Contains(parte, anterior);
            }
            Assert.Contains("Página 2 de 2 (30 movimientos)", TextoHtml.Normalizar(segunda));
            Assert.Equal(new[] { "n5", "n4", "n3", "n2", "n1" }, Motivos(segunda));
            Assert.Equal(Motivos(primera), Motivos(vuelta));
        }

        // ---------- Preparación ----------

        private int Producto(string nombre = "Alimento", bool activo = true, int stock = 10, decimal costo = 0m) =>
            _fabrica.Guardar(new Producto
            {
                Nombre = nombre, Categoria = "General", Stock = stock, Precio = 100m,
                CostoNeto = costo, Activo = activo
            });

        private void Movimiento(int idProducto, string motivo, DateTime? fecha = null,
            TipoMovimientoStock tipo = TipoMovimientoStock.Compra, int cantidad = 1, int resultante = 1,
            string? referenciaTipo = null, int? referenciaId = null)
        {
            _fabrica.EnBase(c =>
            {
                c.MovimientosStock.Add(new MovimientoStock
                {
                    Id_Producto = idProducto, Motivo = motivo, Fecha = fecha ?? Base, Tipo = tipo,
                    Cantidad = cantidad, StockResultante = resultante,
                    ReferenciaTipo = referenciaTipo, ReferenciaId = referenciaId,
                    UsuarioNombre = "Ana Pérez"
                });
                c.SaveChanges();
            });
        }

        // Motivos "n1" a "nN", guardados de a uno para que los Id sigan ese orden
        private void Sembrar(int idProducto, int cantidad, Func<int, DateTime> fecha)
        {
            for (var i = 1; i <= cantidad; i++)
            {
                Movimiento(idProducto, $"n{i}", fecha(i));
            }
        }

        private static async Task<HttpResponseMessage> Enviar(
            HttpClient cliente, string formulario, string destino, Dictionary<string, string> campos)
        {
            campos["__RequestVerificationToken"] = SesionDePrueba.Token(await cliente.GetStringAsync(formulario));
            return await cliente.PostAsync(destino, new FormUrlEncodedContent(campos));
        }

        // ---------- Lectura de la página ----------

        private static async Task<string> Pagina(HttpClient cliente, int id, string consulta = "")
        {
            var respuesta = await cliente.GetAsync($"/Productos/Movimientos/{id}?{consulta}");
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            return await respuesta.Content.ReadAsStringAsync();
        }

        // Celdas de cada movimiento, sin etiquetas. La fila del mensaje tiene una sola y se descarta.
        private static List<string[]> Filas(string html) =>
            Regex.Matches(Regex.Match(html, "<tbody>(.*?)</tbody>", RegexOptions.Singleline).Groups[1].Value,
                    "<tr>(.*?)</tr>", RegexOptions.Singleline)
                .Select(fila => Regex.Matches(fila.Groups[1].Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
                    .Select(celda => TextoHtml.Normalizar(
                        Regex.Replace(celda.Groups[1].Value, "<[^>]+>", "")).Trim())
                    .ToArray())
                .Where(celdas => celdas.Length == 7)
                .ToList();

        private static List<string> Motivos(string html) => Filas(html).Select(f => f[4]).ToList();

        private static string? Enlace(string html, string texto)
        {
            var enlace = Regex.Match(html, $"<a\\b[^>]*href=\"([^\"]*)\"[^>]*>{texto}</a>");
            return enlace.Success ? WebUtility.HtmlDecode(enlace.Groups[1].Value) : null;
        }
    }
}
