using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Correo;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Infrastructure.Documentos;
using EnviaYa.Infrastructure.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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
        services.AddScoped<IPanelService, PanelService>();
        services.AddSingleton<IGuiaPdfService, GuiaPdfService>();
        services.AddScoped<InicializadorDatos>();

        return services;
    }

    /// <summary>
    /// Correo: transporte según "Correo:Modo" (Carpeta o Smtp), cola en memoria y trabajador en segundo plano.
    /// Si la configuración está incompleta, la app no arranca (ValidateOnStart) en vez de fallar al primer envío.
    /// </summary>
    public static IServiceCollection AddCorreo(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<OpcionesCorreo>()
            .Bind(configuracion.GetSection(OpcionesCorreo.Seccion))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OpcionesCorreo>, ValidadorOpcionesCorreo>();

        services.AddSingleton<IEmailSender>(sp =>
            sp.GetRequiredService<IOptions<OpcionesCorreo>>().Value.Modo == ModoCorreo.Smtp
                ? ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<CarpetaEmailSender>(sp));

        services.AddSingleton<ColaCorreos>();
        services.AddSingleton<IColaCorreos>(sp => sp.GetRequiredService<ColaCorreos>());
        services.AddHostedService<TrabajadorCorreos>();

        // Avisos al destinatario por cambio de estado. Necesita IEnlacesPublicos, que registra la capa web.
        services.AddScoped<INotificadorEnvios, NotificadorEnvios>();

        return services;
    }

    private sealed class ValidadorOpcionesCorreo : IValidateOptions<OpcionesCorreo>
    {
        public ValidateOptionsResult Validate(string? name, OpcionesCorreo opciones)
        {
            var errores = opciones.Errores().ToList();
            return errores.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errores);
        }
    }
}
