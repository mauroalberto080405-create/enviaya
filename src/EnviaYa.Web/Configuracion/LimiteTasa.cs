using System.Threading.RateLimiting;

namespace EnviaYa.Web.Configuracion;

/// <summary>
/// Límite de peticiones para las rutas públicas (rastreo y su API): frena a quien
/// intente adivinar códigos por fuerza bruta. Se usa con [EnableRateLimiting(LimiteTasa.Publico)].
/// </summary>
public static class LimiteTasa
{
    public const string Publico = "publico";

    public static IServiceCollection AddLimiteTasa(this IServiceCollection services) =>
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Ventana fija de 1 minuto por dirección IP.
            o.AddPolicy(Publico, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
        });
}
