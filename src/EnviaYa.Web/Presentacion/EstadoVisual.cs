using EnviaYa.Core.Enums;

namespace EnviaYa.Web.Presentacion;

/// <summary>
/// Color e ícono de cada estado, en un solo lugar: badges, timeline y tarjetas
/// se ven iguales en toda la app. Los colores están en css/tema.css (.estado-*).
/// </summary>
public static class EstadoVisual
{
    public static string Clase(EstadoEnvio estado) => "estado-" + estado.ToString().ToLowerInvariant();

    public static string Icono(EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.Registrado => "bi-clipboard-check",
        EstadoEnvio.Recogido => "bi-box-seam",
        EstadoEnvio.EnTransito => "bi-building",
        EstadoEnvio.EnReparto => "bi-truck",
        EstadoEnvio.Entregado => "bi-check-circle-fill",
        EstadoEnvio.Incidencia => "bi-exclamation-triangle-fill",
        EstadoEnvio.Devuelto => "bi-arrow-return-left",
        _ => "bi-circle"
    };

    /// <summary>Pasos del flujo normal, para la barra de progreso del rastreo.</summary>
    public static readonly EstadoEnvio[] PasosPrincipales =
        [EstadoEnvio.Registrado, EstadoEnvio.Recogido, EstadoEnvio.EnTransito, EstadoEnvio.EnReparto, EstadoEnvio.Entregado];

    /// <summary>Índice del paso alcanzado (una incidencia ocurre durante el reparto).</summary>
    public static int PasoActual(EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.Incidencia => 3,
        EstadoEnvio.Devuelto => 3,
        _ => Array.IndexOf(PasosPrincipales, estado)
    };
}
