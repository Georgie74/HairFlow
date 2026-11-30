using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class DescansoEmpleadoConfiguration : IEntityTypeConfiguration<DescansoEmpleado>
{
    public void Configure(EntityTypeBuilder<DescansoEmpleado> entity)
    {
        entity.ToTable("descansosempleado");
        entity.HasKey(e => e.IdDescanso);
        entity.Property(e => e.IdDescanso).HasColumnName("idDescanso").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Fecha).HasColumnName("fecha").HasColumnType("date").IsRequired();
        entity.Property(e => e.HoraInicio).HasColumnName("horaInicio").HasColumnType("time").IsRequired();
        entity.Property(e => e.HoraFin).HasColumnName("horaFin").HasColumnType("time").IsRequired();
        entity.HasIndex(e => new { e.IdEmpleado, e.Fecha }).HasDatabaseName("empleadoFecha");
        entity.HasOne<Empleado>().WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict).HasConstraintName("descansosempleado_ibfk_1");
    }
}
