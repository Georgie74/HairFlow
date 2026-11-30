using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class HorarioEmpleadoConfiguration : IEntityTypeConfiguration<HorarioEmpleado>
{
    public void Configure(EntityTypeBuilder<HorarioEmpleado> entity)
    {
        entity.ToTable("horarioempleado");
        entity.HasKey(e => e.IdHorarioEmpleado);
        entity.Property(e => e.IdHorarioEmpleado).HasColumnName("idHorarioEmpleado").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.DiaSemana).HasColumnName("diaSemana").HasColumnType("tinyint(4)").IsRequired();
        entity.Property(e => e.HoraInicio).HasColumnName("horaInicio").HasColumnType("time").IsRequired();
        entity.Property(e => e.HoraFin).HasColumnName("horaFin").HasColumnType("time").IsRequired();
        entity.HasIndex(e => new { e.IdEmpleado, e.DiaSemana }).HasDatabaseName("idEmpleado").IsUnique();
        entity.HasOne<Empleado>().WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict).HasConstraintName("horarioempleado_ibfk_1");
    }
}
