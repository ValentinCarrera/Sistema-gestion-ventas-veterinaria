using Microsoft.AspNetCore.Identity;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Seguridad
{
    // Crea los roles y, si no hay ningún administrador, el administrador inicial
    // con los datos de la sección "AdminInicial" de la configuración.
    public static class InicializadorSeguridad
    {
        public static async Task InicializarAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(InicializadorSeguridad));

            foreach (var rol in Roles.Todos)
            {
                if (!await roleManager.RoleExistsAsync(rol))
                {
                    await roleManager.CreateAsync(new IdentityRole(rol));
                }
            }

            if ((await userManager.GetUsersInRoleAsync(Roles.Administrador)).Count > 0)
            {
                return;
            }

            var userName = config["AdminInicial:Usuario"];
            var password = config["AdminInicial:Password"];
            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("No hay ningún administrador y falta la sección AdminInicial (Usuario y Password) en la configuración.");
                return;
            }

            var admin = new Usuario
            {
                UserName = userName,
                NombreCompleto = config["AdminInicial:NombreCompleto"] ?? "Administrador",
                DebeCambiarPassword = true
            };

            var resultado = await userManager.CreateAsync(admin, password);
            if (resultado.Succeeded)
            {
                await userManager.AddToRoleAsync(admin, Roles.Administrador);
                logger.LogInformation("Se creó el administrador inicial '{Usuario}'.", userName);
            }
            else
            {
                logger.LogError("No se pudo crear el administrador inicial: {Errores}",
                    string.Join(" ", resultado.Errors.Select(e => e.Description)));
            }
        }
    }
}
