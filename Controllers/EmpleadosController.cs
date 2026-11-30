using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles="propietario,encargado")]
public sealed class EmpleadosController(HairFlowContext db, ManagementAccess access) : Controller
{
    [HttpGet] public async Task<IActionResult> Index(int sucursalId, CancellationToken ct)
    {
        if (!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct)) return NotFound();
        return View(await db.Empleados.AsNoTracking().Where(e=>e.IdSucursal==sucursalId).ToListAsync(ct));
    }
    [HttpGet] public async Task<IActionResult> Edit(int sucursalId, int? id, CancellationToken ct)
    {
        if (!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct)) return NotFound();
        var e=id.HasValue ? await db.Empleados.AsNoTracking().SingleOrDefaultAsync(e=>e.IdEmpleado==id && e.IdSucursal==sucursalId,ct):null;
        if(id.HasValue && e is null) return NotFound();
        return View(e is null ? new EmpleadoForm():new EmpleadoForm{Nombre=e.Nombre,Apellido=e.Apellido,Telefono=e.Telefono,Especialidad=e.Especialidad,Activo=e.Activo});
    }
    [HttpPost] public async Task<IActionResult> Edit(int sucursalId, int? id, EmpleadoForm form, CancellationToken ct)
    {
        if (!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct)) return NotFound();
        var e=id.HasValue ? await db.Empleados.SingleOrDefaultAsync(e=>e.IdEmpleado==id && e.IdSucursal==sucursalId,ct):null;
        if(id.HasValue && e is null) return NotFound();
        if(!ModelState.IsValid) return View(form);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(e is null){e=new Empleado{IdSucursal=sucursalId};db.Empleados.Add(e);}
        e.Nombre=form.Nombre.Trim(); e.Apellido=form.Apellido.Trim();e.Especialidad=form.Especialidad?.Trim();e.Telefono=form.Telefono?.Trim();e.Activo=form.Activo;
        await db.SaveChangesAsync(ct);access.Audit(User,"empleados","guardar",e.IdEmpleado);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return RedirectToAction(nameof(Index),new{sucursalId});
    }
}
