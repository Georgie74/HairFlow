using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class AusenciaEmpleadoConfiguration : IEntityTypeConfiguration<AusenciaEmpleado>
{
    public void Configure(EntityTypeBuilder<AusenciaEmpleado> entity)
    {
        entity.ToTable("ausenciasempleado");
        entity.HasKey(e => e.IdAusencia);
        entity.Property(e => e.IdAusencia).HasColumnName("idAusencia").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdEmpleado).HasColumnName("idEmpleado").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.FechaInicio).HasColumnName("fechaInicio").HasColumnType("date").IsRequired();
        entity.Property(e => e.FechaFin).HasColumnName("fechaFin").HasColumnType("date").IsRequired();
        entity.Property(e => e.Motivo).HasColumnName("motivo").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        entity.Property(e => e.Estado).HasColumnName("estado").HasColumnType("enum('pendiente','aprobada','rechazada')").IsRequired().HasDefaultValueSql("'pendiente'");
        entity.HasIndex(e => e.IdEmpleado).HasDatabaseName("idEmpleado");
        entity.HasOne<Empleado>().WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict).HasConstraintName("ausenciasempleado_ibfk_1");
    }
}
