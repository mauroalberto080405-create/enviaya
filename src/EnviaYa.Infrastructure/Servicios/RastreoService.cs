using EnviaYa.Core.Modelos;
using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Infrastructure.Servicios;

public class RastreoService(EnviaYaDbContext db) : IRastreoService
{
    public async Task<RastreoInfo?> BuscarAsync(string codigo, CancellationToken ct = default)
    {
        var normalizado = CodigoEnvio.Normalizar(codigo);
        if (!CodigoEnvio.EsValido(normalizado))
        {
            return null;
        }

        // Proyección directa a RastreoInfo: la consulta SQL solo trae columnas públicas,
        // así que es imposible filtrar por error un teléfono o una dirección.
        return await db.Envios.AsNoTracking()
            .Where(e => e.Codigo == normalizado)
            .Select(e => new RastreoInfo(
                e.Codigo,
                e.Estado,
                e.Anulado,
                e.TipoServicio,
                e.Distrito.Nombre,
                e.FechaRegistro,
                e.FechaEntregaEstimada,
                e.FechaEntrega,
                e.Eventos
                    .OrderBy(ev => ev.Fecha)
                    .Select(ev => new RastreoEvento(ev.Estado, ev.Fecha, ev.Descripcion))
                    .ToList()))
            .FirstOrDefaultAsync(ct);
    }
}
