using System.ComponentModel.DataAnnotations;
using System.Globalization;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Reglas;

namespace EnviaYa.Web.ViewModels;

/// <summary>Pantalla /Envios: filtros aplicados, página de resultados y catálogos de los selects.</summary>
public sealed class EnviosListaViewModel
{
    public required FiltroEnvios Filtro { get; init; }
    public required Pagina<EnvioResumen> Resultado { get; init; }
    public required IReadOnlyList<UsuarioResumen> Repartidores { get; init; }

    public bool HayFiltros =>
        !string.IsNullOrWhiteSpace(Filtro.Texto) || Filtro.Estado is not null || Filtro.Zona is not null
        || Filtro.Desde is not null || Filtro.Hasta is not null
        || !string.IsNullOrEmpty(Filtro.RepartidorId) || Filtro.IncluirAnulados;

    /// <summary>Parámetros de la URL con los filtros actuales (para paginar y exportar sin perderlos).</summary>
    public Dictionary<string, string> Ruta(int? pagina = null)
    {
        var ruta = new Dictionary<string, string>();
        void Agregar(string clave, string? valor)
        {
            if (!string.IsNullOrWhiteSpace(valor)) ruta[clave] = valor;
        }

        Agregar(nameof(FiltroEnvios.Texto), Filtro.Texto);
        Agregar(nameof(FiltroEnvios.Estado), Filtro.Estado?.ToString());
        Agregar(nameof(FiltroEnvios.Zona), Filtro.Zona?.ToString());
        Agregar(nameof(FiltroEnvios.Desde), Filtro.Desde?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Agregar(nameof(FiltroEnvios.Hasta), Filtro.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Agregar(nameof(FiltroEnvios.RepartidorId), Filtro.RepartidorId);
        if (Filtro.IncluirAnulados) ruta[nameof(FiltroEnvios.IncluirAnulados)] = "true";
        if (pagina is > 1) ruta[nameof(FiltroEnvios.Pagina)] = pagina.Value.ToString(CultureInfo.InvariantCulture);
        return ruta;
    }

    /// <summary>Números de página a mostrar: la actual ±2, más la primera y la última (null = "…").</summary>
    public IEnumerable<int?> PaginasVisibles()
    {
        var total = Resultado.TotalPaginas;
        var actual = Resultado.Numero;
        int? anterior = null;
        for (var n = 1; n <= total; n++)
        {
            if (n == 1 || n == total || Math.Abs(n - actual) <= 2)
            {
                if (anterior is not null && n - anterior > 1) yield return null;
                yield return n;
                anterior = n;
            }
        }
    }
}

/// <summary>Pantalla /Envios/Detalle/{id}: datos completos y acciones permitidas para el usuario.</summary>
public sealed class EnvioDetalleViewModel
{
    public required Envio Envio { get; init; }
    public required IReadOnlyList<EventoLinea> Eventos { get; init; }
    public required IReadOnlyList<EstadoEnvio> Siguientes { get; init; }
    public required IReadOnlyList<UsuarioResumen> Repartidores { get; init; }
    public required bool EsAdmin { get; init; }

    /// <summary>QR (SVG generado por QRCoder, sin datos del usuario) que lleva al rastreo público.</summary>
    public required string QrSvg { get; init; }

    public bool Activo => !Envio.Anulado && !TransicionesEstado.EsFinal(Envio.Estado);
    public bool PuedeEditar => Activo;
    public bool PuedeAsignar => Activo;
    public bool PuedeCambiarEstado => !Envio.Anulado && Siguientes.Count > 0;
    public bool PuedeAnular => EsAdmin && !Envio.Anulado && Envio.Estado != EstadoEnvio.Entregado;

    public CambioEstadoViewModel CambioEstado { get; init; } = new();
}

/// <summary>Formulario de cambio de estado dentro del detalle.</summary>
public sealed class CambioEstadoViewModel
{
    [Required(ErrorMessage = "Elige el nuevo estado.")]
    [Display(Name = "Nuevo estado")]
    public EstadoEnvio? Nuevo { get; set; }

    [Display(Name = "Recibido por")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string? RecibidoPor { get; set; }

    [Display(Name = "Comentario")]
    [StringLength(ReglasEnvio.DescripcionMaxima, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Descripcion { get; set; }
}

/// <summary>Un punto de la línea de tiempo. <see cref="Autor"/> solo se llena en el panel interno.</summary>
public sealed record EventoLinea(EstadoEnvio Estado, DateTime Fecha, string Descripcion, string? Autor = null)
{
    public static EventoLinea Desde(RastreoEvento e) => new(e.Estado, e.Fecha, e.Descripcion);

    public static EventoLinea Desde(EventoEnvio e) =>
        new(e.Estado, e.Fecha, e.Descripcion, e.Usuario?.NombreCompleto);
}
