using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Infrastructure.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EnviaYa.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registra el DbContext y los servicios de negocio en el contenedor de ASP.NET Core.</summary>
    public static IServiceCollection AddInfraestructura(this IServiceCollection services, string cadenaConexion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);

        services.AddDbContext<EnviaYaDbContext>(o => o.UseSqlServer(cadenaConexion));

        // TimeProvider permite "congelar" la hora en los tests.
        services.AddSingleton(TimeProvider.System);

        // Singleton: TarifaService no guarda estado. Scoped: los que usan DbContext (uno por petición).
        services.AddSingleton<ITarifaService, TarifaService>();
        services.AddScoped<ICotizacionService, CotizacionService>();
        services.AddScoped<IEnvioService, EnvioService>();
        services.AddScoped<IRastreoService, RastreoService>();
        services.AddScoped<ICatalogoService, CatalogoService>();
        services.AddScoped<InicializadorDatos>();

        return services;
    }
}
