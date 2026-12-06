using EnviaYa.Core.Servicios;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EnviaYa.Infrastructure.Correo;

/// <summary>
/// Envía por SMTP con MailKit. Se usa MailKit y no System.Net.Mail.SmtpClient porque
/// Microsoft marcó este último como obsoleto para código nuevo (no soporta bien los protocolos actuales).
/// </summary>
public sealed class SmtpEmailSender(IOptions<OpcionesCorreo> opciones) : IEmailSender
{
    public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct = default)
    {
        var o = opciones.Value;
        var mime = CrearMime(mensaje, o);

        using var cliente = new SmtpClient { Timeout = 15_000 };
        // 465 = TLS desde el inicio; cualquier otro puerto (587) exige STARTTLS antes de enviar la contraseña.
        var seguridad = o.Smtp.Puerto == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await cliente.ConnectAsync(o.Smtp.Host, o.Smtp.Puerto, seguridad, ct);
        await cliente.AuthenticateAsync(o.Smtp.Usuario, o.Smtp.Contrasena, ct);
        await cliente.SendAsync(new SendRequest(mime), ct); // MailKit 5: el mensaje va dentro de un SendRequest
        await cliente.DisconnectAsync(quit: true, ct);
    }

    internal static MimeMessage CrearMime(MensajeCorreo mensaje, OpcionesCorreo o)
    {
        var mime = new MimeMessage { Subject = mensaje.Asunto };
        mime.From.Add(new MailboxAddress(o.NombreRemitente, o.Remitente));
        mime.To.Add(MailboxAddress.Parse(mensaje.Para));
        // Parte HTML + parte de texto: los clientes que no muestran HTML (o los filtros antispam) leen el texto.
        mime.Body = new BodyBuilder { HtmlBody = mensaje.Html, TextBody = mensaje.Texto }.ToMessageBody();
        return mime;
    }
}
