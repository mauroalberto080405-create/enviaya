using EnviaYa.Core.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnviaYa.Infrastructure.Datos.Configuraciones;

public class EnvioConfiguracion : IEntityTypeConfiguration<Envio>
{
    public void Configure(EntityTypeBuilder<Envio> b)
    {
        b.Property(e => e.Codigo).HasMaxLength(14).IsRequired();
        b.HasIndex(e => e.Codigo).IsUnique();

        b.Property(e => e.RemitenteNombre).HasMaxLength(100).IsRequired();
        b.Property(e => e.RemitenteTelefono).HasMaxLength(20).IsRequired();
        b.Property(e => e.DestinatarioNombre).HasMaxLength(100).IsRequired();
        b.Property(e => e.DestinatarioTelefono).HasMaxLength(20).IsRequired();
        b.Property(e => e.DestinatarioEmail).HasMaxLength(256);
        b.Property(e => e.DireccionDestino).HasMaxLength(200).IsRequired();
        b.Property(e => e.RecibidoPor).HasMaxLength(100);
        b.Property(e => e.Observaciones).HasMaxLength(500);
        b.Property(e => e.PesoKg).HasPrecision(8, 2);

        // Índices para los filtros de la lista y el dashboard.
        b.HasIndex(e => e.Estado);
        b.HasIndex(e => e.FechaRegistro);

        // Restrict: borrar un distrito o usuario no debe borrar envíos en cascada.
        b.HasOne(e => e.Distrito).WithMany().HasForeignKey(e => e.DistritoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.Repartidor).WithMany().HasForeignKey(e => e.RepartidorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.CreadoPor).WithMany().HasForeignKey(e => e.CreadoPorId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(e => e.Eventos).WithOne(ev => ev.Envio).HasForeignKey(ev => ev.EnvioId).OnDelete(DeleteBehavior.Cascade);
    }
}
