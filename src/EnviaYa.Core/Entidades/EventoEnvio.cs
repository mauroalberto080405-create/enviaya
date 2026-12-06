using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Entidades;

/// <summary>
/// Un cambio de estado de un envío. Es el historial auditable (quién y cuándo)
/// y la fuente del timeline de rastreo.
/// </summary>
public class EventoEnvio
{
    public int Id { get; set; }

    public int EnvioId { get; set; }
    public Envio Envio { get; set; } = null!;

    public EstadoEnvio Estado { get; set; }

    /// <summary>Momento del cambio, en UTC.</summary>
    public DateTime Fecha { get; set; }

    public string Descripcion { get; set; } = string.Empty;

    public string? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
}
