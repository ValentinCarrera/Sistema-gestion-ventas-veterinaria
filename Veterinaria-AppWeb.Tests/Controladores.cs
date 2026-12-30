using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Veterinaria_AppWeb.Controllers;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Inventario;

namespace Veterinaria_AppWeb.Tests
{
    // Arma los controladores como la app: el controlador y StockService comparten el mismo contexto.
    public static class Controladores
    {
        public static ProductosController Productos(VeterinariaContext contexto) =>
            new(contexto, Servicio(contexto)) { TempData = TempDataNuevo() };

        public static VentasController Ventas(VeterinariaContext contexto) =>
            new(contexto, Servicio(contexto)) { TempData = TempDataNuevo() };

        private static TempDataDictionary TempDataNuevo() =>
            new(new DefaultHttpContext(), new TempDataSinGuardar());

        private static StockService Servicio(VeterinariaContext contexto) =>
            new(contexto, new HttpContextAccessor());

        private sealed class TempDataSinGuardar : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) =>
                new Dictionary<string, object>();

            public void SaveTempData(HttpContext context, IDictionary<string, object> values)
            {
            }
        }
    }
}
