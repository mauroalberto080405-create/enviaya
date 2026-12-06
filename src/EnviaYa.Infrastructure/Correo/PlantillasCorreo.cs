using System.Text.Encodings.Web;
using EnviaYa.Core.Servicios;

namespace EnviaYa.Infrastructure.Correo;

/// <summary>
/// Plantillas de los correos. Todo dato variable pasa por HtmlEncoder para que un nombre
/// como "&lt;script&gt;" no se convierta en HTML. Estilos en línea: muchos clientes de correo ignoran &lt;style&gt;.
/// </summary>
public static class PlantillasCorreo
{
    private static string H(string texto) => HtmlEncoder.Default.Encode(texto);

    public static MensajeCorreo RestablecerContrasena(string para, string nombre, string enlace, TimeSpan vigencia)
    {
        var minutos = (int)vigencia.TotalMinutes;
        var html = Envolver(
            "Restablece tu contraseña",
            $"""
            <p style="margin:0 0 16px">Hola {H(nombre)}:</p>
            <p style="margin:0 0 16px">Recibimos una solicitud para restablecer la contraseña de tu cuenta de EnvíaYa.
            Pulsa el botón para elegir una nueva. El enlace vence en {minutos} minutos y solo se puede usar una vez.</p>
            <p style="margin:24px 0;text-align:center">
              <a href="{H(enlace)}" style="background:#FF7A00;color:#ffffff;text-decoration:none;font-weight:600;padding:12px 28px;border-radius:999px;display:inline-block">Elegir nueva contraseña</a>
            </p>
            <p style="margin:0 0 8px;font-size:13px;color:#5b6478">Si el botón no funciona, copia este enlace en el navegador:</p>
            <p style="margin:0 0 16px;font-size:13px;word-break:break-all"><a href="{H(enlace)}" style="color:#0B3D91">{H(enlace)}</a></p>
            <p style="margin:0;font-size:13px;color:#5b6478">Si no lo pediste tú, ignora este correo: tu contraseña no cambia.</p>
            """);

        var texto = $"""
            Hola {nombre}:

            Recibimos una solicitud para restablecer la contraseña de tu cuenta de EnvíaYa.
            Abre este enlace para elegir una nueva (vence en {minutos} minutos y solo se puede usar una vez):

            {enlace}

            Si no lo pediste tú, ignora este correo: tu contraseña no cambia.
            """;

        return new MensajeCorreo(para, "Restablece tu contraseña de EnvíaYa", html, texto);
    }

    /// <summary>Aviso tras un cambio de contraseña: si no fue el titular, se entera enseguida.</summary>
    public static MensajeCorreo ContrasenaCambiada(string para, string nombre, string fechaHora)
    {
        var html = Envolver(
            "Tu contraseña cambió",
            $"""
            <p style="margin:0 0 16px">Hola {H(nombre)}:</p>
            <p style="margin:0 0 16px">La contraseña de tu cuenta de EnvíaYa se cambió el {H(fechaHora)}.</p>
            <p style="margin:0;font-size:13px;color:#5b6478">Si no fuiste tú, avisa de inmediato a un administrador
            para que bloquee la cuenta.</p>
            """);

        var texto = $"""
            Hola {nombre}:

            La contraseña de tu cuenta de EnvíaYa se cambió el {fechaHora}.
            Si no fuiste tú, avisa de inmediato a un administrador para que bloquee la cuenta.
            """;

        return new MensajeCorreo(para, "Tu contraseña de EnvíaYa cambió", html, texto);
    }

    private static string Envolver(string titulo, string cuerpo) => $"""
        <!DOCTYPE html>
        <html lang="es">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{H(titulo)}</title></head>
        <body style="margin:0;padding:0;background:#F5F7FB;font-family:Segoe UI,Arial,sans-serif;color:#1f2937">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#F5F7FB;padding:24px 12px">
            <tr><td align="center">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #e3e8f2">
                <tr><td style="background:#0B3D91;padding:20px 28px;color:#ffffff;font-size:20px;font-weight:700">Envía<span style="color:#FF7A00">Ya</span></td></tr>
                <tr><td style="padding:28px;font-size:15px;line-height:1.6">
                  <h1 style="margin:0 0 16px;font-size:20px;color:#0B3D91">{H(titulo)}</h1>
                  {cuerpo}
                </td></tr>
                <tr><td style="padding:16px 28px;background:#F5F7FB;font-size:12px;color:#5b6478">
                  Correo automático de EnvíaYa (proyecto de demostración). No respondas a este mensaje.
                </td></tr>
              </table>
            </td></tr>
          </table>
        </body>
        </html>
        """;
}
