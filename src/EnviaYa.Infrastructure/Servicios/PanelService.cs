using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Infrastructure.Servicios;

/// <summary>
/// Métricas del dashboard. Los conteos y agrupaciones por estado, zona y repartidor se hacen
/// en SQL (COUNT / GROUP BY); solo la agrupación por día se hace en memoria, porque el "día"
/// es el de Lima y la base guarda UTC.
/// </summary>
public sealed class PanelService(EnviaYaDbContext db, ICatalogoService catalogo, TimeProvider reloj) : IPanelService
{
    public const int DiasMaximos = 90;

    public async Task<Resultado<ResumenPanel>> ObtenerResumenAsync(UsuarioActual usuario, int dias = 14, CancellationToken ct = default)
    {
        if (!usuario.PuedeGestionar)
        {
            return Resultado<ResumenPanel>.NoAutorizado("Solo Admin y Operador ven el panel.");
        }
        if (dias is < 1 or > DiasMaximos)
        {
            return Resultado<ResumenPanel>.Falla($"El periodo debe estar entre 1 y {DiasMaximos} días.");
        }

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var hoy = HoraLima.Fecha(ahora);
        var inicioHoy = HoraLima.InicioDelDiaUtc(hoy);
        var inicioAyer = HoraLima.InicioDelDiaUtc(hoy.AddDays(-1));
        var primerDia = hoy.AddDays(-(dias - 1));
        var inicioPeriodo = HoraLima.InicioDelDiaUtc(primerDia);

        var vigentes = db.Envios.AsNoTracking().Where(e => !e.Anulado);

        // Tarjetas. EF Core no permite consultas en paralelo sobre el mismo DbContext: van una tras otra.
        var registradosHoy = await vigentes.CountAsync(e => e.FechaRegistro >= inicioHoy, ct);
        var registradosAyer = await vigentes.CountAsync(e => e.FechaRegistro >= inicioAyer && e.FechaRegistro < inicioHoy, ct);
        var enReparto = await vigentes.CountAsync(e => e.Estado == EstadoEnvio.EnReparto, ct);
        var entregadosHoy = await vigentes.CountAsync(e => e.Estado == EstadoEnvio.Entregado && e.FechaEntrega >= inicioHoy, ct);
        var incidencias = await vigentes.CountAsync(e => e.Estado == EstadoEnvio.Incidencia, ct);

        // Por estado: todos los estados, aunque tengan 0, para que el gráfico no cambie de forma.
        var conteoEstados = await vigentes
            .GroupBy(e => e.Estado)
            .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Estado, x => x.Cantidad, ct);
        var porEstado = Enum.GetValues<EstadoEnvio>()
            .Select(e => new ConteoEstado(e, conteoEstados.GetValueOrDefault(e)))
            .ToList();

        // Por zona: lo registrado en el periodo.
        var conteoZonas = await vigentes
            .Where(e => e.FechaRegistro >= inicioPeriodo)
            .GroupBy(e => e.Distrito.Zona)
            .Select(g => new { Zona = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Zona, x => x.Cantidad, ct);
        var porZona = Enum.GetValues<Zona>()
            .Select(z => new ConteoZona(z, conteoZonas.GetValueOrDefault(z)))
            .ToList();

        // Por día: se traen solo las fechas del periodo y se agrupan en hora de Lima.
        var registros = await vigentes
            .Where(e => e.FechaRegistro >= inicioPeriodo)
            .Select(e => e.FechaRegistro)
            .ToListAsync(ct);
        var entregas = await vigentes
            .Where(e => e.FechaEntrega >= inicioPeriodo)
            .Select(e => e.FechaEntrega!.Value)
            .ToListAsync(ct);
        var registrosPorDia = registros.CountBy(HoraLima.Fecha).ToDictionary();
        var entregasPorDia = entregas.CountBy(HoraLima.Fecha).ToDictionary();
        var porDia = Enumerable.Range(0, dias)
            .Select(i => primerDia.AddDays(i))
            .Select(f => new PuntoDia(f, registrosPorDia.GetValueOrDefault(f), entregasPorDia.GetValueOrDefault(f)))
            .ToList();

        var repartidores = await CargaDeRepartidoresAsync(vigentes, inicioHoy, ct);

        return Resultado<ResumenPanel>.Ok(new ResumenPanel(
            hoy, dias, registradosHoy, registradosAyer, enReparto, entregadosHoy, incidencias,
            porDia, porEstado, porZona, repartidores));
    }

    private async Task<IReadOnlyList<CargaRepartidor>> CargaDeRepartidoresAsync(
        IQueryable<Envio> vigentes, DateTime inicioHoy, CancellationToken ct)
    {
        var cargas = await vigentes
            .Where(e => e.RepartidorId != null)
            .GroupBy(e => e.RepartidorId!)
            .Select(g => new
            {
                Id = g.Key,
                EnReparto = g.Count(e => e.Estado == EstadoEnvio.EnReparto),
                Pendientes = g.Count(e => e.Estado == EstadoEnvio.Recogido
                                       || e.Estado == EstadoEnvio.EnTransito
                                       || e.Estado == EstadoEnvio.Incidencia),
                EntregadosHoy = g.Count(e => e.Estado == EstadoEnvio.Entregado && e.FechaEntrega >= inicioHoy)
            })
            .ToDictionaryAsync(x => x.Id, ct);

        // Todos los repartidores activos, también los que hoy no tienen nada asignado.
        return (await catalogo.ListarRepartidoresAsync(soloActivos: true, ct))
            .Select(r => cargas.TryGetValue(r.Id, out var c)
                ? new CargaRepartidor(r.Id, r.Nombre, c.EnReparto, c.Pendientes, c.EntregadosHoy)
                : new CargaRepartidor(r.Id, r.Nombre, 0, 0, 0))
            .OrderByDescending(c => c.EnReparto + c.Pendientes)
            .ThenBy(c => c.Nombre)
            .ToList();
    }
}
