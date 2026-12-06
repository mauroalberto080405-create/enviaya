using System.Threading.Channels;
using EnviaYa.Core.Servicios;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnviaYa.Infrastructure.Correo;

/// <summary>
/// Cola en memoria (System.Threading.Channels). Encolar es instantáneo, así la respuesta de
/// "olvidé mi contraseña" tarda lo mismo exista o no el correo: no se puede averiguar
/// qué cuentas existen midiendo tiempos.
/// </summary>
/// <remarks>
/// Limitación conocida: si la app se reinicia, se pierden los correos aún no enviados.
/// En producción se usaría una cola persistente (tabla en BD, Azure Queue, RabbitMQ…).
/// </remarks>
public sealed class ColaCorreos(ILogger<ColaCorreos> log) : IColaCorreos
{
    private readonly Channel<MensajeCorreo> canal = Channel.CreateBounded<MensajeCorreo>(
        new BoundedChannelOptions(capacity: 500) { SingleReader = true });

    internal ChannelReader<MensajeCorreo> Lector => canal.Reader;

    public bool Encolar(MensajeCorreo mensaje)
    {
        if (canal.Writer.TryWrite(mensaje)) return true;
        log.LogError("Cola de correos llena: se descartó \"{Asunto}\" para {Para}.", mensaje.Asunto, Enmascarar(mensaje.Para));
        return false;
    }

    /// <summary>"lucia.ramos@correo.pe" → "l***@correo.pe": el log no guarda direcciones completas.</summary>
    public static string Enmascarar(string email)
    {
        var arroba = email.IndexOf('@');
        return arroba <= 0 ? "***" : $"{email[0]}***{email[arroba..]}";
    }
}

/// <summary>Servicio en segundo plano que vacía la cola y reintenta si el envío falla.</summary>
public sealed class TrabajadorCorreos(
    ColaCorreos cola,
    IEmailSender emisor,
    ILogger<TrabajadorCorreos> log) : BackgroundService
{
    // Esperas entre intentos: 3 reintentos además del primer envío.
    internal static readonly TimeSpan[] Esperas = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        try
        {
            await foreach (var mensaje in cola.Lector.ReadAllAsync(detener))
            {
                await EnviarConReintentosAsync(mensaje, detener);
            }
        }
        catch (OperationCanceledException) when (detener.IsCancellationRequested)
        {
            // La app se está cerrando.
        }
    }

    private async Task EnviarConReintentosAsync(MensajeCorreo mensaje, CancellationToken detener)
    {
        var para = ColaCorreos.Enmascarar(mensaje.Para);
        for (var intento = 0; ; intento++)
        {
            try
            {
                await emisor.EnviarAsync(mensaje, detener);
                log.LogInformation("Correo \"{Asunto}\" enviado a {Para}.", mensaje.Asunto, para);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException && intento < Esperas.Length)
            {
                log.LogWarning(ex, "Falló el envío a {Para} (intento {Intento}); se reintenta en {Espera}.",
                    para, intento + 1, Esperas[intento]);
                await Task.Delay(Esperas[intento], detener);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Último intento fallido: se registra y se sigue con el resto de la cola.
                log.LogError(ex, "No se pudo enviar \"{Asunto}\" a {Para} tras {Intentos} intentos.",
                    mensaje.Asunto, para, intento + 1);
                return;
            }
        }
    }
}
