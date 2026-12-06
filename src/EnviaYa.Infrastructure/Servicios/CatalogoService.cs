using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Modelos;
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

    public async Task<IReadOnlyList<UsuarioResumen>> ListarRepartidoresAsync(bool soloActivos = true, CancellationToken ct = default) =>
        await (
            from u in db.Users
            join ur in db.UserRoles on u.Id equals ur.UserId
            join r in db.Roles on ur.RoleId equals r.Id
            where r.Name == RolesSistema.Repartidor && (!soloActivos || u.Activo)
            orderby u.NombreCompleto
            select new UsuarioResumen(u.Id, u.NombreCompleto, u.Activo))
        .ToListAsync(ct);
}
