using System.Threading.RateLimiting;

namespace EnviaYa.Web.Configuracion;

/// <summary>
/// Límite de peticiones para las rutas públicas (rastreo y su API): frena a quien
/// intente adivinar códigos por fuerza bruta. Se usa con [EnableRateLimiting(LimiteTasa.Publico)].
/// </summary>
public static class LimiteTasa
{
    public const string Publico = "publico";

    /// <summary>Cotización en vivo: se llama mientras se escribe, así que admite más peticiones.</summary>
    public const string Cotizacion = "cotizacion";

    /// <summary>Login y contraseñas: pocas peticiones por minuto frenan ataques de diccionario y spam de correos.</summary>
    public const string Sensible = "sensible";

    public static IServiceCollection AddLimiteTasa(this IServiceCollection services) =>
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Ventana fija de 1 minuto por dirección IP.
            o.AddPolicy(Publico, contexto => PorIp(contexto, 30));
            o.AddPolicy(Cotizacion, contexto => PorIp(contexto, 120));
            o.AddPolicy(Sensible, contexto => PorIp(contexto, 20));
        });

    private static RateLimitPartition<string> PorIp(HttpContext contexto, int limite) =>
        RateLimitPartition.GetFixedWindowLimiter(
            contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = TimeSpan.FromMinutes(1) });
}
