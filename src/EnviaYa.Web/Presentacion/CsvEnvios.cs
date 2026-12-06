using System.Globalization;
using System.Text;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Web.Presentacion;

/// <summary>Exporta la lista de envíos a CSV (RFC 4180) seguro para abrir en Excel.</summary>
public static class CsvEnvios
{
    private static readonly string[] Cabecera =
        ["Código", "Registrado", "Destinatario", "Distrito", "Zona", "Servicio", "Estado", "Costo (S/)", "Entrega estimada", "Repartidor", "Anulado"];

    public static string Generar(IEnumerable<EnvioResumen> filas)
    {
        var sb = new StringBuilder();
        sb.AppendJoin(',', Cabecera.Select(Celda)).Append("\r\n");
        foreach (var e in filas)
        {
            string[] valores =
            [
                e.Codigo,
                Formato.FechaHora(e.FechaRegistro),
                e.DestinatarioNombre,
                e.Distrito,
                e.Zona.Texto(),
                e.TipoServicio.Texto(),
                e.Estado.Texto(),
                e.Costo.ToString("0.00", CultureInfo.InvariantCulture),
                e.FechaEntregaEstimada.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                e.Repartidor ?? "",
                e.Anulado ? "Sí" : "No"
            ];
            sb.AppendJoin(',', valores.Select(Celda)).Append("\r\n");
        }
        return sb.ToString();
    }

    /// <summary>
    /// Escapa comillas y, si el texto empieza con = + - @, le antepone un apóstrofo:
    /// evita la "inyección de fórmulas" (un nombre como =HYPERLINK(...) se ejecutaría en Excel).
    /// </summary>
    public static string Celda(string valor)
    {
        if (valor.Length > 0 && "=+-@\t\r".Contains(valor[0]))
        {
            valor = "'" + valor;
        }
        return valor.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + valor.Replace("\"", "\"\"") + "\""
            : valor;
    }
}
