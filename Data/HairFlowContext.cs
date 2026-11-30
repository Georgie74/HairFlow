using HairFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Data;

public sealed class HairFlowContext(DbContextOptions<HairFlowContext> options) : DbContext(options)
{
    public DbSet<AtencionCita> Atencionescita => Set<AtencionCita>();
    public DbSet<Auditoria> Auditoria => Set<Auditoria>();
    public DbSet<AusenciaEmpleado> Ausenciasempleado => Set<AusenciaEmpleado>();
    public DbSet<Barberia> Barberias => Set<Barberia>();
    public DbSet<Calificacion> Calificaciones => Set<Calificacion>();
    public DbSet<CalificacionEmpleado> Calificacionesempleado => Set<CalificacionEmpleado>();
    public DbSet<Cita> Citas => Set<Cita>();
    public DbSet<DescansoEmpleado> Descansosempleado => Set<DescansoEmpleado>();
    public DbSet<EmpleadoHabilidad> Empleadohabilidades => Set<EmpleadoHabilidad>();
    public DbSet<Empleado> Empleados => Set<Empleado>();
    public DbSet<EncargadoSucursal> Encargadossucursal => Set<EncargadoSucursal>();
    public DbSet<Favorito> Favoritos => Set<Favorito>();
    public DbSet<Habilidad> Habilidades => Set<Habilidad>();
    public DbSet<HistorialEstadoCita> Historialestadoscita => Set<HistorialEstadoCita>();
    public DbSet<HorarioEmpleado> Horarioempleado => Set<HorarioEmpleado>();
    public DbSet<HorarioSucursal> Horariossucursal => Set<HorarioSucursal>();
    public DbSet<Inventario> Inventario => Set<Inventario>();
    public DbSet<MovimientoInventario> Movimientosinventario => Set<MovimientoInventario>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<Permiso> Permisos => Set<Permiso>();
    public DbSet<Prediccion> Predicciones => Set<Prediccion>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<RolPermiso> Rolpermisos => Set<RolPermiso>();
    public DbSet<Servicio> Servicios => Set<Servicio>();
    public DbSet<Simulacion> Simulaciones => Set<Simulacion>();
    public DbSet<SolicitudReserva> Solicitudesreserva => Set<SolicitudReserva>();
    public DbSet<Sucursal> Sucursales => Set<Sucursal>();
    public DbSet<SucursalServicio> Sucursalservicios => Set<SucursalServicio>();
    public DbSet<TurnoEspecial> Turnosespeciales => Set<TurnoEspecial>();
    public DbSet<UsuarioRol> Usuarioroles => Set<UsuarioRol>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    private void RejectPhysicalDeletes()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries().Any(e => e.State == EntityState.Deleted))
            throw new InvalidOperationException("HairFlow no permite eliminar registros físicamente. Utiliza el flujo de desactivación autorizado.");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectPhysicalDeletes();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RejectPhysicalDeletes();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.UseCollation("utf8mb4_unicode_ci").HasCharSet("utf8mb4");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HairFlowContext).Assembly);
    }
}
