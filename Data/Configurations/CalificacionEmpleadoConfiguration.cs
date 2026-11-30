using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class CalificacionEmpleadoConfiguration : IEntityTypeConfiguration<CalificacionEmpleado>
{
    public void Configure(EntityTypeBuilder<CalificacionEmpleado> entity)
    {
        entity.ToTable("calificacionesempleado");
        entity.HasKey(e => e.IdCalificacionEmpleado);
        entity.Property(e => e.IdCalificacionEmpleado).HasColumnName("idCalificacionEmpleado").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Puntuacion).HasColumnName("puntuacion").HasColumnType("tinyint(4)").IsRequired();
        entity.Property(e => e.Comentario).HasColumnName("comentario").HasColumnType("varchar(500)").HasMaxLength(500);
        entity.Property(e => e.FechaCalificacion).HasColumnName("fechaCalificacion").HasColumnType("datetime").HasDefaultValueSql("current_timestamp()");
        entity.HasIndex(e => e.IdCita).HasDatabaseName("idCita").IsUnique();
        entity.HasOne<Cita>().WithOne().HasForeignKey<CalificacionEmpleado>(e => e.IdCita).OnDelete(DeleteBehavior.Restrict).HasConstraintName("calificacionesempleado_ibfk_1");
    }
}
