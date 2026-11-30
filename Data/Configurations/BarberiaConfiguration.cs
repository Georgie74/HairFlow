using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class BarberiaConfiguration : IEntityTypeConfiguration<Barberia>
{
    public void Configure(EntityTypeBuilder<Barberia> entity)
    {
        entity.ToTable("barberias");
        entity.HasKey(e => e.IdBarberia);
        entity.Property(e => e.IdBarberia).HasColumnName("idBarberia").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdPropietario).HasColumnName("idPropietario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(100)").IsRequired().HasMaxLength(100);
        entity.Property(e => e.Descripcion).HasColumnName("descripcion").HasColumnType("varchar(255)").HasMaxLength(255);
        entity.Property(e => e.FechaRegistro).HasColumnName("fechaRegistro").HasColumnType("datetime").HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => e.IdPropietario).HasDatabaseName("idPropietario");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdPropietario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("barberias_ibfk_1");
    }
}
