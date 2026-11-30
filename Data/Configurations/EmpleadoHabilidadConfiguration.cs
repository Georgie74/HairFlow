using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class EmpleadoHabilidadConfiguration : IEntityTypeConfiguration<EmpleadoHabilidad>
{
    public void Configure(EntityTypeBuilder<EmpleadoHabilidad> entity)
    {
        entity.ToTable("empleadohabilidades");
        entity.HasKey(e => e.IdEmpleadoHabilidad);
        entity.Property(e => e.IdEmpleadoHabilidad).HasColumnName("idEmpleadoHabilidad").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdHabilidad).HasColumnName("idHabilidad").HasColumnType("int(11)").IsRequired();
        entity.HasIndex(e => new { e.IdEmpleado, e.IdHabilidad }).HasDatabaseName("empleadoHabilidad").IsUnique();
        entity.HasIndex(e => e.IdHabilidad).HasDatabaseName("idHabilidad");
        entity.HasOne<Empleado>().WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict).HasConstraintName("empleadohabilidades_ibfk_1");
        entity.HasOne<Habilidad>().WithMany().HasForeignKey(e => e.IdHabilidad).OnDelete(DeleteBehavior.Restrict).HasConstraintName("empleadohabilidades_ibfk_2");
    }
}
