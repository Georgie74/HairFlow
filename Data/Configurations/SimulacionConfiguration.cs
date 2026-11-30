using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class SimulacionConfiguration : IEntityTypeConfiguration<Simulacion>
{
    public void Configure(EntityTypeBuilder<Simulacion> entity)
    {
        entity.ToTable("simulaciones");
        entity.HasKey(e => e.IdSimulacion);
        entity.Property(e => e.IdSimulacion).HasColumnName("idSimulacion").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Metodo).HasColumnName("metodo").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
        entity.Property(e => e.Parametros).HasColumnName("parametros").HasColumnType("text").IsRequired();
        entity.Property(e => e.Resultado).HasColumnName("resultado").HasColumnType("decimal(12,4)").IsRequired().HasPrecision(12, 4);
        entity.Property(e => e.FechaSimulacion).HasColumnName("fechaSimulacion").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.HasIndex(e => e.IdUsuario).HasDatabaseName("idUsuario");
        entity.HasIndex(e => e.IdSucursal).HasDatabaseName("idSucursal");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict).HasConstraintName("simulaciones_ibfk_1");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("simulaciones_ibfk_2");
    }
}
