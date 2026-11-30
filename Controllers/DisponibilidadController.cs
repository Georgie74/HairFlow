using HairFlow.Data;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[AllowAnonymous]
public sealed class DisponibilidadController(HairFlowContext db,AvailabilityService availability) : Controller
{
    [HttpGet] public async Task<IActionResult> Index(DisponibilidadView f,CancellationToken ct)
    {
        f.Horas=null;
        if(!await db.Sucursales.AnyAsync(s=>s.IdSucursal==f.SucursalId&&s.Activo&&db.Barberias.Any(b=>b.IdBarberia==s.IdBarberia&&b.Activo),ct))return NotFound();
        f.Empleados=await db.Empleados.AsNoTracking().Where(e=>e.IdSucursal==f.SucursalId&&e.Activo).OrderBy(e=>e.Nombre).ToListAsync(ct);
        f.Ofertas=await (from o in db.Sucursalservicios join s in db.Servicios on o.IdServicio equals s.IdServicio join b in db.Sucursales on o.IdSucursal equals b.IdSucursal where o.IdSucursal==f.SucursalId&&o.Activo&&s.Activo&&s.IdBarberia==b.IdBarberia select new OfertaOpcion(o.IdSucursalServicio,s.Nombre,o.DuracionMinutos)).ToListAsync(ct);
        if(f.EmpleadoId!=0 || f.OfertaId!=0)
        {
            if(f.Fecha==default || !f.Empleados.Any(e=>e.IdEmpleado==f.EmpleadoId)||!f.Ofertas.Any(o=>o.Id==f.OfertaId))ModelState.AddModelError("","Selecciona empleado, servicio y fecha válidos.");
            if(ModelState.IsValid)f.Horas=await availability.FindAsync(f.SucursalId,f.EmpleadoId,f.OfertaId,f.Fecha,ct);
        }
        return View(f);
    }
}
