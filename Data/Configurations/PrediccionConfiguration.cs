using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class PrediccionConfiguration : IEntityTypeConfiguration<Prediccion>
{
    public void Configure(EntityTypeBuilder<Prediccion> entity)
    {
        entity.ToTable("predicciones");
        entity.HasKey(e => e.IdPrediccion);
        entity.Property(e => e.IdPrediccion).HasColumnName("idPrediccion").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.Metodo).HasColumnName("metodo").HasColumnType("enum('binomial','poisson','regresionLineal','empirica')").IsRequired();
        entity.Property(e => e.Indicador).HasColumnName("indicador").HasColumnType("varchar(60)").IsRequired().HasMaxLength(60);
        entity.Property(e => e.FechaCalculo).HasColumnName("fechaCalculo").HasColumnType("datetime").IsRequired().HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.PeriodoInicio).HasColumnName("periodoInicio").HasColumnType("date").IsRequired();
        entity.Property(e => e.PeriodoFin).HasColumnName("periodoFin").HasColumnType("date").IsRequired();
        entity.Property(e => e.ValorEstimado).HasColumnName("valorEstimado").HasColumnType("decimal(12,4)").IsRequired().HasPrecision(12, 4);
        entity.Property(e => e.ValorReal).HasColumnName("valorReal").HasColumnType("decimal(12,4)").HasPrecision(12, 4);
        entity.Property(e => e.Parametros).HasColumnName("parametros").HasColumnType("text");
        entity.Property(e => e.Interpretacion).HasColumnName("interpretacion").HasColumnType("varchar(500)").HasMaxLength(500);
        entity.HasIndex(e => new { e.IdSucursal, e.PeriodoInicio, e.PeriodoFin }).HasDatabaseName("sucursalPeriodo");
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("predicciones_ibfk_1");
    }
}
