using EnviaYa.Core.Comun;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Core.Servicios;

/// <summary>Métricas del dashboard de operaciones.</summary>
public interface IPanelService
{
    /// <summary>Periodos que ofrece el selector del dashboard.</summary>
    static readonly int[] PeriodosDias = [7, 14, 30];

    /// <summary>Resumen de hoy y de los últimos <paramref name="dias"/> días. Solo Admin y Operador.</summary>
    Task<Resultado<ResumenPanel>> ObtenerResumenAsync(UsuarioActual usuario, int dias = 14, CancellationToken ct = default);
}
