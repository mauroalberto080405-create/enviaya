using System.Globalization;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Servicios;
using Microsoft.Extensions.Logging;

namespace EnviaYa.Infrastructure.Correo;

/// <summary>
/// Avisa al destinatario por correo cuando su envío sale a reparto y cuando se entrega.
/// Solo si dejó su correo (es opcional). El correo se encola: el cambio de estado no espera
/// al servidor SMTP ni falla si este no responde.
/// </summary>
/// <remarks>
/// Se llama con el cambio ya guardado: si preparar el aviso falla (por ejemplo, falta configurar
/// "App:UrlPublica" y no hay petición web), se registra el error y el cambio de estado sigue siendo un éxito.
/// </remarks>
public sealed class NotificadorEnvios(IColaCorreos cola, IEnlacesPublicos enlaces, ILogger<NotificadorEnvios> log) : INotificadorEnvios
{
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    public void EstadoCambiado(Envio envio)
    {
        if (string.IsNullOrWhiteSpace(envio.DestinatarioEmail) || envio.Anulado)
        {
            return;
        }

        try
        {
            var mensaje = Mensaje(envio, envio.DestinatarioEmail);
            if (mensaje is not null)
            {
                cola.Encolar(mensaje);
            }
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se pudo preparar el aviso de {Estado} del envío {Codigo}.", envio.Estado, envio.Codigo);
        }
    }

    private MensajeCorreo? Mensaje(Envio envio, string para) =>
        envio.Estado switch
        {
            EstadoEnvio.EnReparto => PlantillasCorreo.EnvioEnReparto(
                para, envio.DestinatarioNombre, envio.Codigo, enlaces.Rastreo(envio.Codigo)),

            EstadoEnvio.Entregado when envio.FechaEntrega is { } entregado => PlantillasCorreo.EnvioEntregado(
                para, envio.DestinatarioNombre, envio.Codigo,
                envio.RecibidoPor ?? envio.DestinatarioNombre,
                HoraLima.DesdeUtc(entregado).ToString("dd/MM/yyyy 'a las' HH:mm", Peru),
                enlaces.Rastreo(envio.Codigo)),

            _ => null
        };
}
