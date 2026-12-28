using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Veterinaria_AppWeb.Controllers;

namespace Veterinaria_AppWeb.Tests
{
    // Renderiza una vista compilada de la app, sin levantar el servidor ni tocar la base.
    public static class RenderizadorDeVistas
    {
        public static async Task<string> RenderizarAsync<TModelo>(string ruta, TModelo modelo)
        {
            var builder = WebApplication.CreateBuilder();
            var mvc = builder.Services.AddControllersWithViews();
            var app = typeof(ProductosController).Assembly;
            foreach (var parte in ApplicationPartFactory.GetApplicationPartFactory(app).GetApplicationParts(app))
            {
                mvc.PartManager.ApplicationParts.Add(parte);
            }

            await using var aplicacion = builder.Build();
            using var alcance = aplicacion.Services.CreateScope();
            var servicios = alcance.ServiceProvider;

            var vista = servicios.GetRequiredService<IRazorViewEngine>().GetView(null, ruta, isMainPage: false);
            Assert.True(vista.Success, $"No se encontró la vista {ruta}");

            var http = new DefaultHttpContext { RequestServices = servicios };
            var accion = new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
            var datos = new ViewDataDictionary<TModelo>(new EmptyModelMetadataProvider(), new ModelStateDictionary())
            {
                Model = modelo
            };
            using var salida = new StringWriter();
            var contexto = new ViewContext(accion, vista.View, datos,
                new TempDataDictionary(http, servicios.GetRequiredService<ITempDataProvider>()),
                salida, new HtmlHelperOptions());

            // La misma cultura que fija Program.cs: es-AR con punto decimal
            var anterior = CultureInfo.CurrentCulture;
            var cultura = new CultureInfo("es-AR");
            cultura.NumberFormat.NumberDecimalSeparator = ".";
            cultura.NumberFormat.CurrencyDecimalSeparator = ".";
            CultureInfo.CurrentCulture = cultura;
            try
            {
                await vista.View.RenderAsync(contexto);
            }
            finally
            {
                CultureInfo.CurrentCulture = anterior;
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
    }
}
