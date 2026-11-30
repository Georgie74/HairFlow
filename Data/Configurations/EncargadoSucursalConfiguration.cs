using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class EncargadoSucursalConfiguration : IEntityTypeConfiguration<EncargadoSucursal>
{
    public void Configure(EntityTypeBuilder<EncargadoSucursal> entity)
    {
        entity.ToTable("encargadossucursal");
        entity.HasKey(e => e.IdEncargadoSucursal);
        entity.Property(e => e.IdEncargadoSucursal).HasColumnName("idEncargadoSucursal").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.FechaInicio).HasColumnName("fechaInicio").HasColumnType("date").IsRequired();
        entity.Property(e => e.FechaFin).HasColumnName("fechaFin").HasColumnType("date");
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => new { e.IdUsuario, e.IdSucursal }).HasDatabaseName("usuarioSucursal").IsUnique();
        entity.HasIndex(e => e.IdSucursal).HasDatabaseName("idSucursal");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("encargadossucursal_ibfk_1");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("encargadossucursal_ibfk_2");
    }
}
