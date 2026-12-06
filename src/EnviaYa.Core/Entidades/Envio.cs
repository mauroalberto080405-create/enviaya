using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Entidades;

public class Envio
{
    public int Id { get; set; }

    /// <summary>Código público de rastreo, formato EY-AAAA-NNNNNN. Único.</summary>
    public string Codigo { get; set; } = string.Empty;

    public string RemitenteNombre { get; set; } = string.Empty;
    public string RemitenteTelefono { get; set; } = string.Empty;

    public string DestinatarioNombre { get; set; } = string.Empty;
    public string DestinatarioTelefono { get; set; } = string.Empty;

    /// <summary>Opcional: si existe, el destinatario recibe avisos de estado.</summary>
    public string? DestinatarioEmail { get; set; }

    public string DireccionDestino { get; set; } = string.Empty;

    public int DistritoId { get; set; }
    public Distrito Distrito { get; set; } = null!;

    public decimal PesoKg { get; set; }
    public TipoServicio TipoServicio { get; set; }

    /// <summary>Calculado en el servidor a partir de la tarifa vigente.</summary>
    public decimal Costo { get; set; }

    public EstadoEnvio Estado { get; set; } = EstadoEnvio.Registrado;

    /// <summary>En UTC.</summary>
    public DateTime FechaRegistro { get; set; }

    /// <summary>Fecha en hora de Lima.</summary>
    public DateOnly FechaEntregaEstimada { get; set; }

    /// <summary>En UTC. Solo cuando el estado es Entregado.</summary>
    public DateTime? FechaEntrega { get; set; }

    public string? RecibidoPor { get; set; }

    public string? RepartidorId { get; set; }
    public Usuario? Repartidor { get; set; }

    public string? Observaciones { get; set; }

    /// <summary>Borrado lógico: el envío se conserva para auditoría.</summary>
    public bool Anulado { get; set; }

    public string CreadoPorId { get; set; } = string.Empty;
    public Usuario CreadoPor { get; set; } = null!;

    public List<EventoEnvio> Eventos { get; set; } = [];
}
