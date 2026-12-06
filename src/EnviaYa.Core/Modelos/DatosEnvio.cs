using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Modelos;

/// <summary>Datos que el operador ingresa al registrar o editar un envío.</summary>
public sealed record DatosEnvio(
    string RemitenteNombre,
    string RemitenteTelefono,
    string DestinatarioNombre,
    string DestinatarioTelefono,
    string? DestinatarioEmail,
    string DireccionDestino,
    int DistritoId,
    decimal PesoKg,
    TipoServicio TipoServicio,
    string? Observaciones);

/// <summary>Petición de cambio de estado.</summary>
/// <param name="RecibidoPor">Obligatorio al marcar Entregado.</param>
/// <param name="Descripcion">Obligatoria al marcar Incidencia (motivo).</param>
public sealed record CambioEstado(EstadoEnvio Nuevo, string? RecibidoPor = null, string? Descripcion = null);

public sealed record Cotizacion(
    decimal Costo,
    int DiasEntrega,
    DateOnly FechaEntregaEstimada,
    Zona Zona,
    string Distrito);
