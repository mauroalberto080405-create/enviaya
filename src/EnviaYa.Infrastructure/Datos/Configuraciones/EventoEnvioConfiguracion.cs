using EnviaYa.Core.Entidades;
using EnviaYa.Core.Reglas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnviaYa.Infrastructure.Datos.Configuraciones;

public class EventoEnvioConfiguracion : IEntityTypeConfiguration<EventoEnvio>
{
    public void Configure(EntityTypeBuilder<EventoEnvio> b)
    {
        b.ToTable("EventosEnvio");
        b.Property(e => e.Descripcion).HasMaxLength(ReglasEnvio.DescripcionMaxima).IsRequired();
        b.HasIndex(e => new { e.EnvioId, e.Fecha });
        b.HasOne(e => e.Usuario).WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
