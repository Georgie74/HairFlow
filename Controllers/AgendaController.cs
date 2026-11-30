using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize]
public sealed class AgendaController(HairFlowContext db,ManagementAccess access):Controller
{
    private async Task<bool> Manage(int empleadoId,CancellationToken ct){var branches=access.Branches(User).Select(s=>s.IdSucursal);return await db.Empleados.AnyAsync(e=>e.IdEmpleado==empleadoId&&branches.Contains(e.IdSucursal),ct);}
    [HttpGet] public async Task<IActionResult> Index(int empleadoId,CancellationToken ct)
    {
        var edit=await Manage(empleadoId,ct);var uid=AccountService.UserId(User);
        var e=await db.Empleados.AsNoTracking().SingleOrDefaultAsync(e=>e.IdEmpleado==empleadoId,ct);
        if(e is null || (!edit && !(User.IsInRole("empleado") && User.HasClaim("permission","verMisTurnos") && e.IdUsuario==uid && e.Activo && await db.Sucursales.AnyAsync(s=>s.IdSucursal==e.IdSucursal && s.Activo && db.Barberias.Any(b=>b.IdBarberia==s.IdBarberia && b.Activo),ct))))return NotFound();
        bool logical=await new LogicalDeletionSchema(db).ReadyAsync(ct);
        var hours=logical ? db.Horarioempleado.FromSqlRaw("SELECT * FROM horarioempleado WHERE activo=1") : db.Horarioempleado;
        var rests=logical ? db.Descansosempleado.FromSqlRaw("SELECT * FROM descansosempleado WHERE activo=1") : db.Descansosempleado;
        var shifts=logical ? db.Turnosespeciales.FromSqlRaw("SELECT * FROM turnosespeciales WHERE activo=1") : db.Turnosespeciales;
        return View(new AgendaView{Empleado=e,PuedeEditar=edit,Horarios=await hours.AsNoTracking().Where(h=>h.IdEmpleado==empleadoId).ToListAsync(ct),Descansos=await rests.AsNoTracking().Where(h=>h.IdEmpleado==empleadoId).ToListAsync(ct),Ausencias=await db.Ausenciasempleado.AsNoTracking().Where(h=>h.IdEmpleado==empleadoId).ToListAsync(ct),Especiales=await shifts.AsNoTracking().Where(h=>h.IdEmpleado==empleadoId).ToListAsync(ct)});
    }
    [HttpGet] public async Task<IActionResult> Mine(CancellationToken ct)
    {
        if(!User.IsInRole("empleado") || !User.HasClaim("permission","verMisTurnos"))return Forbid();
        var uid=AccountService.UserId(User);
        var rows=await db.Empleados.AsNoTracking().Where(e=>e.IdUsuario==uid && e.Activo && db.Sucursales.Any(s=>s.IdSucursal==e.IdSucursal && s.Activo && db.Barberias.Any(b=>b.IdBarberia==s.IdBarberia && b.Activo))).ToListAsync(ct);
        return View(rows);
    }
    [HttpGet,Authorize(Roles="propietario,encargado")] public async Task<IActionResult> Edit(int empleadoId,string tipo="horario",int? id=null,CancellationToken ct=default)
    {
        if(!await Manage(empleadoId,ct))return NotFound();
        if(tipo is not ("horario" or "descanso" or "ausencia" or "especial"))return BadRequest();
        var f=new AgendaForm{Tipo=tipo,Id=id};
        if(id.HasValue)switch(tipo)
        {
            case "horario":var h=await db.Horarioempleado.AsNoTracking().SingleOrDefaultAsync(x=>x.IdEmpleado==empleadoId&&x.IdHorarioEmpleado==id,ct);if(h is null)return NotFound();f.DiaSemana=h.DiaSemana;f.Inicio=h.HoraInicio;f.Fin=h.HoraFin;break;
            case "descanso":var d=await db.Descansosempleado.AsNoTracking().SingleOrDefaultAsync(x=>x.IdEmpleado==empleadoId&&x.IdDescanso==id,ct);if(d is null)return NotFound();f.Fecha=d.Fecha;f.Inicio=d.HoraInicio;f.Fin=d.HoraFin;break;
            case "especial":var t=await db.Turnosespeciales.AsNoTracking().SingleOrDefaultAsync(x=>x.IdEmpleado==empleadoId&&x.IdTurnoEspecial==id,ct);if(t is null)return NotFound();f.Fecha=t.Fecha;f.Inicio=t.HoraInicio;f.Fin=t.HoraFin;break;
            case "ausencia":var a=await db.Ausenciasempleado.AsNoTracking().SingleOrDefaultAsync(x=>x.IdEmpleado==empleadoId&&x.IdAusencia==id,ct);if(a is null)return NotFound();f.Fecha=a.FechaInicio;f.FechaFin=a.FechaFin;f.Motivo=a.Motivo;f.Estado=a.Estado;break;
        }
        return View(f);
    }
    [HttpPost,Authorize(Roles="propietario,encargado")] public async Task<IActionResult> Edit(int empleadoId,AgendaForm f,CancellationToken ct)
    {
        if(!await Manage(empleadoId,ct))return NotFound();
        if(!ModelState.IsValid)return View(f);
        var branch=await db.Empleados.Where(e=>e.IdEmpleado==empleadoId).Select(e=>e.IdSucursal).SingleAsync(ct);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        var safety=new CalendarSafetyService(db,TimeProvider.System);
        await safety.LockAsync(branch,empleadoId,ct);
        if(!await Manage(empleadoId,ct))return NotFound();
        switch(f.Tipo)
        {
            case "horario":
                var h=f.Id.HasValue ? await db.Horarioempleado.SingleOrDefaultAsync(h=>h.IdEmpleado==empleadoId&&h.IdHorarioEmpleado==f.Id,ct) : await db.Horarioempleado.SingleOrDefaultAsync(h=>h.IdEmpleado==empleadoId&&h.DiaSemana==f.DiaSemana,ct);
                if(f.Id.HasValue&&h is null)return NotFound();
                if(h is not null && h.DiaSemana!=f.DiaSemana){ModelState.AddModelError("", "Edita el horario del día correspondiente.");return View(f);}
                if(h is null){h=new HorarioEmpleado{IdEmpleado=empleadoId,DiaSemana=f.DiaSemana};db.Horarioempleado.Add(h);}h.HoraInicio=f.Inicio;h.HoraFin=f.Fin;break;
            case "descanso":
                var d=f.Id.HasValue?await db.Descansosempleado.SingleOrDefaultAsync(h=>h.IdEmpleado==empleadoId&&h.IdDescanso==f.Id,ct):null;
                if(f.Id.HasValue&&d is null)return NotFound();if(d is null){d=new DescansoEmpleado{IdEmpleado=empleadoId};db.Descansosempleado.Add(d);}d.Fecha=f.Fecha;d.HoraInicio=f.Inicio;d.HoraFin=f.Fin;break;
            case "especial":
                var t=f.Id.HasValue?await db.Turnosespeciales.SingleOrDefaultAsync(h=>h.IdEmpleado==empleadoId&&h.IdTurnoEspecial==f.Id,ct):null;
                if(f.Id.HasValue&&t is null)return NotFound();if(t is null){t=new TurnoEspecial{IdEmpleado=empleadoId};db.Turnosespeciales.Add(t);}t.Fecha=f.Fecha;t.HoraInicio=f.Inicio;t.HoraFin=f.Fin;break;
            case "ausencia":
                var a=f.Id.HasValue?await db.Ausenciasempleado.SingleOrDefaultAsync(h=>h.IdEmpleado==empleadoId&&h.IdAusencia==f.Id,ct):null;
                if(f.Id.HasValue&&a is null)return NotFound();if(a is null){a=new AusenciaEmpleado{IdEmpleado=empleadoId};db.Ausenciasempleado.Add(a);}a.FechaInicio=f.Fecha;a.FechaFin=f.FechaFin;a.Motivo=f.Motivo!.Trim();a.Estado=f.Estado;break;
            default:return BadRequest();
        }
        access.Audit(User,"empleados","modificarAgenda",empleadoId);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException ex)when(ex.InnerException is MySqlConnector.MySqlException{Number:1062}){db.ChangeTracker.Clear();ModelState.AddModelError("","La agenda cambió en otra solicitud. Consulta antes de reintentar.");return View(f);}
        if(!await safety.PreservesAppointmentsAsync(branch,empleadoId,ct))
        {await tx.RollbackAsync(ct);db.ChangeTracker.Clear();ModelState.AddModelError("","La agenda debe conservar cobertura de las citas pendientes y confirmadas.");return View(f);}
        await tx.CommitAsync(ct);
        return RedirectToAction(nameof(Index),new{empleadoId});
    }
}
