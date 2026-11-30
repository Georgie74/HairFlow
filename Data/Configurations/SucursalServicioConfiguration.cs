using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class SucursalServicioConfiguration : IEntityTypeConfiguration<SucursalServicio>
{
    public void Configure(EntityTypeBuilder<SucursalServicio> entity)
    {
        entity.ToTable("sucursalservicios");
        entity.HasKey(e => e.IdSucursalServicio);
        entity.Property(e => e.IdSucursalServicio).HasColumnName("idSucursalServicio").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdServicio).HasColumnName("idServicio").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Precio).HasColumnName("precio").HasColumnType("decimal(10,2)").IsRequired().HasPrecision(10, 2);
        entity.Property(e => e.DuracionMinutos).HasColumnName("duracionMinutos").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => new { e.IdSucursal, e.IdServicio }).HasDatabaseName("idSucursal").IsUnique();
        entity.HasIndex(e => e.IdServicio).HasDatabaseName("idServicio");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("sucursalservicios_ibfk_1");
        entity.HasOne<Servicio>().WithMany().HasForeignKey(e => e.IdServicio).OnDelete(DeleteBehavior.Restrict).HasConstraintName("sucursalservicios_ibfk_2");
    }
}
