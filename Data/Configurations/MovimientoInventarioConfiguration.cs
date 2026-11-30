using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class MovimientoInventarioConfiguration : IEntityTypeConfiguration<MovimientoInventario>
{
    public void Configure(EntityTypeBuilder<MovimientoInventario> entity)
    {
        entity.ToTable("movimientosinventario");
        entity.HasKey(e => e.IdMovimiento);
        entity.Property(e => e.IdMovimiento).HasColumnName("idMovimiento").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdInventario).HasColumnName("idInventario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Tipo).HasColumnName("tipo").HasColumnType("enum('entrada','salida')").IsRequired();
        entity.Property(e => e.Cantidad).HasColumnName("cantidad").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Motivo).HasColumnName("motivo").HasColumnType("varchar(150)").HasMaxLength(150);
        entity.Property(e => e.Fecha).HasColumnName("fecha").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)");
        entity.HasIndex(e => e.IdInventario).HasDatabaseName("idInventario");
        entity.HasIndex(e => e.IdUsuario).HasDatabaseName("idUsuario");
        entity.HasOne<Inventario>().WithMany().HasForeignKey(e => e.IdInventario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("movimientosinventario_ibfk_1");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("movimientosinventario_ibfk_2");
    }
}
