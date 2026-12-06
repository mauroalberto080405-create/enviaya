using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Web.ViewModels;

/// <summary>
/// Contrato JSON de GET /api/rastreo/{codigo}. Separado del modelo interno para que
/// cambiar Core no rompa a quien consume la API. Fechas en UTC (ISO 8601 con "Z").
/// </summary>
public sealed record RastreoRespuesta(
    string Codigo,
    string Estado,
    string EstadoTexto,
    bool Anulado,
    string Servicio,
    string Distrito,
    DateTime FechaRegistro,
    DateOnly FechaEntregaEstimada,
    DateTime? FechaEntrega,
    IReadOnlyList<RastreoEventoRespuesta> Eventos)
{
    public static RastreoRespuesta Desde(RastreoInfo info) => new(
        info.Codigo,
        info.EstadoActual.ToString(),
        info.EstadoActual.Texto(),
        info.Anulado,
        info.TipoServicio.Texto(),
        info.Distrito,
        info.FechaRegistro,
        info.FechaEntregaEstimada,
        info.FechaEntrega,
        info.Eventos
            .OrderByDescending(e => e.Fecha)
            .Select(e => new RastreoEventoRespuesta(e.Estado.ToString(), e.Estado.Texto(), e.Fecha, e.Descripcion))
            .ToList());
}

public sealed record RastreoEventoRespuesta(string Estado, string EstadoTexto, DateTime Fecha, string Descripcion);
