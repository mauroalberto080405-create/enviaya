using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Core.Servicios;

/// <summary>Busca la tarifa del distrito y calcula costo y fecha estimada.</summary>
public interface ICotizacionService
{
    Task<Resultado<Cotizacion>> CotizarAsync(int distritoId, TipoServicio servicio, decimal pesoKg, DateTime fechaUtc, CancellationToken ct = default);
}
