using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class AuditoriaConfiguration : IEntityTypeConfiguration<Auditoria>
{
    public void Configure(EntityTypeBuilder<Auditoria> entity)
    {
        entity.ToTable("auditoria");
        entity.HasKey(e => e.IdAuditoria);
        entity.Property(e => e.IdAuditoria).HasColumnName("idAuditoria").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)");
        entity.Property(e => e.Tabla).HasColumnName("tabla").HasColumnType("varchar(60)").IsRequired().HasMaxLength(60);
        entity.Property(e => e.Accion).HasColumnName("accion").HasColumnType("varchar(30)").IsRequired().HasMaxLength(30);
        entity.Property(e => e.Detalle).HasColumnName("detalle").HasColumnType("varchar(255)").HasMaxLength(255);
        entity.Property(e => e.Fecha).HasColumnName("fecha").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.HasIndex(e => e.IdUsuario).HasDatabaseName("idUsuario");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("auditoria_ibfk_1");
    }
}
