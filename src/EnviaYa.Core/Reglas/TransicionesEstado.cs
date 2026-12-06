using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Reglas;

/// <summary>
/// Máquina de estados del envío: qué cambios están permitidos desde cada estado.
/// No se puede saltar pasos (Registrado → Entregado) ni retroceder.
/// </summary>
public static class TransicionesEstado
{
    private static readonly IReadOnlyDictionary<EstadoEnvio, EstadoEnvio[]> Permitidas =
        new Dictionary<EstadoEnvio, EstadoEnvio[]>
        {
            [EstadoEnvio.Registrado] = [EstadoEnvio.Recogido],
            [EstadoEnvio.Recogido] = [EstadoEnvio.EnTransito, EstadoEnvio.Incidencia],
            [EstadoEnvio.EnTransito] = [EstadoEnvio.EnReparto, EstadoEnvio.Incidencia],
            [EstadoEnvio.EnReparto] = [EstadoEnvio.Entregado, EstadoEnvio.Incidencia],
            // Tras una incidencia se reintenta la entrega o se devuelve al remitente.
            [EstadoEnvio.Incidencia] = [EstadoEnvio.EnReparto, EstadoEnvio.Devuelto],
            [EstadoEnvio.Entregado] = [],
            [EstadoEnvio.Devuelto] = []
        };

    /// <summary>Estados que un repartidor puede marcar desde su vista móvil.</summary>
    public static readonly IReadOnlySet<EstadoEnvio> MarcablesPorRepartidor =
        new HashSet<EstadoEnvio> { EstadoEnvio.EnReparto, EstadoEnvio.Entregado, EstadoEnvio.Incidencia };

    public static IReadOnlyList<EstadoEnvio> Siguientes(EstadoEnvio actual) => Permitidas[actual];

    public static bool EsValida(EstadoEnvio origen, EstadoEnvio destino) =>
        Permitidas[origen].Contains(destino);

    /// <summary>Entregado y Devuelto: el envío ya no cambia.</summary>
    public static bool EsFinal(EstadoEnvio estado) => Permitidas[estado].Length == 0;
}
