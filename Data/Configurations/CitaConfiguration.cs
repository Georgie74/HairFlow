using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class CitaConfiguration : IEntityTypeConfiguration<Cita>
{
    public void Configure(EntityTypeBuilder<Cita> entity)
    {
        entity.ToTable("citas");
        entity.HasKey(e => e.IdCita);
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdSucursalServicio).HasColumnName("idSucursalServicio").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Fecha).HasColumnName("fecha").HasColumnType("date").IsRequired();
        entity.Property(e => e.HoraInicio).HasColumnName("horaInicio").HasColumnType("time").IsRequired();
        entity.Property(e => e.HoraFin).HasColumnName("horaFin").HasColumnType("time").IsRequired();
        entity.Property(e => e.PrecioReservado).HasColumnName("precioReservado").HasColumnType("decimal(10,2)").IsRequired().HasPrecision(10, 2);
        entity.Property(e => e.Estado).HasColumnName("estado").HasColumnType("enum('pendiente','confirmada','completada','cancelada')").IsRequired().HasDefaultValueSql("'pendiente'");
        entity.Property(e => e.FechaCreacion).HasColumnName("fechaCreacion").HasColumnType("datetime").HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.FechaCancelacion).HasColumnName("fechaCancelacion").HasColumnType("datetime");
        entity.Property(e => e.MotivoCancelacion).HasColumnName("motivoCancelacion").HasColumnType("varchar(200)").HasMaxLength(200);
        entity.HasIndex(e => e.IdUsuario).HasDatabaseName("idUsuario");
        entity.HasIndex(e => e.IdSucursalServicio).HasDatabaseName("idSucursalServicio");
        entity.HasIndex(e => new { e.Fecha, e.Estado }).HasDatabaseName("idxFechaEstado");
        entity.HasIndex(e => new { e.IdEmpleado, e.Fecha, e.HoraInicio }).HasDatabaseName("idxEmpleadoFecha");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("citas_ibfk_1");
        entity.HasOne<SucursalServicio>().WithMany().HasForeignKey(e => e.IdSucursalServicio).OnDelete(DeleteBehavior.Restrict).HasConstraintName("citas_ibfk_2");
        entity.HasOne<Empleado>().WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict).HasConstraintName("citas_ibfk_3");
    }
}
