using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class UsuarioRolConfiguration : IEntityTypeConfiguration<UsuarioRol>
{
    public void Configure(EntityTypeBuilder<UsuarioRol> entity)
    {
        entity.ToTable("usuarioroles");
        entity.HasKey(e => e.IdUsuarioRol);
        entity.Property(e => e.IdUsuarioRol).HasColumnName("idUsuarioRol").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdRol).HasColumnName("idRol").HasColumnType("int(11)").IsRequired();
        entity.HasIndex(e => new { e.IdUsuario, e.IdRol }).HasDatabaseName("usuarioRol").IsUnique();
        entity.HasIndex(e => e.IdRol).HasDatabaseName("idRol");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("usuarioroles_ibfk_1");
        entity.HasOne<Rol>().WithMany().HasForeignKey(e => e.IdRol).OnDelete(DeleteBehavior.Restrict).HasConstraintName("usuarioroles_ibfk_2");
    }
}
