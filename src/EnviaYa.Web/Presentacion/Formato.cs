using System.Globalization;
using EnviaYa.Core.Comun;

namespace EnviaYa.Web.Presentacion;

/// <summary>Formatos peruanos para mostrar dinero y fechas en las vistas.</summary>
public static class Formato
{
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    public static string Soles(decimal monto) => "S/ " + monto.ToString("N2", Peru);

    /// <summary>Fecha UTC de la base → "02 dic 2026, 10:00" en hora de Lima.</summary>
    public static string FechaHora(DateTime utc) =>
        HoraLima.DesdeUtc(utc).ToString("dd MMM yyyy, HH:mm", Peru).Replace(".", "");

    /// <summary>"Lunes 7 de diciembre": en español solo va en mayúscula la primera letra.</summary>
    public static string Fecha(DateOnly fecha)
    {
        var texto = fecha.ToString("dddd d 'de' MMMM", Peru);
        return char.ToUpper(texto[0], Peru) + texto[1..];
    }

    public static string FechaCorta(DateOnly fecha) =>
        fecha.ToString("dd MMM yyyy", Peru).Replace(".", "");
}
