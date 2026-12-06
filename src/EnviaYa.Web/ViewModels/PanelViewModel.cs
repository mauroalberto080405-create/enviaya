using System.Globalization;
using System.Text.Json;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Web.ViewModels;

public sealed class PanelViewModel(ResumenPanel resumen)
{
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    public ResumenPanel Resumen { get; } = resumen;

    /// <summary>"6 dic" (sin el punto de la abreviatura).</summary>
    public static string DiaCorto(DateOnly fecha) => fecha.ToString("d MMM", Peru).Replace(".", "");

    /// <summary>Diferencia de hoy contra ayer en palabras, para la tarjeta de registrados.</summary>
    public string VariacionRegistros
    {
        get
        {
            var diferencia = Resumen.RegistradosHoy - Resumen.RegistradosAyer;
            return diferencia switch
            {
                0 => $"Igual que ayer ({Resumen.RegistradosAyer})",
                > 0 => $"{diferencia} más que ayer ({Resumen.RegistradosAyer})",
                _ => $"{-diferencia} menos que ayer ({Resumen.RegistradosAyer})"
            };
        }
    }

    /// <summary>
    /// Datos de los gráficos para panel.js. Va en un &lt;script type="application/json"&gt;:
    /// System.Text.Json escapa &lt; y &gt; por defecto, así que un texto no puede cerrar la etiqueta.
    /// </summary>
    public string DatosGraficosJson => JsonSerializer.Serialize(new
    {
        dias = new
        {
            etiquetas = Resumen.PorDia.Select(p => DiaCorto(p.Fecha)),
            registrados = Resumen.PorDia.Select(p => p.Registrados),
            entregados = Resumen.PorDia.Select(p => p.Entregados)
        },
        estados = new
        {
            etiquetas = Resumen.PorEstado.Select(e => e.Estado.Texto()),
            valores = Resumen.PorEstado.Select(e => e.Cantidad)
        },
        zonas = new
        {
            etiquetas = Resumen.PorZona.Select(z => z.Zona.Texto()),
            valores = Resumen.PorZona.Select(z => z.Cantidad)
        }
    });
}
