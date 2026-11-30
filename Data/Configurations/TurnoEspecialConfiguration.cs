using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class TurnoEspecialConfiguration : IEntityTypeConfiguration<TurnoEspecial>
{
    public void Configure(EntityTypeBuilder<TurnoEspecial> entity)
    {
        entity.ToTable("turnosespeciales");
        entity.HasKey(e => e.IdTurnoEspecial);
        entity.Property(e => e.IdTurnoEspecial).HasColumnName("idTurnoEspecial").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Fecha).HasColumnName("fecha").HasColumnType("date").IsRequired();
        entity.Property(e => e.HoraInicio).HasColumnName("horaInicio").HasColumnType("time").IsRequired();
        entity.Property(e => e.HoraFin).HasColumnName("horaFin").HasColumnType("time").IsRequired();
        entity.HasIndex(e => new { e.IdEmpleado, e.Fecha }).HasDatabaseName("empleadoFecha");
        entity.HasOne<Empleado>().WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict).HasConstraintName("turnosespeciales_ibfk_1");
    }
}
