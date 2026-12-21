using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Seguridad
{
    // Agrega el nombre completo a la cookie para mostrarlo en el layout sin consultar la base.
    // La cookie se regenera en cada validación del SecurityStamp, así que los cambios de nombre
    // o de rol se reflejan en las sesiones abiertas en, como máximo, ese intervalo.
    public class VeterinariaClaimsPrincipalFactory : UserClaimsPrincipalFactory<Usuario, IdentityRole>
    {
        public const string ClaimNombreCompleto = "NombreCompleto";

        public VeterinariaClaimsPrincipalFactory(
            UserManager<Usuario> userManager,
            RoleManager<IdentityRole> roleManager,
            IOptions<IdentityOptions> options)
            : base(userManager, roleManager, options)
        {
        }

        protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario user)
        {
            var identity = await base.GenerateClaimsAsync(user);
            identity.AddClaim(new Claim(ClaimNombreCompleto, user.NombreCompleto));
            return identity;
        }
    }
}
