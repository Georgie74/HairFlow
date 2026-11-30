using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class PermisoConfiguration : IEntityTypeConfiguration<Permiso>
{
    public void Configure(EntityTypeBuilder<Permiso> entity)
    {
        entity.ToTable("permisos");
        entity.HasKey(e => e.IdPermiso);
        entity.Property(e => e.IdPermiso).HasColumnName("idPermiso").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        entity.Property(e => e.Descripcion).HasColumnName("descripcion").HasColumnType("varchar(200)").HasMaxLength(200);
        entity.HasIndex(e => e.Nombre).HasDatabaseName("nombre").IsUnique();
    }
}
