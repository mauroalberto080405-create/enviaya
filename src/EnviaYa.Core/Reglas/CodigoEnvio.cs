using System.Globalization;
using System.Text.RegularExpressions;

namespace EnviaYa.Core.Reglas;

/// <summary>Formato del código público de rastreo: EY-AAAA-NNNNNN (correlativo por año).</summary>
public static partial class CodigoEnvio
{
    public const int CorrelativoMaximo = 999_999;

    public static string Prefijo(int anio) => $"EY-{anio:D4}-";

    public static string Formatear(int anio, int correlativo)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(anio, 2000);
        ArgumentOutOfRangeException.ThrowIfLessThan(correlativo, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(correlativo, CorrelativoMaximo);
        return Prefijo(anio) + correlativo.ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>Quita espacios y pasa a mayúsculas lo que escribe el cliente en el buscador.</summary>
    public static string Normalizar(string? codigo) =>
        (codigo ?? string.Empty).Trim().ToUpperInvariant();

    public static bool EsValido(string? codigo) => Patron().IsMatch(Normalizar(codigo));

    /// <summary>Devuelve el correlativo de un código válido, o null.</summary>
    public static int? Correlativo(string? codigo)
    {
        var match = Patron().Match(Normalizar(codigo));
        return match.Success ? int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture) : null;
    }

    [GeneratedRegex(@"^EY-\d{4}-(?<n>\d{6})$")]
    private static partial Regex Patron();
}
