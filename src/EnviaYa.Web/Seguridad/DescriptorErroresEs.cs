using Microsoft.AspNetCore.Identity;

namespace EnviaYa.Web.Seguridad;

/// <summary>
/// Identity trae sus mensajes de error en inglés ("Passwords must have at least one digit").
/// Este descriptor los traduce; se registra con AddErrorDescriber en Program.cs.
/// </summary>
public sealed class DescriptorErroresEs : IdentityErrorDescriber
{
    private static IdentityError E(string codigo, string descripcion) => new() { Code = codigo, Description = descripcion };

    public override IdentityError DefaultError() =>
        E(nameof(DefaultError), "Ocurrió un error inesperado. Inténtalo de nuevo.");
    public override IdentityError ConcurrencyFailure() =>
        E(nameof(ConcurrencyFailure), "Otra persona modificó esta cuenta al mismo tiempo. Vuelve a intentarlo.");
    public override IdentityError PasswordMismatch() =>
        E(nameof(PasswordMismatch), "La contraseña actual no es correcta.");
    public override IdentityError InvalidToken() =>
        E(nameof(InvalidToken), "El enlace no es válido o ya venció.");
    public override IdentityError InvalidEmail(string? email) =>
        E(nameof(InvalidEmail), $"El correo «{email}» no es válido.");
    public override IdentityError InvalidUserName(string? userName) =>
        E(nameof(InvalidUserName), $"El usuario «{userName}» solo puede tener letras, números y . _ @ + -");
    public override IdentityError DuplicateEmail(string email) =>
        E(nameof(DuplicateEmail), $"Ya existe una cuenta con el correo «{email}».");
    public override IdentityError DuplicateUserName(string userName) =>
        E(nameof(DuplicateUserName), $"El usuario «{userName}» ya existe.");
    public override IdentityError UserLockoutNotEnabled() =>
        E(nameof(UserLockoutNotEnabled), "El bloqueo no está habilitado para esta cuenta.");
    public override IdentityError PasswordTooShort(int length) =>
        E(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        E(nameof(PasswordRequiresUniqueChars), $"La contraseña debe tener al menos {uniqueChars} caracteres distintos.");
    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        E(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe tener al menos un símbolo (por ejemplo # o !).");
    public override IdentityError PasswordRequiresDigit() =>
        E(nameof(PasswordRequiresDigit), "La contraseña debe tener al menos un número.");
    public override IdentityError PasswordRequiresLower() =>
        E(nameof(PasswordRequiresLower), "La contraseña debe tener al menos una minúscula.");
    public override IdentityError PasswordRequiresUpper() =>
        E(nameof(PasswordRequiresUpper), "La contraseña debe tener al menos una mayúscula.");
    public override IdentityError UserAlreadyInRole(string role) =>
        E(nameof(UserAlreadyInRole), $"El usuario ya tiene el rol {role}.");
    public override IdentityError UserNotInRole(string role) =>
        E(nameof(UserNotInRole), $"El usuario no tiene el rol {role}.");
}
