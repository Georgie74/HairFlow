using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class HabilidadConfiguration : IEntityTypeConfiguration<Habilidad>
{
    public void Configure(EntityTypeBuilder<Habilidad> entity)
    {
        entity.ToTable("habilidades");
        entity.HasKey(e => e.IdHabilidad);
        entity.Property(e => e.IdHabilidad).HasColumnName("idHabilidad").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        entity.HasIndex(e => e.Nombre).HasDatabaseName("nombre").IsUnique();
    }
}
