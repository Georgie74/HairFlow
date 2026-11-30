using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class SolicitudReservaConfiguration : IEntityTypeConfiguration<SolicitudReserva>
{
    public void Configure(EntityTypeBuilder<SolicitudReserva> entity)
    {
        entity.ToTable("solicitudesreserva");
        entity.HasKey(e => e.IdSolicitud);
        entity.Property(e => e.IdSolicitud).HasColumnName("idSolicitud").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)");
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.FechaSolicitud).HasColumnName("fechaSolicitud").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.Resultado).HasColumnName("resultado").HasColumnType("enum('reservada','sinCupo','abandonada')").IsRequired();
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)");
        entity.HasIndex(e => new { e.IdSucursal, e.FechaSolicitud }).HasDatabaseName("sucursalFecha");
        entity.HasIndex(e => e.IdUsuario).HasDatabaseName("idUsuario");
        entity.HasIndex(e => e.IdCita).HasDatabaseName("idCita");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("solicitudesreserva_ibfk_1");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("solicitudesreserva_ibfk_2");
        entity.HasOne<Cita>().WithMany().HasForeignKey(e => e.IdCita).OnDelete(DeleteBehavior.Restrict).HasConstraintName("solicitudesreserva_ibfk_3");
    }
}
