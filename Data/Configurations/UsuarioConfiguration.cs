using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HairFlow.Data.Configurations;

public sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> entity)
    {
        entity.ToTable("usuarios");
        entity.HasKey(e => e.IdUsuario);
        entity.Property(e => e.IdUsuario).HasColumnName("idUsuario").HasColumnType("int(11)").IsRequired().ValueGeneratedOnAdd();
        entity.Property(e => e.Nombre).HasColumnName("nombre").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        entity.Property(e => e.Apellido).HasColumnName("apellido").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        entity.Property(e => e.Correo).HasColumnName("correo").HasColumnType("varchar(120)").IsRequired().HasMaxLength(120);
        entity.Property(e => e.Telefono).HasColumnName("telefono").HasColumnType("varchar(20)").HasMaxLength(20);
        entity.Property(e => e.Contrasena).HasColumnName("contrasena").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        entity.Property(e => e.Rol).HasColumnName("rol").HasColumnType("enum('cliente','propietario')").IsRequired().HasDefaultValueSql("'cliente'");
        entity.Property(e => e.FechaRegistro).HasColumnName("fechaRegistro").HasColumnType("datetime").HasDefaultValueSql("current_timestamp()");
        entity.Property(e => e.Activo).HasColumnName("activo").HasColumnType("tinyint(1)").IsRequired().HasDefaultValueSql("1").ValueGeneratedNever();
        entity.HasIndex(e => e.Correo).HasDatabaseName("correo").IsUnique();
    }
}
