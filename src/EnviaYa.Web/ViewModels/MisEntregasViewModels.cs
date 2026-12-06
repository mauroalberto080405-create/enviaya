using System.ComponentModel.DataAnnotations;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Reglas;

namespace EnviaYa.Web.ViewModels;

/// <summary>Pantalla del repartidor: sus envíos agrupados por lo que tiene que hacer con ellos.</summary>
public sealed class MisEntregasViewModel
{
    public required DateOnly Hoy { get; init; }
    public required IReadOnlyList<EntregaTarjeta> EnReparto { get; init; }
    public required IReadOnlyList<EntregaTarjeta> Pendientes { get; init; }
    public required IReadOnlyList<EntregaTarjeta> EntregadasHoy { get; init; }

    public bool SinTrabajo => EnReparto.Count == 0 && Pendientes.Count == 0;

    /// <summary>Motivos frecuentes: un toque en vez de escribir en la calle.</summary>
    public static readonly string[] MotivosIncidencia =
    [
        "Destinatario ausente",
        "Dirección incorrecta o incompleta",
        "Rechazado por el destinatario",
        "Zona de difícil acceso",
        MarcarEntregaViewModel.OtroMotivo
    ];

    public static MisEntregasViewModel Desde(IEnumerable<Envio> envios, DateOnly hoy)
    {
        var tarjetas = envios.Select(EntregaTarjeta.Desde).ToList();
        return new MisEntregasViewModel
        {
            Hoy = hoy,
            EnReparto = tarjetas.Where(t => t.Estado == EstadoEnvio.EnReparto).ToList(),
            Pendientes = tarjetas.Where(t => t.Estado is not (EstadoEnvio.EnReparto or EstadoEnvio.Entregado)).ToList(),
            EntregadasHoy = tarjetas.Where(t => t.Estado == EstadoEnvio.Entregado).ToList()
        };
    }
}

public sealed record EntregaTarjeta(
    int Id,
    string Codigo,
    EstadoEnvio Estado,
    TipoServicio Servicio,
    string Destinatario,
    string Telefono,
    string Direccion,
    string Distrito,
    decimal PesoKg,
    DateOnly EntregaEstimada,
    string? Observaciones,
    string? RecibidoPor,
    DateTime? FechaEntrega,
    IReadOnlyList<EstadoEnvio> Acciones)
{
    public static EntregaTarjeta Desde(Envio e) => new(
        e.Id, e.Codigo, e.Estado, e.TipoServicio, e.DestinatarioNombre, e.DestinatarioTelefono,
        e.DireccionDestino, e.Distrito.Nombre, e.PesoKg, e.FechaEntregaEstimada, e.Observaciones,
        e.RecibidoPor, e.FechaEntrega,
        // Solo los botones que la máquina de estados permite y que un repartidor puede usar.
        TransicionesEstado.Siguientes(e.Estado).Where(TransicionesEstado.MarcablesPorRepartidor.Contains).ToList());

    /// <summary>Celular (9 dígitos) o fijo de Lima (7 dígitos, prefijo 1).</summary>
    public string EnlaceTelefono => Telefono.Length == 9 ? $"tel:+51{Telefono}" : $"tel:+511{Telefono}";

    public string EnlaceMapa =>
        "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString($"{Direccion}, {Distrito}, Lima, Perú");

    public bool Atrasada(DateOnly hoy) => Estado != EstadoEnvio.Entregado && EntregaEstimada < hoy;
}

/// <summary>Lo que envía cada botón de la tarjeta.</summary>
public sealed class MarcarEntregaViewModel
{
    public const string OtroMotivo = "Otro";

    [Required] public int Id { get; set; }

    [Required] public EstadoEnvio? Estado { get; set; }

    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    public string? RecibidoPor { get; set; }

    public string? Motivo { get; set; }

    [StringLength(200, ErrorMessage = "El detalle admite hasta 200 caracteres.")]
    public string? Detalle { get; set; }

    /// <summary>Texto del evento de incidencia: "Motivo: detalle". Null si no hay motivo válido.</summary>
    public string? DescripcionIncidencia()
    {
        var detalle = Detalle?.Trim();
        var motivo = MisEntregasViewModel.MotivosIncidencia.Contains(Motivo) ? Motivo : null;
        return (motivo, detalle) switch
        {
            (null or OtroMotivo, null or "") => null,
            (null or OtroMotivo, _) => detalle,
            (_, null or "") => motivo,
            _ => $"{motivo}: {detalle}"
        };
    }
}
