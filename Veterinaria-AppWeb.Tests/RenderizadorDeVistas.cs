using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Veterinaria_AppWeb.Controllers;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Tests
{
    // Renderiza una vista compilada de la app, sin levantar el servidor ni tocar la base.
    // Usa la cultura de la app, un usuario administrador y los metadatos reales de MVC
    // (los necesitan DisplayFor y la validación del navegador).
    public static class RenderizadorDeVistas
    {
        public static async Task<string> RenderizarAsync<TModelo>(string ruta, TModelo modelo,
            Action<ViewDataDictionary>? configurar = null, string prefijo = "")
        {
            var builder = WebApplication.CreateBuilder();
            var mvc = builder.Services.AddControllersWithViews();
            var app = typeof(ProductosController).Assembly;
            foreach (var parte in ApplicationPartFactory.GetApplicationPartFactory(app).GetApplicationParts(app))
            {
                mvc.PartManager.ApplicationParts.Add(parte);
            }
            // Sin servidor no hay rutas: los enlaces de la vista quedan apuntando a "/"
            builder.Services.AddSingleton<IUrlHelperFactory, FabricaDeUrlsDePrueba>();
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

            await using var aplicacion = builder.Build();
            using var alcance = aplicacion.Services.CreateScope();
            var servicios = alcance.ServiceProvider;

            var vista = servicios.GetRequiredService<IRazorViewEngine>().GetView(null, ruta, isMainPage: false);
            Assert.True(vista.Success, $"No se encontró la vista {ruta}");

            var http = new DefaultHttpContext
            {
                RequestServices = servicios,
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.Name, "admin"), new Claim(ClaimTypes.Role, Roles.Administrador) },
                    "Prueba"))
            };
            // La carpeta de la vista hace de controlador, para que encuentre sus parciales
            var rutas = new RouteData();
            rutas.Values["controller"] = ruta.Split('/')[^2];
            var accion = new ActionContext(http, rutas, new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
            var datos = new ViewDataDictionary<TModelo>(
                servicios.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary())
            {
                Model = modelo
            };
            datos.TemplateInfo.HtmlFieldPrefix = prefijo;
            configurar?.Invoke(datos);
            using var salida = new StringWriter();
            var contexto = new ViewContext(accion, vista.View, datos,
                new TempDataDictionary(http, servicios.GetRequiredService<ITempDataProvider>()),
                salida, servicios.GetRequiredService<IOptions<MvcViewOptions>>().Value.HtmlHelperOptions);

            // La misma cultura que fija Program.cs
            using (new CulturaDePrueba())
            {
                await vista.View.RenderAsync(contexto);
            }
            return salida.ToString();
        }

        // Valores de las opciones marcadas como seleccionadas en el HTML
        public static List<string> OpcionesSeleccionadas(string html) =>
            Regex.Matches(html, "<option[^>]*>")
                .Select(m => m.Value)
                .Where(o => o.Contains("selected"))
                .Select(o => Regex.Match(o, "value=\"([^\"]*)\"").Groups[1].Value)
                .ToList();

        private sealed class FabricaDeUrlsDePrueba : IUrlHelperFactory
        {
            public IUrlHelper GetUrlHelper(ActionContext context) => new UrlsDePrueba(context);
        }

        private sealed class UrlsDePrueba(ActionContext contexto) : IUrlHelper
        {
            public ActionContext ActionContext => contexto;
            public string? Action(UrlActionContext actionContext) => "/";
            public string? Content(string? contentPath) => contentPath;
            public bool IsLocalUrl(string? url) => true;
            public string? Link(string? routeName, object? values) => "/";
            public string? RouteUrl(UrlRouteContext routeContext) => "/";
        }
    }
}
