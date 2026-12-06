using EnviaYa.Core.Servicios;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnviaYa.Infrastructure.Correo;

/// <summary>
/// Modo de desarrollo: guarda cada correo como un .eml en una carpeta local (se abre con doble clic
/// en Outlook, Thunderbird o la app Correo). Así se prueba todo el flujo sin credenciales SMTP.
/// </summary>
public sealed class CarpetaEmailSender(
    IOptions<OpcionesCorreo> opciones,
    IHostEnvironment entorno,
    TimeProvider reloj,
    ILogger<CarpetaEmailSender> log) : IEmailSender
{
    public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct = default)
    {
        var o = opciones.Value;
        var carpeta = Path.GetFullPath(Path.Combine(entorno.ContentRootPath, o.Carpeta));
        Directory.CreateDirectory(carpeta);

        // Nombre ordenable por fecha y único; sin datos del destinatario.
        var nombre = $"{reloj.GetUtcNow():yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml";
        var ruta = Path.Combine(carpeta, nombre);

        var mime = SmtpEmailSender.CrearMime(mensaje, o);
        await mime.WriteToAsync(ruta, ct);
        log.LogInformation("Correo guardado en {Ruta} (modo carpeta, no se envió).", ruta);
    }
}
