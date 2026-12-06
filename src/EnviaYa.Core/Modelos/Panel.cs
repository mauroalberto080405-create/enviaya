using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Modelos;

/// <summary>Cifras del dashboard. Las fechas son días de Lima; los envíos anulados no cuentan.</summary>
public sealed record ResumenPanel(
    DateOnly Hoy,
    int Dias,
    int RegistradosHoy,
    int RegistradosAyer,
    int EnReparto,
    int EntregadosHoy,
    int IncidenciasAbiertas,
    IReadOnlyList<PuntoDia> PorDia,
    IReadOnlyList<ConteoEstado> PorEstado,
    IReadOnlyList<ConteoZona> PorZona,
    IReadOnlyList<CargaRepartidor> Repartidores);

/// <summary>Envíos registrados y entregados en un día.</summary>
public sealed record PuntoDia(DateOnly Fecha, int Registrados, int Entregados);

/// <summary>Cuántos envíos están hoy en cada estado.</summary>
public sealed record ConteoEstado(EstadoEnvio Estado, int Cantidad);

/// <summary>Envíos registrados en el periodo, por zona de destino.</summary>
public sealed record ConteoZona(Zona Zona, int Cantidad);

/// <summary>Trabajo de un repartidor activo: lo que lleva encima, lo que le espera y lo que ya entregó hoy.</summary>
public sealed record CargaRepartidor(string Id, string Nombre, int EnReparto, int Pendientes, int EntregadosHoy);
