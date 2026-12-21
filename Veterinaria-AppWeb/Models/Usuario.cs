using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Veterinaria_AppWeb.Models
{
    // Usuario del personal. El login es por UserName; el email es opcional.
    public class Usuario : IdentityUser
    {
        [Required]
        [StringLength(100)]
        public string NombreCompleto { get; set; } = string.Empty;

        // Baja lógica: un usuario inactivo no puede iniciar sesión (ver VeterinariaSignInManager).
        public bool Activo { get; set; } = true;

        // Lo marcan el alta y el blanqueo de contraseña hechos por un administrador.
        public bool DebeCambiarPassword { get; set; }
    }
}
