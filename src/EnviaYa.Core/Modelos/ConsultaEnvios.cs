using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Modelos;

/// <summary>Criterios de búsqueda de la lista de envíos. Todos son opcionales.</summary>
public sealed record FiltroEnvios
{
    /// <summary>Valor de <see cref="RepartidorId"/> para buscar envíos sin repartidor.</summary>
    public const string SinRepartidor = "sin-asignar";

    /// <summary>Código (exacto si tiene formato EY-…) o parte del nombre/teléfono de remitente o destinatario.</summary>
    public string? Texto { get; init; }
    public EstadoEnvio? Estado { get; init; }
    public Zona? Zona { get; init; }

    /// <summary>Fechas de registro en hora de Lima, ambas inclusivas.</summary>
    public DateOnly? Desde { get; init; }
    public DateOnly? Hasta { get; init; }

    public string? RepartidorId { get; init; }
    public bool IncluirAnulados { get; init; }
    public int Pagina { get; init; } = 1;
}

/// <summary>Una página de resultados más los datos para dibujar el paginador.</summary>
public sealed record Pagina<T>(IReadOnlyList<T> Items, int Total, int Numero, int Tamano)
{
    public int TotalPaginas => Total == 0 ? 1 : (int)Math.Ceiling(Total / (double)Tamano);
    public bool TieneAnterior => Numero > 1;
    public bool TieneSiguiente => Numero < TotalPaginas;
    public int Desde => Total == 0 ? 0 : (Numero - 1) * Tamano + 1;
    public int Hasta => Math.Min(Numero * Tamano, Total);
}

/// <summary>Fila de la lista de envíos: solo lo necesario, proyectado directo desde SQL.</summary>
public sealed record EnvioResumen(
    int Id,
    string Codigo,
    string DestinatarioNombre,
    string Distrito,
    Zona Zona,
    TipoServicio TipoServicio,
    decimal Costo,
    EstadoEnvio Estado,
    DateTime FechaRegistro,
    DateOnly FechaEntregaEstimada,
    string? Repartidor,
    bool Anulado);

/// <summary>Empleado para listas desplegables (por ejemplo, elegir repartidor).</summary>
public sealed record UsuarioResumen(string Id, string Nombre, bool Activo);
