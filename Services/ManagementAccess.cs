using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Services;
public sealed class ManagementAccess(HairFlowContext db, TimeProvider clock)
{
    public IQueryable<Barberia> Businesses(ClaimsPrincipal user)
    {
        int id = AccountService.UserId(user);
        bool allowed = user.IsInRole("propietario") && user.HasClaim("permission", "administrarBarberias");
        return db.Barberias.Where(b => allowed && b.IdPropietario == id);
    }
    public IQueryable<Sucursal> Branches(ClaimsPrincipal user)
    {
        int id = AccountService.UserId(user);
        bool manager = user.IsInRole("encargado") && user.HasClaim("permission", "administrarSucursal");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "America/La_Paz").DateTime);
        var owned = Businesses(user).Select(b => b.IdBarberia);
        return db.Sucursales.Where(s => owned.Contains(s.IdBarberia) || (manager && s.Activo && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo) && db.Encargadossucursal.Any(e => e.IdSucursal == s.IdSucursal && e.IdUsuario == id && e.Activo && e.FechaInicio <= today && (e.FechaFin == null || e.FechaFin >= today))));
    }
    public void Audit(ClaimsPrincipal user, string table, string action, int id, string? detail = null)
        => db.Auditoria.Add(new Auditoria { IdUsuario = AccountService.UserId(user), Tabla = table, Accion = action, Detalle = detail ?? $"Recurso {id}" });
}
