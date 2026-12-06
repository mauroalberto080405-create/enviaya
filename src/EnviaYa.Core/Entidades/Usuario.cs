using Microsoft.AspNetCore.Identity;

namespace EnviaYa.Core.Entidades;

/// <summary>Empleado de EnvíaYa. Extiende el usuario de ASP.NET Core Identity.</summary>
public class Usuario : IdentityUser
{
    public string NombreCompleto { get; set; } = string.Empty;

    /// <summary>Un usuario inactivo no puede iniciar sesión ni recibir envíos.</summary>
    public bool Activo { get; set; } = true;
}
