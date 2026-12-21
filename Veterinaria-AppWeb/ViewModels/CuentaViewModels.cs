using System.ComponentModel.DataAnnotations;

namespace Veterinaria_AppWeb.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Ingresá tu usuario.")]
        [Display(Name = "Usuario")]
        public string? UserName { get; set; }

        [Required(ErrorMessage = "Ingresá tu contraseña.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string? Password { get; set; }

        [Display(Name = "Mantener la sesión iniciada")]
        public bool Recordarme { get; set; }

        public string? ReturnUrl { get; set; }
    }

    public class CambiarPasswordViewModel
    {
        [Required(ErrorMessage = "Ingresá tu contraseña actual.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña actual")]
        public string? PasswordActual { get; set; }

        [Required(ErrorMessage = "Ingresá la contraseña nueva.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña nueva")]
        public string? PasswordNueva { get; set; }

        [Required(ErrorMessage = "Repetí la contraseña nueva.")]
        [DataType(DataType.Password)]
        [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden.")]
        [Display(Name = "Repetir contraseña nueva")]
        public string? ConfirmarPassword { get; set; }

        public bool Obligatorio { get; set; }
    }
}
