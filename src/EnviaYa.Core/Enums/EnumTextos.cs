namespace EnviaYa.Core.Enums;

/// <summary>
/// Textos legibles de los enums, en un solo lugar para que vistas, API, PDF y correos
/// muestren exactamente lo mismo.
/// </summary>
public static class EnumTextos
{
    public static string Texto(this EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.Registrado => "Registrado",
        EstadoEnvio.Recogido => "Recogido",
        EstadoEnvio.EnTransito => "En tránsito",
        EstadoEnvio.EnReparto => "En reparto",
        EstadoEnvio.Entregado => "Entregado",
        EstadoEnvio.Incidencia => "Incidencia",
        EstadoEnvio.Devuelto => "Devuelto",
        _ => estado.ToString()
    };

    public static string Texto(this TipoServicio servicio) => servicio switch
    {
        TipoServicio.Estandar => "Estándar",
        TipoServicio.Express => "Express",
        _ => servicio.ToString()
    };

    public static string Texto(this Zona zona) => zona.ToString();
}
