using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class HistorialEstadoCitaConfiguration : IEntityTypeConfiguration<HistorialEstadoCita>
{
    public void Configure(EntityTypeBuilder<HistorialEstadoCita> entity)
    {
        entity.ToTable("historialestadoscita");
        entity.HasKey(e => e.IdHistorial);
        entity.Property(e => e.IdHistorial).HasColumnName("idHistorial").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.EstadoAnterior).HasColumnName("estadoAnterior").HasColumnType("varchar(20)").HasMaxLength(20);
        entity.Property(e => e.EstadoNuevo).HasColumnName("estadoNuevo").HasColumnType("varchar(20)").IsRequired().HasMaxLength(20);
        entity.Property(e => e.IdUsuarioCambio).HasColumnName("idUsuarioCambio").HasColumnType("int(11)");
        entity.Property(e => e.FechaCambio).HasColumnName("fechaCambio").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.Motivo).HasColumnName("motivo").HasColumnType("varchar(200)").HasMaxLength(200);
        entity.HasIndex(e => e.IdCita).HasDatabaseName("idCita");
        entity.HasIndex(e => e.IdUsuarioCambio).HasDatabaseName("idUsuarioCambio");
        entity.HasOne<Cita>().WithMany().HasForeignKey(e => e.IdCita).OnDelete(DeleteBehavior.Restrict).HasConstraintName("historialestadoscita_ibfk_1");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuarioCambio).OnDelete(DeleteBehavior.Restrict).HasConstraintName("historialestadoscita_ibfk_2");
    }
}
