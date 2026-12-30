using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Ajustar stock a través de la app real: login, permisos, antiforgery, model binding y vistas.
    public sealed class ProductosAjustarStockHttpTests : IDisposable
    {
        private const string Clave = "clave1234";
        private const string Ruta = "/Productos/AjustarStock";

        private readonly FabricaDeAppDePrueba _fabrica = new();

        public void Dispose() => _fabrica.Dispose();

        // ---------- Permisos ----------

        [Fact]
        public async Task SinSesion_GetYPost_MandanAlLoginYNoModificanNada()
        {
            var id = Sembrar("Alimento");
            using var cliente = CrearCliente();

            var get = await cliente.GetAsync($"{Ruta}/{id}");
            var post = await Enviar(cliente, null, Campos(id, ("Cantidad", "5")));

            AssertRedirigeA("/Cuenta/Login", get);
            AssertRedirigeA("/Cuenta/Login", post);
            AssertSinCambios(id);
        }

        [Fact]
        public async Task Empleado_GetYPost_NoAccedeYNoModificaNada()
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Empleado);
            var token = Token(await cliente.GetStringAsync("/Cuenta/CambiarPassword"));

            var get = await cliente.GetAsync($"{Ruta}/{id}");
            var post = await Enviar(cliente, token, Campos(id, ("Cantidad", "5")));

            AssertRedirigeA("/Cuenta/AccesoDenegado", get);
            AssertRedirigeA("/Cuenta/AccesoDenegado", post);
            AssertSinCambios(id);
        }

        [Fact]
        public async Task Administrador_PostSinAntiforgery_SeRechazaYNoModificaNada()
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);

            var respuesta = await Enviar(cliente, null, Campos(id, ("Cantidad", "5")));

            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            AssertSinCambios(id);
        }

        // ---------- Pantalla ----------

        [Fact]
        public async Task Get_MuestraNombreStockYModoSumarORestarElegido()
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);

            var html = await cliente.GetStringAsync($"{Ruta}/{id}");

            var texto = TextoHtml.Normalizar(html);
            Assert.Contains("Producto:</strong> Alimento", texto);
            Assert.Contains("Stock actual:</strong> 10", texto);
            Assert.Equal("10", TextoHtml.Input(html, "StockActual")["value"]);
            Assert.Equal(id.ToString(), TextoHtml.Input(html, "Id_Producto")["value"]);
            var elegido = Assert.Single(TextoHtml.Inputs(html),
                i => i.GetValueOrDefault("name") == "Modo" && i.ContainsKey("checked"));
            Assert.Equal("SumarORestar", elegido["value"]);
        }

        [Fact]
        public async Task Post_Valido_RedirigeAlListadoConElMensajeYElMovimientoQuedaANombreDelUsuario()
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);
            var token = await TokenDeAjuste(cliente, id);

            var respuesta = await Enviar(cliente, token, Campos(id, ("Cantidad", "-10")));

            AssertRedirigeA("/Productos", respuesta);
            var listado = TextoHtml.Normalizar(await cliente.GetStringAsync(respuesta.Headers.Location));
            Assert.Contains("✅ Se ajustó el stock de Alimento. Stock actual: 0", listado);
            Assert.Equal(0, StockDe(id));
            var movimiento = Assert.Single(Movimientos());
            Assert.Equal(TipoMovimientoStock.Ajuste, movimiento.Tipo);
            Assert.Equal(-10, movimiento.Cantidad);
            Assert.Equal("Usuario de prueba", movimiento.UsuarioNombre);
        }

        // ---------- Model binding ----------

        [Theory]
        [InlineData("SumarORestar", "Cantidad", "1.5")]
        [InlineData("SumarORestar", "Cantidad", "1,5")]
        [InlineData("SumarORestar", "Cantidad", "abc")]
        [InlineData("SumarORestar", "Cantidad", "2147483648")]
        [InlineData("Inventario", "Contado", "1.5")]
        [InlineData("Inventario", "Contado", "abc")]
        [InlineData("Inventario", "Contado", "99999999999")]
        public async Task Post_NumeroConDecimalesOIlegible_PideUnEnteroValidoYNoModificaNada(
            string modo, string campo, string valor)
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);
            var token = await TokenDeAjuste(cliente, id);

            var html = await LeerFormulario(await Enviar(cliente, token,
                Campos(id, ("Modo", modo), (campo, valor), ("StockActual", "10"))));

            Assert.Contains("Ingresá un número entero válido.", TextoHtml.Normalizar(html));
            Assert.DoesNotContain("is not valid", TextoHtml.Normalizar(html));
            AssertSinCambios(id);
        }

        [Theory]
        [InlineData("SumarORestar", "Cantidad", "Ingresá la cantidad a sumar o restar.")]
        [InlineData("Inventario", "Contado", "Ingresá la cantidad contada (puede ser 0).")]
        public async Task Post_NumeroVacio_LoPideYNoModificaNada(string modo, string campo, string mensaje)
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);
            var token = await TokenDeAjuste(cliente, id);

            var html = await LeerFormulario(await Enviar(cliente, token,
                Campos(id, ("Modo", modo), (campo, ""), ("StockActual", "10"))));

            Assert.Contains(mensaje, TextoHtml.Normalizar(html));
            AssertSinCambios(id);
        }

        [Theory]
        [InlineData("SumarORestar", "Cantidad", "Contado", "abc", 13)]
        [InlineData("SumarORestar", "Cantidad", "StockActual", "abc", 13)]
        [InlineData("Inventario", "Contado", "Cantidad", "1.5", 3)]
        public async Task Post_DatoIlegibleDelModoNoElegido_NoMolesta(
            string modo, string campo, string otroCampo, string basura, int stockFinal)
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);
            var token = await TokenDeAjuste(cliente, id);
            var campos = Campos(id, ("Modo", modo), (campo, "3"), ("StockActual", "10"));
            campos[otroCampo] = basura;

            var respuesta = await Enviar(cliente, token, campos);

            AssertRedirigeA("/Productos", respuesta);
            Assert.Equal(stockFinal, StockDe(id));
            Assert.Single(Movimientos());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("5")]
        [InlineData("Otro")]
        public async Task Post_ModoAusenteOInvalido_SeRechaza(string? modo)
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);
            var token = await TokenDeAjuste(cliente, id);
            var campos = Campos(id, ("Cantidad", "5"), ("Contado", "5"), ("StockActual", "10"));
            if (modo == null) campos.Remove("Modo");
            else campos["Modo"] = modo;

            var html = await LeerFormulario(await Enviar(cliente, token, campos));

            Assert.Contains("Elegí un modo de ajuste válido.", TextoHtml.Normalizar(html));
            AssertSinCambios(id);
        }

        // ---------- Stock que cambió mientras se contaba ----------

        [Theory]
        [InlineData("10")]
        [InlineData("abc")]
        [InlineData(null)]
        public async Task Post_InventarioConStockViejo_AvisaTraeElStockNuevoYElSegundoEnvioFunciona(
            string? stockMostrado)
        {
            var id = Sembrar("Alimento");
            using var cliente = await IniciarSesion(Roles.Administrador);
            var token = await TokenDeAjuste(cliente, id);
            CambiarStock(id, 7);
            var campos = Campos(id, ("Modo", "Inventario"), ("Contado", "12"));
            if (stockMostrado != null) campos["StockActual"] = stockMostrado;

            var html = await LeerFormulario(await Enviar(cliente, token, campos));

            Assert.Contains("El stock cambió desde que se abrió la pantalla: ahora es 7.",
                TextoHtml.Normalizar(html));
            var oculto = TextoHtml.Input(html, "StockActual")["value"];
            Assert.Equal("7", oculto);
            Assert.Equal(7, StockDe(id));
            Assert.Empty(Movimientos());

            campos["StockActual"] = oculto;
            var segundo = await Enviar(cliente, Token(html), campos);

            AssertRedirigeA("/Productos", segundo);
            Assert.Equal(12, StockDe(id));
            Assert.Equal(5, Assert.Single(Movimientos()).Cantidad);
        }

        // ---------- Listado ----------

        [Theory]
        [InlineData(Roles.Administrador, true)]
        [InlineData(Roles.Empleado, false)]
        public async Task Index_AjustarStockSoloParaAdministradorYEnProductosActivos(string rol, bool loVe)
        {
            var activo = Sembrar("Alimento");
            var inactivo = Sembrar("Collar", activo: false);
            using var cliente = await IniciarSesion(rol);

            var html = await cliente.GetStringAsync("/Productos?estado=todos");

            Assert.Contains("Collar", html);
            var enlaces = Regex.Matches(html, "<a\\b[^>]*href=\"/Productos/AjustarStock/(\\d+)\"[^>]*>([^<]*)</a>")
                .Select(m => (Id: int.Parse(m.Groups[1].Value), Texto: m.Groups[2].Value))
                .ToList();
            if (loVe)
            {
                Assert.Equal((activo, "Ajustar stock"), Assert.Single(enlaces));
                Assert.DoesNotContain(enlaces, e => e.Id == inactivo);
            }
            else
            {
                Assert.Empty(enlaces);
                Assert.DoesNotContain("Ajustar stock", html);
            }
        }

        // ---------- Preparación ----------

        private HttpClient CrearCliente() =>
            _fabrica.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        private async Task<HttpClient> IniciarSesion(string rol)
        {
            var cliente = CrearCliente();
            using (var alcance = _fabrica.Services.CreateScope())
            {
                var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
                var usuario = new Usuario { UserName = "prueba", NombreCompleto = "Usuario de prueba" };
                Assert.True((await usuarios.CreateAsync(usuario, Clave)).Succeeded);
                Assert.True((await usuarios.AddToRoleAsync(usuario, rol)).Succeeded);
            }

            var token = Token(await cliente.GetStringAsync("/Cuenta/Login"));
            var respuesta = await cliente.PostAsync("/Cuenta/Login", new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["UserName"] = "prueba",
                    ["Password"] = Clave,
                    ["__RequestVerificationToken"] = token
                }));
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            return cliente;
        }

        // Un formulario válido de "Sumar o restar", pisado con los campos indicados
        private static Dictionary<string, string> Campos(int id, params (string Campo, string Valor)[] cambios)
        {
            var campos = new Dictionary<string, string>
            {
                ["Id_Producto"] = id.ToString(),
                ["Modo"] = "SumarORestar",
                ["Motivo"] = "Merma"
            };
            foreach (var (campo, valor) in cambios)
            {
                campos[campo] = valor;
            }
            return campos;
        }

        private static Task<HttpResponseMessage> Enviar(
            HttpClient cliente, string? token, Dictionary<string, string> campos)
        {
            var envio = new Dictionary<string, string>(campos);
            if (token != null) envio["__RequestVerificationToken"] = token;
            return cliente.PostAsync(Ruta, new FormUrlEncodedContent(envio));
        }

        private static async Task<string> TokenDeAjuste(HttpClient cliente, int id) =>
            Token(await cliente.GetStringAsync($"{Ruta}/{id}"));

        // La página puede tener otros formularios con el mismo token (cerrar sesión)
        private static string Token(string html) =>
            TextoHtml.Inputs(html)
                .First(i => i.GetValueOrDefault("name") == "__RequestVerificationToken")["value"];

        private int Sembrar(string nombre, bool activo = true)
        {
            using var alcance = _fabrica.Services.CreateScope();
            var contexto = alcance.ServiceProvider.GetRequiredService<VeterinariaContext>();
            var producto = new Producto
            {
                Nombre = nombre, Categoria = "General", Stock = 10, Precio = 100m, Activo = activo
            };
            contexto.Productos.Add(producto);
            contexto.SaveChanges();
            return producto.Id_Producto;
        }

        private void CambiarStock(int id, int stock)
        {
            using var alcance = _fabrica.Services.CreateScope();
            var contexto = alcance.ServiceProvider.GetRequiredService<VeterinariaContext>();
            contexto.Productos.Find(id)!.Stock = stock;
            contexto.SaveChanges();
        }

        // ---------- Verificación ----------

        private int StockDe(int id)
        {
            using var alcance = _fabrica.Services.CreateScope();
            return alcance.ServiceProvider.GetRequiredService<VeterinariaContext>().Productos.Find(id)!.Stock;
        }

        private List<MovimientoStock> Movimientos()
        {
            using var alcance = _fabrica.Services.CreateScope();
            return alcance.ServiceProvider.GetRequiredService<VeterinariaContext>().MovimientosStock.ToList();
        }

        private void AssertSinCambios(int id)
        {
            Assert.Equal(10, StockDe(id));
            Assert.Empty(Movimientos());
        }

        // El POST rechazado vuelve a mostrar el formulario
        private static async Task<string> LeerFormulario(HttpResponseMessage respuesta)
        {
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var html = await respuesta.Content.ReadAsStringAsync();
            Assert.Contains("id=\"ajusteForm\"", html);
            return html;
        }

        private static void AssertRedirigeA(string ruta, HttpResponseMessage respuesta)
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var destino = new Uri(new Uri("https://localhost"), respuesta.Headers.Location!);
            Assert.Equal(ruta, destino.AbsolutePath);
        }
    }
}
