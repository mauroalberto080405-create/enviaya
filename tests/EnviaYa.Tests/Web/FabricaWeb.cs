using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Tests.Servicios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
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
        builder.UseSetting("App:UrlPublica", UrlPublica); // como en producción: los enlaces no dependen de la petición
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<EnviaYaDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<EnviaYaDbContext>>();
            services.AddDbContext<EnviaYaDbContext>(o => o.UseSqlite(conexion));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new RelojFijo(BaseDatosPrueba.Ahora));

            // Los correos se capturan en memoria en vez de escribirse en disco o enviarse.
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Buzon);
        });
    }

    /// <summary>Correos que la app "envió" durante las pruebas.</summary>
    public BuzonPrueba Buzon { get; } = new();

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

    /// <summary>
    /// Registra un envío, lo asigna al repartidor y lo lleva hasta <paramref name="estado"/>
    /// (Recogido, EnTransito o EnReparto) usando el servicio real. Devuelve id y código.
    /// </summary>
    public async Task<(int Id, string Codigo)> CrearEnvioAsignadoAsync(
        string emailRepartidor, EstadoEnvio estado = EstadoEnvio.EnReparto, string? emailDestinatario = null)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EnviaYaDbContext>();
        var operador = new Usuario { UserName = $"op-{Guid.NewGuid():N}@enviaya.example", NombreCompleto = "Operador de prueba", Activo = true };
        db.Users.Add(operador);
        await db.SaveChangesAsync();
        var gestor = new UsuarioActual(operador.Id, [RolesSistema.Operador]);
        var repartidorId = (await db.Users.SingleAsync(u => u.Email == emailRepartidor)).Id;

        var envios = scope.ServiceProvider.GetRequiredService<IEnvioService>();
        var envio = (await envios.CrearAsync(BaseDatosPrueba.DatosValidos() with { DestinatarioEmail = emailDestinatario }, gestor)).Valor!;
        Assert.True((await envios.CambiarEstadoAsync(envio.Id, new CambioEstado(EstadoEnvio.Recogido), gestor)).Exito);
        Assert.True((await envios.AsignarRepartidorAsync(envio.Id, repartidorId, gestor)).Exito);
        foreach (var siguiente in new[] { EstadoEnvio.EnTransito, EstadoEnvio.EnReparto }.Where(e => e <= estado))
        {
            Assert.True((await envios.CambiarEstadoAsync(envio.Id, new CambioEstado(siguiente), gestor)).Exito);
        }
        return (envio.Id, envio.Codigo);
    }

    /// <summary>Lee el envío directo de la base, para comprobar lo que dejó un POST.</summary>
    public async Task<Envio> LeerEnvioAsync(int id)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EnviaYaDbContext>();
        return await db.Envios.AsNoTracking().Include(e => e.Eventos).SingleAsync(e => e.Id == id);
    }

    public const string ContrasenaPrueba = "Prueba#2026";

    public const string UrlPublica = "https://enviaya.test";

    /// <summary>Crea un empleado real con Identity (contraseña con hash) y devuelve su correo.</summary>
    public async Task<string> CrearEmpleadoAsync(string rol, string? email = null)
    {
        using var scope = Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(rol))
        {
            await roles.CreateAsync(new IdentityRole(rol));
        }

        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        email ??= $"{rol.ToLowerInvariant()}-{Guid.NewGuid():N}@enviaya.example";
        var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, NombreCompleto = $"{rol} de prueba", Activo = true };
        var creado = await usuarios.CreateAsync(usuario, ContrasenaPrueba);
        Assert.True(creado.Succeeded, string.Join("; ", creado.Errors.Select(e => e.Description)));
        await usuarios.AddToRoleAsync(usuario, rol);
        return email;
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

/// <summary>Doble de <see cref="IEmailSender"/>: guarda los correos para que la prueba los lea.</summary>
public sealed class BuzonPrueba : IEmailSender
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<MensajeCorreo> recibidos = new();

    public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct = default)
    {
        recibidos.Enqueue(mensaje);
        return Task.CompletedTask;
    }

    public IReadOnlyList<MensajeCorreo> Para(string email) => recibidos.Where(m => m.Para == email).ToList();

    /// <summary>Espera (máx. 5 s) a que el trabajador en segundo plano entregue un correo con ese asunto.</summary>
    public async Task<MensajeCorreo> EsperarAsync(string email, string asunto)
    {
        for (var i = 0; i < 250; i++)
        {
            var m = Para(email).FirstOrDefault(c => c.Asunto.Contains(asunto, StringComparison.Ordinal));
            if (m is not null) return m;
            await Task.Delay(20);
        }
        throw new TimeoutException($"No llegó el correo \"{asunto}\" a {email}.");
    }
}
