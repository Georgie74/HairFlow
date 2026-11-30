using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class SucursalConfiguration : IEntityTypeConfiguration<Sucursal>
{
    public void Configure(EntityTypeBuilder<Sucursal> entity)
    {
        entity.ToTable("sucursales");
        entity.HasKey(e => e.IdSucursal);
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdBarberia).HasColumnName("idBarberia").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
        entity.Property(e => e.Direccion).HasColumnName("direccion").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        entity.Property(e => e.Zona).HasColumnName("zona").HasColumnType("varchar(100)").HasMaxLength(100);
        entity.Property(e => e.Ciudad).HasColumnName("ciudad").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80).HasDefaultValueSql("'La Paz'");
        entity.Property(e => e.Latitud).HasColumnName("latitud").HasColumnType("decimal(10,7)").HasPrecision(10, 7);
        entity.Property(e => e.Longitud).HasColumnName("longitud").HasColumnType("decimal(10,7)").HasPrecision(10, 7);
        entity.Property(e => e.Telefono).HasColumnName("telefono").HasColumnType("varchar(20)").HasMaxLength(20);
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => e.IdBarberia).HasDatabaseName("idBarberia");
        entity.HasOne<Barberia>().WithMany().HasForeignKey(e => e.IdBarberia).OnDelete(DeleteBehavior.Restrict).HasConstraintName("sucursales_ibfk_1");
    }
}
