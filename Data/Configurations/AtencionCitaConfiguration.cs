using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class AtencionCitaConfiguration : IEntityTypeConfiguration<AtencionCita>
{
    public void Configure(EntityTypeBuilder<AtencionCita> entity)
    {
        entity.ToTable("atencionescita");
        entity.HasKey(e => e.IdAtencion);
        entity.Property(e => e.IdAtencion).HasColumnName("idAtencion").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.InicioReal).HasColumnName("inicioReal").HasColumnType("datetime").IsRequired();
        entity.Property(e => e.FinReal).HasColumnName("finReal").HasColumnType("datetime");
        entity.Property(e => e.Observacion).HasColumnName("observacion").HasColumnType("varchar(200)").HasMaxLength(200);
        entity.HasIndex(e => e.IdCita).HasDatabaseName("idCita").IsUnique();
        entity.HasOne<Cita>().WithOne().HasForeignKey<AtencionCita>(e => e.IdCita).OnDelete(DeleteBehavior.Restrict).HasConstraintName("atencionescita_ibfk_1");
    }
}
