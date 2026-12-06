using EnviaYa.Core.Entidades;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Core.Servicios;

/// <summary>Lectura de catálogos (distritos y tarifas) para landing, formularios y API.</summary>
public interface ICatalogoService
{
    Task<IReadOnlyList<Distrito>> ListarDistritosAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Tarifa>> ListarTarifasAsync(CancellationToken ct = default);

    /// <summary>Usuarios con rol Repartidor, ordenados por nombre.</summary>
    Task<IReadOnlyList<UsuarioResumen>> ListarRepartidoresAsync(bool soloActivos = true, CancellationToken ct = default);
}
