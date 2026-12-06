using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Infrastructure.Datos;

/// <summary>
/// Contexto de EF Core. Hereda de IdentityDbContext para que las tablas de usuarios y
/// roles (AspNetUsers, AspNetRoles…) vivan en la misma base de datos que los envíos.
/// También guarda las claves de Data Protection (cifran cookies y tokens) para que sobrevivan
/// a reinicios y redespliegues del servidor.
/// </summary>
public class EnviaYaDbContext(DbContextOptions<EnviaYaDbContext> options)
    : IdentityDbContext<Usuario>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Envio> Envios => Set<Envio>();
    public DbSet<EventoEnvio> EventosEnvio => Set<EventoEnvio>();
    public DbSet<Distrito> Distritos => Set<Distrito>();
    public DbSet<Tarifa> Tarifas => Set<Tarifa>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // Cada entidad tiene su clase IEntityTypeConfiguration en Datos/Configuraciones.
        builder.ApplyConfigurationsFromAssembly(typeof(EnviaYaDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Dinero: decimal(10,2) en toda la base.
        configurationBuilder.Properties<decimal>().HavePrecision(10, 2);

        // Todas las fechas con hora se guardan y se leen como UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcConverter>();

        // Enums como texto: la base es legible ("EnReparto" en vez de 3) y reordenar
        // el enum no corrompe datos.
        configurationBuilder.Properties<EstadoEnvio>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoServicio>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<Zona>().HaveConversion<string>().HaveMaxLength(20);
    }
}
