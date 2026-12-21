using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Seguridad
{
    // Impide el login de usuarios dados de baja: PasswordSignInAsync devuelve NotAllowed.
    public class VeterinariaSignInManager : SignInManager<Usuario>
    {
        public VeterinariaSignInManager(
            UserManager<Usuario> userManager,
            IHttpContextAccessor contextAccessor,
            IUserClaimsPrincipalFactory<Usuario> claimsFactory,
            IOptions<IdentityOptions> optionsAccessor,
            ILogger<SignInManager<Usuario>> logger,
            IAuthenticationSchemeProvider schemes,
            IUserConfirmation<Usuario> confirmation)
            : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
        {
        }

        public override async Task<bool> CanSignInAsync(Usuario user)
        {
            return user.Activo && await base.CanSignInAsync(user);
        }
    }
}
