using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Tests.Servicios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnviaYa.Tests.Web;

/// <summary>
/// Levanta la aplicación completa (Program.cs, middleware, controladores, vistas) en memoria,
/// cambiando solo SQL Server por SQLite en memoria y el reloj por uno fijo.
/// </summary>
public sealed class FabricaWeb : WebApplicationFactory<Program>
{
    private readonly SqliteConnection conexion = new("DataSource=:memory:");

    public FabricaWeb() => conexion.Open();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // sin datos de demo ni user secrets
        builder.UseSetting("ConnectionStrings:EnviaYa", "no-se-usa"); // se reemplaza abajo por SQLite
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<EnviaYaDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<EnviaYaDbContext>>();
            services.AddDbContext<EnviaYaDbContext>(o => o.UseSqlite(conexion));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new RelojFijo(BaseDatosPrueba.Ahora));
        });
    }

    /// <summary>Registra un envío real con el servicio de la app y devuelve su código.</summary>
    public async Task<string> CrearEnvioAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EnviaYaDbContext>();
        var operador = new Usuario
        {
            UserName = $"op-{Guid.NewGuid():N}@enviaya.example",
            NombreCompleto = "Operador de prueba",
            Activo = true
        };
        db.Users.Add(operador);
        await db.SaveChangesAsync();

        var envios = scope.ServiceProvider.GetRequiredService<IEnvioService>();
        var resultado = await envios.CrearAsync(
            BaseDatosPrueba.DatosValidos(), new UsuarioActual(operador.Id, [RolesSistema.Operador]));
        Assert.True(resultado.Exito, resultado.Error);
        return resultado.Valor!.Codigo;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            conexion.Dispose();
        }
    }
}
