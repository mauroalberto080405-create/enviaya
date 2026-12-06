using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EnviaYa.Web.Controllers;

/// <summary>
/// Inicio y cierre de sesión de empleados (no hay registro público: las cuentas las crea el Admin).
/// "Olvidé mi contraseña" y el captcha llegan en la Fase 5.
/// </summary>
public class CuentaController(
    SignInManager<Usuario> sesion,
    UserManager<Usuario> usuarios,
    ILogger<CuentaController> logger) : Controller
{
    // Mismo mensaje para "no existe", "contraseña mala" e "inactivo":
    // así no se puede averiguar qué correos tienen cuenta.
    private const string CredencialesInvalidas = "Correo o contraseña incorrectos.";

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirigirTrasLogin(returnUrl, gestiona: User.IsInRole(RolesSistema.Admin) || User.IsInRole(RolesSistema.Operador));
        }
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel modelo)
    {
        if (!ModelState.IsValid)
        {
            return View(modelo);
        }

        var usuario = await usuarios.FindByEmailAsync(modelo.Email.Trim());
        if (usuario is null || !usuario.Activo)
        {
            ModelState.AddModelError(string.Empty, CredencialesInvalidas);
            return View(modelo);
        }

        // lockoutOnFailure: true → cuenta los intentos y bloquea al 5.º (configurado en Program.cs).
        var resultado = await sesion.PasswordSignInAsync(usuario, modelo.Contrasena, modelo.Recordarme, lockoutOnFailure: true);
        if (resultado.IsLockedOut)
        {
            logger.LogWarning("Cuenta {UsuarioId} bloqueada por intentos fallidos.", usuario.Id);
            ModelState.AddModelError(string.Empty, "Tu cuenta está bloqueada por varios intentos fallidos. Vuelve a intentarlo en 15 minutos.");
            return View(modelo);
        }
        if (!resultado.Succeeded)
        {
            ModelState.AddModelError(string.Empty, CredencialesInvalidas);
            return View(modelo);
        }

        var roles = await usuarios.GetRolesAsync(usuario);
        return RedirigirTrasLogin(modelo.ReturnUrl, gestiona: roles.Contains(RolesSistema.Admin) || roles.Contains(RolesSistema.Operador));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Salir()
    {
        await sesion.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccesoDenegado() => RedirectToAction("Estado", "Home", new { codigo = StatusCodes.Status403Forbidden });

    private IActionResult RedirigirTrasLogin(string? returnUrl, bool gestiona)
    {
        // Url.IsLocalUrl evita el "open redirect": que un enlace de phishing use
        // nuestro login para mandar al usuario a un sitio externo.
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }
        // La vista móvil del repartidor llega en la Fase 6; por ahora va al inicio.
        return gestiona ? RedirectToAction("Index", "Envios") : RedirectToAction("Index", "Home");
    }
}
