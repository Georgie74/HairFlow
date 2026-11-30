using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class CalificacionConfiguration : IEntityTypeConfiguration<Calificacion>
{
    public void Configure(EntityTypeBuilder<Calificacion> entity)
    {
        entity.ToTable("calificaciones");
        entity.HasKey(e => e.IdCalificacion);
        entity.Property(e => e.IdCalificacion).HasColumnName("idCalificacion").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Puntuacion).HasColumnName("puntuacion").HasColumnType("tinyint(4)").IsRequired();
        entity.Property(e => e.Comentario).HasColumnName("comentario").HasColumnType("varchar(500)").HasMaxLength(500);
        entity.Property(e => e.FechaCalificacion).HasColumnName("fechaCalificacion").HasColumnType("datetime").HasDefaultValueSql("current_timestamp()");
        entity.HasIndex(e => e.IdCita).HasDatabaseName("idCita").IsUnique();
        entity.HasOne<Cita>().WithOne().HasForeignKey<Calificacion>(e => e.IdCita).OnDelete(DeleteBehavior.Restrict).HasConstraintName("calificaciones_ibfk_1");
    }
}
