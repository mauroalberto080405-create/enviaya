using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Infrastructure.Servicios;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Tests.Servicios;

/// <summary>
/// Base SQLite en memoria, nueva para cada test. A diferencia del proveedor InMemory de
/// EF Core, SQLite es relacional: respeta índices únicos y claves foráneas.
/// </summary>
public sealed class BaseDatosPrueba : IDisposable
{
    /// <summary>Miércoles 2 de diciembre de 2026, 10:00 en Lima.</summary>
    public static readonly DateTimeOffset Ahora = new(2026, 12, 2, 15, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection conexion;

    public BaseDatosPrueba()
    {
        // La base en memoria vive mientras la conexión esté abierta.
        conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();
        using var db = CrearContexto();
        db.Database.EnsureCreated(); // incluye distritos y tarifas (HasData)
    }

    public RelojFijo Reloj { get; } = new(Ahora);

    public EnviaYaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EnviaYaDbContext>().UseSqlite(conexion).Options);

    /// <summary>Avisos de cambio de estado que "envió" el servicio.</summary>
    public NotificadorPrueba Notificador { get; } = new();

    public EnvioService CrearEnvioService(EnviaYaDbContext db) =>
        new(db, new CotizacionService(db, new TarifaService()), Notificador, Reloj);

    public async Task<UsuarioActual> CrearUsuarioAsync(string rol, bool activo = true)
    {
        await using var db = CrearContexto();
        var rolDb = await db.Roles.FirstOrDefaultAsync(r => r.Name == rol);
        if (rolDb is null)
        {
            rolDb = new IdentityRole(rol) { NormalizedName = rol.ToUpperInvariant() };
            db.Roles.Add(rolDb);
        }

        var usuario = new Usuario
        {
            UserName = $"{rol}-{Guid.NewGuid():N}@enviaya.example",
            NombreCompleto = $"Usuario {rol}",
            Activo = activo
        };
        db.Users.Add(usuario);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = usuario.Id, RoleId = rolDb.Id });
        await db.SaveChangesAsync();

        return new UsuarioActual(usuario.Id, [rol]);
    }

    /// <summary>Jesús María (zona Centro), 2.5 kg, estándar → S/ 14.00.</summary>
    public static DatosEnvio DatosValidos(int distritoId = 2, decimal pesoKg = 2.5m) => new(
        RemitenteNombre: "Tienda Demo",
        RemitenteTelefono: "911111111",
        DestinatarioNombre: "Cliente Demo",
        DestinatarioTelefono: "922222222",
        DestinatarioEmail: null,
        DireccionDestino: "Av. Siempre Viva 123",
        DistritoId: distritoId,
        PesoKg: pesoKg,
        TipoServicio: TipoServicio.Estandar,
        Observaciones: null);

    public void Dispose() => conexion.Dispose();
}

/// <summary>Registra los avisos en vez de mandarlos (el estado se copia: la entidad sigue cambiando).</summary>
public sealed class NotificadorPrueba : INotificadorEnvios
{
    public List<(int EnvioId, EstadoEnvio Estado)> Avisos { get; } = [];

    public void EstadoCambiado(Envio envio) => Avisos.Add((envio.Id, envio.Estado));
}

/// <summary>Reloj congelado para que los tests no dependan de la fecha real.</summary>
public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
