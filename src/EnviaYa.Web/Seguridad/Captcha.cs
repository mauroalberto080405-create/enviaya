using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace EnviaYa.Web.Seguridad;

/// <summary>
/// Sección "Turnstile" (captcha "no soy un robot" de Cloudflare). La SecretKey va en User Secrets
/// o variables de entorno, nunca en appsettings.
/// </summary>
public sealed class OpcionesTurnstile
{
    public const string Seccion = "Turnstile";

    public bool Habilitado { get; set; }
    public string SiteKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
}

public interface IVerificadorCaptcha
{
    /// <summary>True solo si Cloudflare confirma que la respuesta del widget es válida.</summary>
    Task<bool> VerificarAsync(string? respuesta, string? ip, CancellationToken ct = default);
}

/// <summary>
/// Verifica en el servidor la respuesta del widget. Validar solo en el navegador no sirve:
/// un bot puede enviar el formulario sin ejecutar JavaScript.
/// </summary>
public sealed class ServicioTurnstile(
    HttpClient http,
    IOptions<OpcionesTurnstile> opciones,
    ILogger<ServicioTurnstile> log) : IVerificadorCaptcha
{
    public const string UrlVerificacion = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

    public async Task<bool> VerificarAsync(string? respuesta, string? ip, CancellationToken ct = default)
    {
        // Cloudflare acepta respuestas de hasta 2048 caracteres; algo más largo no es legítimo.
        if (string.IsNullOrWhiteSpace(respuesta) || respuesta.Length > 2048) return false;

        var campos = new Dictionary<string, string>
        {
            ["secret"] = opciones.Value.SecretKey,
            ["response"] = respuesta
        };
        if (!string.IsNullOrEmpty(ip)) campos["remoteip"] = ip;

        try
        {
            using var r = await http.PostAsync(UrlVerificacion, new FormUrlEncodedContent(campos), ct);
            r.EnsureSuccessStatusCode();
            var cuerpo = await r.Content.ReadFromJsonAsync<RespuestaTurnstile>(ct);
            if (cuerpo is { Success: true }) return true;

            log.LogInformation("Captcha rechazado: {Codigos}.", string.Join(", ", cuerpo?.CodigosError ?? []));
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // "Fail closed": si no se puede verificar, no se deja pasar.
            log.LogWarning(ex, "No se pudo verificar el captcha con Cloudflare.");
            return false;
        }
    }

    private sealed record RespuestaTurnstile(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("error-codes")] string[]? CodigosError);
}

/// <summary>
/// Filtro para acciones POST con captcha. Si la verificación falla añade un error al ModelState
/// y la acción vuelve a mostrar el formulario como con cualquier otro error de validación.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ValidarCaptchaAttribute : Attribute, IAsyncActionFilter
{
    public const string CampoFormulario = "cf-turnstile-response";
    public const string Mensaje = "Confirma que no eres un robot.";

    public async Task OnActionExecutionAsync(ActionExecutingContext contexto, ActionExecutionDelegate siguiente)
    {
        var servicios = contexto.HttpContext.RequestServices;
        if (servicios.GetRequiredService<IOptions<OpcionesTurnstile>>().Value.Habilitado)
        {
            var peticion = contexto.HttpContext.Request;
            var respuesta = peticion.HasFormContentType ? peticion.Form[CampoFormulario].ToString() : null;
            var ip = contexto.HttpContext.Connection.RemoteIpAddress?.ToString();

            var valido = await servicios.GetRequiredService<IVerificadorCaptcha>()
                .VerificarAsync(respuesta, ip, contexto.HttpContext.RequestAborted);
            if (!valido)
            {
                contexto.ModelState.AddModelError(string.Empty, Mensaje);
            }
        }
        await siguiente();
    }
}

public static class CaptchaExtensiones
{
    public static IServiceCollection AddCaptcha(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<OpcionesTurnstile>()
            .Bind(configuracion.GetSection(OpcionesTurnstile.Seccion))
            .Validate(o => !o.Habilitado || (!string.IsNullOrWhiteSpace(o.SiteKey) && !string.IsNullOrWhiteSpace(o.SecretKey)),
                "Turnstile:Habilitado es true pero falta SiteKey o SecretKey (guárdala con dotnet user-secrets).")
            .ValidateOnStart();

        // Cliente HTTP tipado: IHttpClientFactory reutiliza conexiones (evita agotar sockets) y fija el timeout.
        services.AddHttpClient<IVerificadorCaptcha, ServicioTurnstile>(c => c.Timeout = TimeSpan.FromSeconds(5));
        return services;
    }
}
