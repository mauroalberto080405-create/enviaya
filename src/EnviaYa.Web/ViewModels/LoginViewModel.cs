using System.ComponentModel.DataAnnotations;

namespace EnviaYa.Web.ViewModels;

public sealed class LoginViewModel
{
    [Display(Name = "Correo")]
    [Required(ErrorMessage = "Ingresa tu correo.")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "Ingresa tu contraseña.")]
    [DataType(DataType.Password)]
    public string Contrasena { get; set; } = string.Empty;

    [Display(Name = "Mantener la sesión iniciada")]
    public bool Recordarme { get; set; }

    /// <summary>Página a la que volver tras iniciar sesión (solo se acepta si es local).</summary>
    public string? ReturnUrl { get; set; }
}
