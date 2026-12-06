using System.Text;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Correo;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Web.Configuracion;
using EnviaYa.Web.Presentacion;
using EnviaYa.Web.Seguridad;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace EnviaYa.Web.Controllers;

/// <summary>
/// Cuenta de empleados: inicio y cierre de sesión, "olvidé mi contraseña" por correo y
/// cambio de contraseña. No hay registro público: las cuentas las crea el Admin.
/// </summary>
public class CuentaController(
    SignInManager<Usuario> sesion,
    UserManager<Usuario> usuarios,
    IColaCorreos correos,
    IOptions<DataProtectionTokenProviderOptions> opcionesToken,
    IEnlacesPublicos enlaces,
    IConfiguration configuracion,
    TimeProvider reloj,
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
            return RedirigirTrasLogin(returnUrl, User.ComoUsuarioActual());
        }
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidarCaptcha]
    [EnableRateLimiting(LimiteTasa.Sensible)]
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
        return RedirigirTrasLogin(modelo.ReturnUrl, new UsuarioActual(usuario.Id, roles.ToList()));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Salir()
    {
        await sesion.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }


    // ---------------- Olvidé mi contraseña ----------------

    [HttpGet]
    [AllowAnonymous]
    public IActionResult OlvideContrasena() => View(new OlvideContrasenaViewModel());

    [HttpPost]
    [AllowAnonymous]
    [ValidarCaptcha]
    [EnableRateLimiting(LimiteTasa.Sensible)]
    public async Task<IActionResult> OlvideContrasena(OlvideContrasenaViewModel modelo)
    {
        if (!ModelState.IsValid)
        {
            return View(modelo);
        }

        var usuario = await usuarios.FindByEmailAsync(modelo.Email.Trim());
        if (usuario is { Activo: true, Email: not null } && !EsCuentaDemoProtegida(usuario))
        {
            // El token de Identity va firmado con Data Protection e incluye el "security stamp" del
            // usuario: al cambiar la contraseña el stamp cambia y el enlace deja de servir (un solo uso).
            var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
            var enlace = enlaces.Absoluto(Url.Action(nameof(RestablecerContrasena), new
            {
                id = usuario.Id,
                token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)) // seguro dentro de una URL
            })!);

            // Se encola y no se envía aquí: la respuesta tarda lo mismo exista o no la cuenta.
            correos.Encolar(PlantillasCorreo.RestablecerContrasena(
                usuario.Email, usuario.NombreCompleto, enlace, opcionesToken.Value.TokenLifespan));
            logger.LogInformation("Enlace de restablecimiento generado para {UsuarioId}.", usuario.Id);
        }

        // Siempre la misma respuesta: no revela si el correo tiene cuenta.
        return RedirectToAction(nameof(OlvideContrasenaEnviado));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult OlvideContrasenaEnviado() => View();

    // ---------------- Restablecer (enlace del correo) ----------------

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> RestablecerContrasena(string? id, string? token)
    {
        NoGuardarEnCache();
        var (usuario, tokenOriginal) = await LeerEnlaceAsync(id, token);
        if (usuario is null || tokenOriginal is null || !await usuarios.VerifyUserTokenAsync(usuario,
                usuarios.Options.Tokens.PasswordResetTokenProvider, UserManager<Usuario>.ResetPasswordTokenPurpose, tokenOriginal))
        {
            return View("EnlaceInvalido");
        }
        return View(new RestablecerContrasenaViewModel { Id = id!, Token = token! });
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteTasa.Sensible)]
    public async Task<IActionResult> RestablecerContrasena(RestablecerContrasenaViewModel modelo)
    {
        NoGuardarEnCache();
        var (usuario, tokenOriginal) = await LeerEnlaceAsync(modelo.Id, modelo.Token);
        if (usuario is null || tokenOriginal is null)
        {
            return View("EnlaceInvalido");
        }
        if (!ModelState.IsValid)
        {
            return View(modelo);
        }

        var resultado = await usuarios.ResetPasswordAsync(usuario, tokenOriginal, modelo.Contrasena);
        if (!resultado.Succeeded)
        {
            if (resultado.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            {
                return View("EnlaceInvalido");
            }
            AgregarErrores(resultado, nameof(modelo.Contrasena));
            return View(modelo);
        }

        // Quien demuestra que controla el correo recupera el acceso aunque estuviera bloqueado.
        await usuarios.SetLockoutEndDateAsync(usuario, null);
        await usuarios.ResetAccessFailedCountAsync(usuario);
        AvisarCambio(usuario);
        logger.LogInformation("Contraseña restablecida por enlace para {UsuarioId}.", usuario.Id);

        TempData[Avisos.Exito] = "Listo, tu contraseña cambió. Ya puedes ingresar con la nueva.";
        return RedirectToAction(nameof(Login));
    }

    // ---------------- Cambiar contraseña (con sesión iniciada) ----------------

    [HttpGet]
    [Authorize]
    public IActionResult CambiarContrasena() => View(new CambiarContrasenaViewModel());

    [HttpPost]
    [Authorize]
    [EnableRateLimiting(LimiteTasa.Sensible)]
    public async Task<IActionResult> CambiarContrasena(CambiarContrasenaViewModel modelo)
    {
        if (!ModelState.IsValid)
        {
            return View(modelo);
        }

        var usuario = await usuarios.GetUserAsync(User);
        if (usuario is null)
        {
            return Challenge();
        }
        if (EsCuentaDemoProtegida(usuario))
        {
            ModelState.AddModelError(string.Empty, MensajeCuentaDemo);
            return View(modelo);
        }

        var resultado = await usuarios.ChangePasswordAsync(usuario, modelo.Actual, modelo.Nueva);
        if (!resultado.Succeeded)
        {
            AgregarErrores(resultado, nameof(modelo.Nueva),
                (nameof(IdentityErrorDescriber.PasswordMismatch), nameof(modelo.Actual)));
            return View(modelo);
        }

        // Cambiar la contraseña renueva el security stamp: se reemite la cookie de esta sesión
        // y las demás sesiones abiertas se cierran solas en la próxima validación (máx. 5 min).
        await sesion.RefreshSignInAsync(usuario);
        AvisarCambio(usuario);
        logger.LogInformation("Contraseña cambiada por {UsuarioId}.", usuario.Id);

        TempData[Avisos.Exito] = "Tu contraseña se actualizó.";
        return Inicio(User.ComoUsuarioActual());
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccesoDenegado() => RedirectToAction("Estado", "Home", new { codigo = StatusCodes.Status403Forbidden });

    public const string MensajeCuentaDemo =
        "Esta es una cuenta de demostración compartida: su contraseña no se puede cambiar.";

    /// <summary>
    /// En la demo pública todos usan las mismas cuentas: si una se pudiera cambiar de contraseña,
    /// el primer visitante dejaría fuera a los demás. Se activa con "DatosDemo:BloquearContrasenas".
    /// </summary>
    private bool EsCuentaDemoProtegida(Usuario usuario) =>
        configuracion.GetValue<bool>("DatosDemo:BloquearContrasenas")
        && InicializadorDatos.EmpleadosDemo.Any(e => string.Equals(e.Email, usuario.Email, StringComparison.OrdinalIgnoreCase));

    /// <summary>Decodifica el enlace del correo; (null, null) si está incompleto, alterado o la cuenta no puede usarlo.</summary>
    private async Task<(Usuario? Usuario, string? Token)> LeerEnlaceAsync(string? id, string? token)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(token)) return (null, null);

        string original;
        try
        {
            original = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return (null, null);
        }

        var usuario = await usuarios.FindByIdAsync(id);
        return usuario is { Activo: true } ? (usuario, original) : (null, null);
    }

    /// <summary>Correo de aviso tras cualquier cambio de contraseña.</summary>
    private void AvisarCambio(Usuario usuario)
    {
        if (usuario.Email is null) return;
        correos.Encolar(PlantillasCorreo.ContrasenaCambiada(
            usuario.Email, usuario.NombreCompleto, Formato.FechaHora(reloj.GetUtcNow().UtcDateTime)));
    }

    /// <summary>Pasa los errores de Identity (ya en español) al formulario, agrupados por campo.</summary>
    private void AgregarErrores(IdentityResult resultado, string campoPorDefecto, params (string Codigo, string Campo)[] campos)
    {
        // Un solo mensaje por campo con todos sus errores: la vista (asp-validation-for) solo muestra el primero.
        var porCampo = resultado.Errors.GroupBy(e => campos.FirstOrDefault(c => c.Codigo == e.Code).Campo ?? campoPorDefecto);
        foreach (var grupo in porCampo)
        {
            ModelState.AddModelError(grupo.Key, string.Join(" ", grupo.Select(e => e.Description)));
        }
    }

    /// <summary>La página lleva el token en la URL: que no quede guardada en caché.</summary>
    private void NoGuardarEnCache() => Response.Headers.CacheControl = "no-store";

    private IActionResult RedirigirTrasLogin(string? returnUrl, UsuarioActual usuario)
    {
        // Url.IsLocalUrl evita el "open redirect": que un enlace de phishing use
        // nuestro login para mandar al usuario a un sitio externo.
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }
        return Inicio(usuario);
    }

    /// <summary>Pantalla de trabajo de cada rol: el panel para gestores, sus entregas para el repartidor.</summary>
    private RedirectToActionResult Inicio(UsuarioActual usuario)
    {
        if (usuario.PuedeGestionar) return RedirectToAction("Index", "Panel");
        return usuario.EsRepartidor ? RedirectToAction("Index", "MisEntregas") : RedirectToAction("Index", "Home");
    }
}
