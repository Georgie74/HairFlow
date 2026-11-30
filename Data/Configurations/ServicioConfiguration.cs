using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class ServicioConfiguration : IEntityTypeConfiguration<Servicio>
{
    public void Configure(EntityTypeBuilder<Servicio> entity)
    {
        entity.ToTable("servicios");
        entity.HasKey(e => e.IdServicio);
        entity.Property(e => e.IdServicio).HasColumnName("idServicio").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdBarberia).HasColumnName("idBarberia").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
        entity.Property(e => e.Descripcion).HasColumnName("descripcion").HasColumnType("varchar(255)").HasMaxLength(255);
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => e.IdBarberia).HasDatabaseName("idBarberia");
        entity.HasOne<Barberia>().WithMany().HasForeignKey(e => e.IdBarberia).OnDelete(DeleteBehavior.Restrict).HasConstraintName("servicios_ibfk_1");
    }
}
