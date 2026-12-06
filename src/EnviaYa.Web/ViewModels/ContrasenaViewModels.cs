using System.ComponentModel.DataAnnotations;

namespace EnviaYa.Web.ViewModels;

/// <summary>Reglas de Identity configuradas en Program.cs, dichas en palabras para el formulario.</summary>
public static class ReglasContrasena
{
    public const string Ayuda = "Mínimo 8 caracteres, con mayúscula, minúscula, número y símbolo.";
}

public sealed class OlvideContrasenaViewModel
{
    [Display(Name = "Correo de tu cuenta")]
    [Required(ErrorMessage = "Ingresa tu correo.")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido.")]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;
}

public sealed class RestablecerContrasenaViewModel
{
    // Llegan en el enlace del correo y viajan ocultos en el formulario.
    [Required] public string Id { get; set; } = string.Empty;
    [Required] public string Token { get; set; } = string.Empty;

    [Display(Name = "Nueva contraseña")]
    [Required(ErrorMessage = "Escribe la nueva contraseña.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Debe tener entre 8 y 100 caracteres.")]
    [DataType(DataType.Password)]
    public string Contrasena { get; set; } = string.Empty;

    [Display(Name = "Repite la nueva contraseña")]
    [Required(ErrorMessage = "Repite la nueva contraseña.")]
    [Compare(nameof(Contrasena), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    public string Confirmacion { get; set; } = string.Empty;
}

public sealed class CambiarContrasenaViewModel
{
    [Display(Name = "Contraseña actual")]
    [Required(ErrorMessage = "Escribe tu contraseña actual.")]
    [DataType(DataType.Password)]
    public string Actual { get; set; } = string.Empty;

    [Display(Name = "Nueva contraseña")]
    [Required(ErrorMessage = "Escribe la nueva contraseña.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Debe tener entre 8 y 100 caracteres.")]
    [DataType(DataType.Password)]
    public string Nueva { get; set; } = string.Empty;

    [Display(Name = "Repite la nueva contraseña")]
    [Required(ErrorMessage = "Repite la nueva contraseña.")]
    [Compare(nameof(Nueva), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    public string Confirmacion { get; set; } = string.Empty;
}
