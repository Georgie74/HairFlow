using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class EmpleadoConfiguration : IEntityTypeConfiguration<Empleado>
{
    public void Configure(EntityTypeBuilder<Empleado> entity)
    {
        entity.ToTable("empleados");
        entity.HasKey(e => e.IdEmpleado);
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        entity.Property(e => e.Apellido).HasColumnName("apellido").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        entity.Property(e => e.Especialidad).HasColumnName("especialidad").HasColumnType("varchar(100)").HasMaxLength(100);
        entity.Property(e => e.Telefono).HasColumnName("telefono").HasColumnType("varchar(20)").HasMaxLength(20);
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)");
        entity.HasIndex(e => e.IdUsuario).HasDatabaseName("idUsuario").IsUnique();
        entity.HasIndex(e => e.IdSucursal).HasDatabaseName("idSucursal");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("empleados_ibfk_1");
        entity.HasOne<Usuario>().WithOne().HasForeignKey<Empleado>(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fkEmpleadoUsuario");
    }
}
