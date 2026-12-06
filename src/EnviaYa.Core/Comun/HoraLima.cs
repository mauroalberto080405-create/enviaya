namespace EnviaYa.Core.Comun;

/// <summary>
/// Las fechas se guardan en UTC; esta clase las convierte a la hora de Lima (UTC-5,
/// sin horario de verano) para mostrarlas y para agrupar por día.
/// </summary>
public static class HoraLima
{
    // "America/Lima" funciona en Windows y Linux desde .NET 6 (conversión IANA ↔ Windows).
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/Lima");

    public static DateTime DesdeUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona);

    public static DateOnly Fecha(DateTime utc) => DateOnly.FromDateTime(DesdeUtc(utc));

    public static DateTime AUtc(DateTime horaLima) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(horaLima, DateTimeKind.Unspecified), Zona);

    /// <summary>Las 00:00 de ese día en Lima, expresadas en UTC (útil para filtrar "hoy").</summary>
    public static DateTime InicioDelDiaUtc(DateOnly fecha) => AUtc(fecha.ToDateTime(TimeOnly.MinValue));
}
