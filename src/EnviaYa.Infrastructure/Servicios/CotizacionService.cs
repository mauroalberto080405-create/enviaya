using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Infrastructure.Servicios;

/// <summary>
/// Busca la tarifa que corresponde al distrito y delega el cálculo en
/// <see cref="ITarifaService"/>. Lo usan el registro de envíos y el endpoint de cotización.
/// </summary>
public class CotizacionService(EnviaYaDbContext db, ITarifaService tarifas) : ICotizacionService
{
    public async Task<Resultado<Cotizacion>> CotizarAsync(
        int distritoId, TipoServicio servicio, decimal pesoKg, DateTime fechaUtc, CancellationToken ct = default)
    {
        if (pesoKg < (decimal)ReglasEnvio.PesoMinimoKg || pesoKg > (decimal)ReglasEnvio.PesoMaximoKg)
        {
            return Resultado<Cotizacion>.Falla(
                $"El peso debe estar entre {ReglasEnvio.PesoMinimoKg} y {ReglasEnvio.PesoMaximoKg} kg.");
        }

        var distrito = await db.Distritos.AsNoTracking().FirstOrDefaultAsync(d => d.Id == distritoId, ct);
        if (distrito is null)
        {
            return Resultado<Cotizacion>.Falla("El distrito seleccionado no existe.");
        }

        var tarifa = await db.Tarifas.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Zona == distrito.Zona && t.TipoServicio == servicio, ct);
        if (tarifa is null)
        {
            return Resultado<Cotizacion>.Falla(
                $"No hay tarifa {servicio.Texto()} configurada para la zona {distrito.Zona.Texto()}.");
        }

        var costo = tarifas.CalcularCosto(tarifa, pesoKg);
        var fechaEstimada = tarifas.CalcularFechaEntregaEstimada(HoraLima.Fecha(fechaUtc), tarifa.DiasEntrega);

        return Resultado<Cotizacion>.Ok(
            new Cotizacion(costo, tarifa.DiasEntrega, fechaEstimada, distrito.Zona, distrito.Nombre));
    }
}
