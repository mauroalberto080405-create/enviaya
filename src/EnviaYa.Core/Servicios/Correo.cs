namespace EnviaYa.Core.Servicios;

/// <summary>Correo ya armado: destinatario, asunto y cuerpo en HTML y en texto plano.</summary>
public sealed record MensajeCorreo(string Para, string Asunto, string Html, string Texto);

/// <summary>
/// Transporte de correo (SMTP real, carpeta local en desarrollo o un doble en las pruebas).
/// Envía de inmediato: lo normal es no llamarlo desde una petición web, sino usar <see cref="IColaCorreos"/>.
/// </summary>
public interface IEmailSender
{
    Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct = default);
}

/// <summary>
/// Cola de correos que un trabajador en segundo plano envía con reintentos.
/// La petición web responde al instante aunque el servidor SMTP esté lento o caído.
/// </summary>
public interface IColaCorreos
{
    /// <summary>Devuelve false si la cola está llena (el correo se descarta y queda en el log).</summary>
    bool Encolar(MensajeCorreo mensaje);
}
