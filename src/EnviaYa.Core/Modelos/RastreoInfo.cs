using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Modelos;

/// <summary>
/// Lo que ve el público al rastrear. A propósito NO incluye teléfonos, nombres ni
/// dirección: solo distrito, estados y fechas.
/// </summary>
public sealed record RastreoInfo(
    string Codigo,
    EstadoEnvio EstadoActual,
    bool Anulado,
    TipoServicio TipoServicio,
    string Distrito,
    DateTime FechaRegistro,
    DateOnly FechaEntregaEstimada,
    DateTime? FechaEntrega,
    IReadOnlyList<RastreoEvento> Eventos);

public sealed record RastreoEvento(EstadoEnvio Estado, DateTime Fecha, string Descripcion);
