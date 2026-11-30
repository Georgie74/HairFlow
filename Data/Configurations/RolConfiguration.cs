using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> entity)
    {
        entity.ToTable("roles");
        entity.HasKey(e => e.IdRol);
        entity.Property(e => e.IdRol).HasColumnName("idRol").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(40)").IsRequired().HasMaxLength(40);
        entity.HasIndex(e => e.Nombre).HasDatabaseName("nombre").IsUnique();
    }
}
