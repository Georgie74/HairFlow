using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> entity)
    {
        entity.ToTable("productos");
        entity.HasKey(e => e.IdProducto);
        entity.Property(e => e.IdProducto).HasColumnName("idProducto").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdBarberia).HasColumnName("idBarberia").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
        entity.Property(e => e.Unidad).HasColumnName("unidad").HasColumnType("varchar(30)").IsRequired().HasMaxLength(30);
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => new { e.IdBarberia, e.Nombre }).HasDatabaseName("productoBarberia").IsUnique();
        entity.HasOne<Barberia>().WithMany().HasForeignKey(e => e.IdBarberia).OnDelete(DeleteBehavior.Restrict).HasConstraintName("productos_ibfk_1");
    }
}
