using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Veterinaria_AppWeb.Tests
{
    public sealed record Lectura<T>(T Modelo, ModelStateDictionary Estado)
    {
        public List<string> CamposConError() =>
            Estado.Where(e => e.Value!.Errors.Count > 0).Select(e => e.Key).ToList();
    }

    // Lee un formulario enviado con el model binding y la validación reales de MVC,
    // igual que al llegar un POST a un controlador, con la cultura de la app.
    public static class LectorDeFormularios
    {
        public static async Task<Lectura<T>> LeerAsync<T>(params (string Campo, string Valor)[] campos)
            where T : class
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddControllersWithViews();
            await using var aplicacion = builder.Build();
            using var alcance = aplicacion.Services.CreateScope();
            var servicios = alcance.ServiceProvider;

            var http = new DefaultHttpContext { RequestServices = servicios };
            http.Request.Method = "POST";
            http.Request.ContentType = "application/x-www-form-urlencoded";
            http.Request.Form = new FormCollection(campos
                .GroupBy(c => c.Campo)
                .ToDictionary(g => g.Key, g => new StringValues(g.Select(c => c.Valor).ToArray())));

            var contexto = new ControllerContext(
                new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor()));
            var metadatos = servicios.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(typeof(T));
            var binder = servicios.GetRequiredService<IModelBinderFactory>().CreateBinder(
                new Microsoft.AspNetCore.Mvc.ModelBinding.ModelBinderFactoryContext
                {
                    Metadata = metadatos,
                    CacheToken = metadatos
                });
            var opciones = servicios.GetRequiredService<IOptions<MvcOptions>>().Value;

            using var cultura = new CulturaDePrueba();
            var valores = await CompositeValueProvider.CreateAsync(contexto, opciones.ValueProviderFactories);
            var resultado = await servicios
                .GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.ParameterBinder>()
                .BindModelAsync(contexto, binder, valores,
                    new ParameterDescriptor { Name = "vm", ParameterType = typeof(T) }, metadatos, value: null);

            Assert.True(resultado.IsModelSet, "El model binding no armó el modelo.");
            return new Lectura<T>((T)resultado.Model!, contexto.ModelState);
        }
    }
}
