using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class HorarioSucursalConfiguration : IEntityTypeConfiguration<HorarioSucursal>
{
    public void Configure(EntityTypeBuilder<HorarioSucursal> entity)
    {
        entity.ToTable("horariossucursal");
        entity.HasKey(e => e.IdHorario);
        entity.Property(e => e.IdHorario).HasColumnName("idHorario").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.IdSucursal).HasColumnName("idSucursal").HasColumnType("int(11)").IsRequired();
        entity.Property(e => e.DiaSemana).HasColumnName("diaSemana").HasColumnType("tinyint(4)").IsRequired();
        entity.Property(e => e.HoraApertura).HasColumnName("horaApertura").HasColumnType("time").IsRequired();
        entity.Property(e => e.HoraCierre).HasColumnName("horaCierre").HasColumnType("time").IsRequired();
        entity.HasIndex(e => new { e.IdSucursal, e.DiaSemana }).HasDatabaseName("idSucursal").IsUnique();
        entity.HasOne<Sucursal>().WithMany().HasForeignKey(e => e.IdSucursal).OnDelete(DeleteBehavior.Restrict).HasConstraintName("horariossucursal_ibfk_1");
    }
}
