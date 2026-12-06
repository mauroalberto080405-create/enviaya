using EnviaYa.Core.Entidades;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Infrastructure.Servicios;

public class CatalogoService(EnviaYaDbContext db) : ICatalogoService
{
    public async Task<IReadOnlyList<Distrito>> ListarDistritosAsync(CancellationToken ct = default) =>
        await db.Distritos.AsNoTracking().OrderBy(d => d.Nombre).ToListAsync(ct);

    public async Task<IReadOnlyList<Tarifa>> ListarTarifasAsync(CancellationToken ct = default) =>
        await db.Tarifas.AsNoTracking().OrderBy(t => t.Id).ToListAsync(ct);
}
