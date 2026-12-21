using Microsoft.AspNetCore.Identity;

namespace Veterinaria_AppWeb.Seguridad
{
    // Mensajes de error de Identity en español.
    public class IdentityErrorDescriberEs : IdentityErrorDescriber
    {
        public override IdentityError DefaultError() => Error(nameof(DefaultError), "Ocurrió un error desconocido.");
        public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Otro usuario modificó estos datos. Volvé a intentarlo.");
        public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "La contraseña es incorrecta.");
        public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "El token no es válido.");
        public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), $"El nombre de usuario '{userName}' no es válido. Solo puede tener letras, números y los caracteres - . _ @ +");
        public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), $"El email '{email}' no es válido.");
        public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), $"El nombre de usuario '{userName}' ya está en uso.");
        public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), $"El email '{email}' ya está en uso.");
        public override IdentityError InvalidRoleName(string? role) => Error(nameof(InvalidRoleName), $"El rol '{role}' no es válido.");
        public override IdentityError DuplicateRoleName(string role) => Error(nameof(DuplicateRoleName), $"El rol '{role}' ya existe.");
        public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "El usuario ya tiene una contraseña.");
        public override IdentityError UserLockoutNotEnabled() => Error(nameof(UserLockoutNotEnabled), "El bloqueo no está habilitado para este usuario.");
        public override IdentityError UserAlreadyInRole(string role) => Error(nameof(UserAlreadyInRole), $"El usuario ya tiene el rol '{role}'.");
        public override IdentityError UserNotInRole(string role) => Error(nameof(UserNotInRole), $"El usuario no tiene el rol '{role}'.");
        public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");
        public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), $"La contraseña debe tener al menos {uniqueChars} caracteres distintos.");
        public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe tener al menos un símbolo.");
        public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "La contraseña debe tener al menos un número.");
        public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "La contraseña debe tener al menos una minúscula.");
        public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "La contraseña debe tener al menos una mayúscula.");

        private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
    }
}
