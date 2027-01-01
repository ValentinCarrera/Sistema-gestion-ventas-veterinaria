using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Veterinaria_AppWeb.ViewModels
{
    public class UsuarioListadoViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string NombreCompleto { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Rol { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public bool Bloqueado { get; set; }
        public bool EsUsuarioActual { get; set; }
    }

    public class UsuarioCrearViewModel
    {
        [Required(ErrorMessage = "El usuario es obligatorio.")]
        [StringLength(50, ErrorMessage = "El usuario no puede superar los 50 caracteres.")]
        [RegularExpression(@"^[a-zA-Z0-9._@+-]+$", ErrorMessage = "Solo letras, números y los caracteres . _ @ + - (sin espacios).")]
        [Display(Name = "Usuario")]
        public string? UserName { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
        [Display(Name = "Nombre completo")]
        public string? NombreCompleto { get; set; }

        [EmailAddress(ErrorMessage = "El email no es válido.")]
        [Display(Name = "Email (opcional)")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Elegí un rol.")]
        [Display(Name = "Rol")]
        public string? Rol { get; set; }

        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña inicial")]
        public string? Password { get; set; }

        public List<SelectListItem> RolesDisponibles { get; set; } = [];
    }

    public class UsuarioEditarViewModel
    {
        public string Id { get; set; } = string.Empty;

        [Display(Name = "Usuario")]
        public string? UserName { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
        [Display(Name = "Nombre completo")]
        public string? NombreCompleto { get; set; }

        [EmailAddress(ErrorMessage = "El email no es válido.")]
        [Display(Name = "Email (opcional)")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Elegí un rol.")]
        [Display(Name = "Rol")]
        public string? Rol { get; set; }

        public bool EsUsuarioActual { get; set; }

        public List<SelectListItem> RolesDisponibles { get; set; } = [];
    }

    public class UsuarioBlanquearPasswordViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string? UserName { get; set; }

        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña nueva")]
        public string? Password { get; set; }
    }
}
