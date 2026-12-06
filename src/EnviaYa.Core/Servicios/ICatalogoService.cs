using EnviaYa.Core.Entidades;

namespace EnviaYa.Core.Servicios;

/// <summary>Lectura de catálogos (distritos y tarifas) para landing, formularios y API.</summary>
public interface ICatalogoService
{
    Task<IReadOnlyList<Distrito>> ListarDistritosAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Tarifa>> ListarTarifasAsync(CancellationToken ct = default);
}
