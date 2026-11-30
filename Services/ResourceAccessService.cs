using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Services;

public sealed class ResourceAccessService(HairFlowContext db, TimeProvider clock)
{
    public IQueryable<Sucursal> Branches(ClaimsPrincipal user, string role)
    {
        int id = AccountService.UserId(user);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "America/La_Paz").DateTime);
        var branches = db.Sucursales.AsNoTracking().Where(s => s.Activo && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo));
        if (!user.IsInRole(role)) return branches.Where(_ => false);
        return role switch
        {
            "propietario" when user.HasClaim("permission", "administrarBarberias") => branches.Where(s => db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.IdPropietario == id)),
            "encargado" when user.HasClaim("permission", "administrarSucursal") => branches.Where(s => db.Encargadossucursal.Any(e => e.IdSucursal == s.IdSucursal && e.IdUsuario == id && e.Activo && e.FechaInicio <= today && (e.FechaFin == null || e.FechaFin >= today))),
            "empleado" when user.HasClaim("permission", "verMisTurnos") => branches.Where(s => db.Empleados.Any(e => e.IdSucursal == s.IdSucursal && e.IdUsuario == id && e.Activo)),
            _ => branches.Where(_ => false)
        };
    }

    // Read-only ownership scope keeps history reachable after a business/branch is deactivated.
    // Operational authorization must continue to use Appointments/Branches.
    public IQueryable<Cita> HistoricalAppointments(ClaimsPrincipal user, string role)
    {
        if (role != "propietario") return Appointments(user, role);
        var id = AccountService.UserId(user);
        var allowed = user.IsInRole(role) && user.HasClaim("permission", "administrarBarberias");
        return db.Citas.AsNoTracking().Where(c => allowed && db.Sucursalservicios.Any(o => o.IdSucursalServicio == c.IdSucursalServicio &&
            db.Sucursales.Any(s => s.IdSucursal == o.IdSucursal && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.IdPropietario == id))));
    }

    public IQueryable<Cita> Appointments(ClaimsPrincipal user, string role)
    {
        int id = AccountService.UserId(user);
        var appointments = db.Citas.AsNoTracking();
        if (!user.IsInRole(role)) return appointments.Where(_ => false);
        if (role == "cliente") return appointments.Where(c => c.IdUsuario == id);
        var branches = Branches(user, role).Select(s => s.IdSucursal);
        appointments = appointments.Where(c => db.Sucursalservicios.Any(ss => ss.IdSucursalServicio == c.IdSucursalServicio && branches.Contains(ss.IdSucursal)));
        if (role == "empleado") appointments = appointments.Where(c => db.Empleados.Any(e => e.IdEmpleado == c.IdEmpleado && e.IdUsuario == id && e.Activo));
        return appointments;
    }
}
