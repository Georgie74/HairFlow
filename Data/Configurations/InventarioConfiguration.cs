using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class InventarioConfiguration : IEntityTypeConfiguration<Inventario>
{
    public void Configure(EntityTypeBuilder<Inventario> entity)
    {
        entity.ToTable("inventario");
        entity.HasKey(e => e.IdInventario);
        entity.Property(e => e.IdInventario).HasColumnName("idInventario").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdProducto).HasColumnName("idProducto").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Stock).HasColumnName("stock").HasColumnType("int(11)").IsRequired().HasDefaultValueSql("0");
        entity.Property(e => e.StockMinimo).HasColumnName("stockMinimo").HasColumnType("int(11)").IsRequired().HasDefaultValueSql("0");
        entity.HasIndex(e => new { e.IdSucursal, e.IdProducto }).HasDatabaseName("sucursalProducto").IsUnique();
        entity.HasIndex(e => e.IdProducto).HasDatabaseName("idProducto");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("inventario_ibfk_1");
        entity.HasOne<Producto>().WithMany().HasForeignKey(e => e.IdProducto).OnDelete(DeleteBehavior.Restrict).HasConstraintName("inventario_ibfk_2");
    }
}
