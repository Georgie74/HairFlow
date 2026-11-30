using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class RolPermisoConfiguration : IEntityTypeConfiguration<RolPermiso>
{
    public void Configure(EntityTypeBuilder<RolPermiso> entity)
    {
        entity.ToTable("rolpermisos");
        entity.HasKey(e => e.IdRolPermiso);
        entity.Property(e => e.IdRolPermiso).HasColumnName("idRolPermiso").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdRol).HasColumnName("idRol").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdPermiso).HasColumnName("idPermiso").HasColumnType("int(11)").IsRequired();
        entity.HasIndex(e => new { e.IdRol, e.IdPermiso }).HasDatabaseName("rolPermiso").IsUnique();
        entity.HasIndex(e => e.IdPermiso).HasDatabaseName("idPermiso");
        entity.HasOne<Rol>().WithMany().HasForeignKey(e => e.IdRol).OnDelete(DeleteBehavior.Restrict).HasConstraintName("rolpermisos_ibfk_1");
        entity.HasOne<Permiso>().WithMany().HasForeignKey(e => e.IdPermiso).OnDelete(DeleteBehavior.Restrict).HasConstraintName("rolpermisos_ibfk_2");
    }
}
