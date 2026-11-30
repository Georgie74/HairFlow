using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class PagoConfiguration : IEntityTypeConfiguration<Pago>
{
    public void Configure(EntityTypeBuilder<Pago> entity)
    {
        entity.ToTable("pagos");
        entity.HasKey(e => e.IdPago);
        entity.Property(e => e.IdPago).HasColumnName("idPago").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdCita).HasColumnName("idCita").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Monto).HasColumnName("monto").HasColumnType("decimal(10,2)").IsRequired().HasPrecision(10, 2);
        entity.Property(e => e.MetodoPago).HasColumnName("metodoPago").HasColumnType("enum('efectivo','qr','transferencia')").IsRequired();
        entity.Property(e => e.Estado).HasColumnName("estado").HasColumnType("enum('pendiente','confirmado','anulado','devuelto')").IsRequired().HasDefaultValueSql("'pendiente'");
        entity.Property(e => e.Referencia).HasColumnName("referencia").HasColumnType("varchar(100)").HasMaxLength(100);
        entity.Property(e => e.FechaPago).HasColumnName("fechaPago").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.HasIndex(e => e.Referencia).HasDatabaseName("referencia").IsUnique();
        entity.HasIndex(e => e.IdCita).HasDatabaseName("idCita");
        entity.HasOne<Cita>().WithMany().HasForeignKey(e => e.IdCita).OnDelete(DeleteBehavior.Restrict).HasConstraintName("pagos_ibfk_1");
    }
}
