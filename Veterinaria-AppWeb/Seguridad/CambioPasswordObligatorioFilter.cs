using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Seguridad
{
    // Si el usuario tiene una contraseña asignada por un administrador, lo manda a cambiarla
    // antes de dejarlo usar el resto de la aplicación.
    public class CambioPasswordObligatorioFilter : IAsyncActionFilter
    {
        private readonly UserManager<Usuario> _userManager;

        public CambioPasswordObligatorioFilter(UserManager<Usuario> userManager)
        {
            _userManager = userManager;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var principal = context.HttpContext.User;
            var controller = context.RouteData.Values["controller"] as string;

            if (principal.Identity?.IsAuthenticated == true && controller != "Cuenta")
            {
                var usuario = await _userManager.GetUserAsync(principal);
                if (usuario?.DebeCambiarPassword == true)
                {
                    context.Result = new RedirectToActionResult("CambiarPassword", "Cuenta", null);
                    return;
                }
            }

            await next();
        }
    }
}
