using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles="propietario,encargado")]
public sealed class HabilidadesController(HairFlowContext db,ManagementAccess access,LogicalDeletionService? lifecycle=null):Controller
{
    private Task<bool> Allowed(int empleadoId,CancellationToken ct){var ids=access.Branches(User).Select(s=>s.IdSucursal);return db.Empleados.AnyAsync(e=>e.IdEmpleado==empleadoId&&ids.Contains(e.IdSucursal),ct);}
    private async Task Load(int empleadoId,HabilidadesForm f,CancellationToken ct)
    {
        f.Catalogo=await db.Habilidades.AsNoTracking().OrderBy(h=>h.Nombre).ToListAsync(ct);
        var links=await new LogicalDeletionSchema(db).ReadyAsync(ct) ? db.Empleadohabilidades.FromSqlRaw("SELECT * FROM empleadohabilidades WHERE activo=1") : db.Empleadohabilidades;
        f.Asignadas=await (from h in db.Habilidades join eh in links on h.IdHabilidad equals eh.IdHabilidad where eh.IdEmpleado==empleadoId select h).AsNoTracking().ToListAsync(ct);
    }
    [HttpGet] public async Task<IActionResult> Index(int empleadoId,CancellationToken ct)
    {if(!await Allowed(empleadoId,ct))return NotFound();var f=new HabilidadesForm();await Load(empleadoId,f,ct);return View(f);}
    [HttpPost] public async Task<IActionResult> Index(int empleadoId,HabilidadesForm f,CancellationToken ct)
    {
        if(!await Allowed(empleadoId,ct))return NotFound();
        if(f.IdHabilidad.HasValue==!string.IsNullOrWhiteSpace(f.Nombre))ModelState.AddModelError("","Selecciona una habilidad existente o escribe una nueva, no ambas.");
        if(!ModelState.IsValid){await Load(empleadoId,f,ct);return View(f);}
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var h=f.IdHabilidad.HasValue?await db.Habilidades.SingleOrDefaultAsync(h=>h.IdHabilidad==f.IdHabilidad,ct):await db.Habilidades.SingleOrDefaultAsync(h=>h.Nombre==f.Nombre!.Trim(),ct);
        if(f.IdHabilidad.HasValue&&h is null)return NotFound();
        if(h is null)
        {
            h=new Habilidad{Nombre=f.Nombre!.Trim()};db.Habilidades.Add(h);
            try{await db.SaveChangesAsync(ct);}catch(DbUpdateException ex)when(ex.InnerException is MySqlConnector.MySqlException{Number:1062})
            {await tx.RollbackAsync(ct);db.ChangeTracker.Clear();ModelState.AddModelError("", "Otra solicitud creó esta habilidad. Selecciónala en el catálogo.");await Load(empleadoId,f,ct);return View(f);}
        }
        var previous=await db.Empleadohabilidades.AsNoTracking().SingleOrDefaultAsync(e=>e.IdEmpleado==empleadoId && e.IdHabilidad==h.IdHabilidad,ct);
        if(previous is not null && await new LogicalDeletionSchema(db).ReadyAsync(ct))
        {
            await tx.RollbackAsync(ct); db.ChangeTracker.Clear();
            var result=await Lifecycle().ChangeAsync(User,new(){Tipo="habilidades",Id=previous.IdEmpleadoHabilidad,Activo=true,EstadoAnterior=false},ct);
            if(result.NotFound)return NotFound();
            if(!result.Success){ModelState.AddModelError("",result.Error!);await Load(empleadoId,f,ct);return View(f);}
            return RedirectToAction(nameof(Index),new{empleadoId});
        }
        if(!await db.Empleadohabilidades.AnyAsync(e=>e.IdEmpleado==empleadoId&&e.IdHabilidad==h.IdHabilidad,ct))
        {
            db.Empleadohabilidades.Add(new EmpleadoHabilidad{IdEmpleado=empleadoId,IdHabilidad=h.IdHabilidad});
            access.Audit(User,"empleadohabilidades","asignar",empleadoId);
            try{await db.SaveChangesAsync(ct);}catch(DbUpdateException ex)when(ex.InnerException is MySqlConnector.MySqlException{Number:1062})
            {await tx.RollbackAsync(ct);db.ChangeTracker.Clear();ModelState.AddModelError("","La habilidad ya está asignada. Actualiza la página.");await Load(empleadoId,f,ct);return View(f);}
        }
        await tx.CommitAsync(ct);return RedirectToAction(nameof(Index),new{empleadoId});
    }
    private LogicalDeletionService Lifecycle() => lifecycle ?? new(db,new(db,new PasswordVerifier()),access,TimeProvider.System);
    [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Remove(int empleadoId,int habilidadId,CancellationToken ct)
    {
        if(!await Allowed(empleadoId,ct))return NotFound();
        var link=await db.Empleadohabilidades.SingleOrDefaultAsync(e=>e.IdEmpleado==empleadoId&&e.IdHabilidad==habilidadId,ct);
        if(link is null)return NotFound();
        var result=await Lifecycle().ChangeAsync(User,new(){Tipo="habilidades",Id=link.IdEmpleadoHabilidad,Activo=false,EstadoAnterior=true},ct);
        if(result.NotFound)return NotFound();
        return result.Success ? RedirectToAction(nameof(Index),new{empleadoId}) : Conflict(result.Error);
    }
}
