using EnviaYa.Core.Modelos;

namespace EnviaYa.Core.Servicios;

public interface IRastreoService
{
    /// <summary>Información pública de un envío, o null si el código no existe.</summary>
    Task<RastreoInfo?> BuscarAsync(string codigo, CancellationToken ct = default);
}
