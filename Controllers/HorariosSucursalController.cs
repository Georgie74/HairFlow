using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles="propietario,encargado")]
public sealed class HorariosSucursalController(HairFlowContext db,ManagementAccess access):Controller
{
    [HttpGet] public async Task<IActionResult> Index(int sucursalId,CancellationToken ct)
    {
        if(!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct))return NotFound();
        var hours=await new LogicalDeletionSchema(db).ReadyAsync(ct) ? db.Horariossucursal.FromSqlRaw("SELECT * FROM horariossucursal WHERE activo=1") : db.Horariossucursal;
        return View(await hours.AsNoTracking().Where(h=>h.IdSucursal==sucursalId).OrderBy(h=>h.DiaSemana).ToListAsync(ct));
    }
    [HttpGet] public async Task<IActionResult> Edit(int sucursalId,sbyte diaSemana=1,CancellationToken ct=default)
    {
        if(!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct))return NotFound();
        if(diaSemana<1||diaSemana>7)return BadRequest();
        var h=await db.Horariossucursal.AsNoTracking().SingleOrDefaultAsync(h=>h.IdSucursal==sucursalId&&h.DiaSemana==diaSemana,ct);
        return View(new AgendaForm{DiaSemana=diaSemana,Inicio=h?.HoraApertura??TimeSpan.FromHours(9),Fin=h?.HoraCierre??TimeSpan.FromHours(18)});
    }
    [HttpPost] public async Task<IActionResult> Edit(int sucursalId,AgendaForm f,CancellationToken ct)
    {
        if(!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct))return NotFound();
        if(f.Tipo!="horario")return BadRequest();
        if(!ModelState.IsValid)return View(f);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        var safety=new CalendarSafetyService(db,TimeProvider.System);
        await safety.LockAsync(sucursalId,null,ct);
        if(!await access.Branches(User).AnyAsync(s=>s.IdSucursal==sucursalId,ct))return NotFound();
        var h=await db.Horariossucursal.SingleOrDefaultAsync(h=>h.IdSucursal==sucursalId&&h.DiaSemana==f.DiaSemana,ct);
        if(h is null){h=new HorarioSucursal{IdSucursal=sucursalId,DiaSemana=f.DiaSemana};db.Horariossucursal.Add(h);}
        h.HoraApertura=f.Inicio;h.HoraCierre=f.Fin;access.Audit(User,"horariossucursal","guardar",sucursalId);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException ex)when(ex.InnerException is MySqlConnector.MySqlException{Number:1062}){db.ChangeTracker.Clear();ModelState.AddModelError("","El horario cambió. Actualiza la página.");return View(f);}
        if(!await safety.PreservesAppointmentsAsync(sucursalId,null,ct))
        {await tx.RollbackAsync(ct);db.ChangeTracker.Clear();ModelState.AddModelError("","El horario debe conservar cobertura de las citas pendientes y confirmadas.");return View(f);}
        await tx.CommitAsync(ct);
        return RedirectToAction(nameof(Index),new{sucursalId});
    }
}
