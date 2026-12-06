using EnviaYa.Core.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnviaYa.Infrastructure.Datos.Configuraciones;

public class DistritoConfiguracion : IEntityTypeConfiguration<Distrito>
{
    public void Configure(EntityTypeBuilder<Distrito> b)
    {
        b.Property(d => d.Nombre).HasMaxLength(60).IsRequired();
        b.HasIndex(d => d.Nombre).IsUnique();
        // Datos de referencia: viajan dentro de la migración.
        b.HasData(DatosReferencia.Distritos);
    }
}

public class TarifaConfiguracion : IEntityTypeConfiguration<Tarifa>
{
    public void Configure(EntityTypeBuilder<Tarifa> b)
    {
        // Una sola tarifa por zona y servicio.
        b.HasIndex(t => new { t.Zona, t.TipoServicio }).IsUnique();
        b.HasData(DatosReferencia.Tarifas);
    }
}

public class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.Property(u => u.NombreCompleto).HasMaxLength(100).IsRequired();
    }
}
