using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class FavoritoConfiguration : IEntityTypeConfiguration<Favorito>
{
    public void Configure(EntityTypeBuilder<Favorito> entity)
    {
        entity.ToTable("favoritos");
        entity.HasKey(e => e.IdFavorito);
        entity.Property(e => e.IdFavorito).HasColumnName("idFavorito").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdBarberia).HasColumnName("idBarberia").HasColumnType("int(11)").IsRequired();
        entity.HasIndex(e => new { e.IdUsuario, e.IdBarberia }).HasDatabaseName("idUsuario").IsUnique();
        entity.HasIndex(e => e.IdBarberia).HasDatabaseName("idBarberia");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("favoritos_ibfk_1");
        entity.HasOne<Barberia>().WithMany().HasForeignKey(e => e.IdBarberia).OnDelete(DeleteBehavior.Restrict).HasConstraintName("favoritos_ibfk_2");
    }
}
