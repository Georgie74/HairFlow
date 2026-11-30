using System.Data;
using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
namespace HairFlow.Services;

public sealed class ReservationService(HairFlowContext db, AvailabilityService availability, ResourceAccessService access, ManagementAccess audit, TimeProvider clock)
{
    public DateTime LocalNow => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "America/La_Paz").DateTime;
    public IQueryable<Cita> Visible(ClaimsPrincipal user)
    {
        var client=access.Appointments(user,"cliente").Select(c=>c.IdCita);
        var owner=access.HistoricalAppointments(user,"propietario").Select(c=>c.IdCita);
        var manager=access.Appointments(user,"encargado").Select(c=>c.IdCita);
        var worker=access.Appointments(user,"empleado").Select(c=>c.IdCita);
        return db.Citas.AsNoTracking().Where(c=>client.Contains(c.IdCita)||owner.Contains(c.IdCita)||manager.Contains(c.IdCita)||worker.Contains(c.IdCita));
    }
    public async Task<bool> CanManage(ClaimsPrincipal user,int id,CancellationToken ct) => await access.Appointments(user,"propietario").AnyAsync(c=>c.IdCita==id,ct) || await access.Appointments(user,"encargado").AnyAsync(c=>c.IdCita==id,ct);
    private async Task LockEmployee(int id,CancellationToken ct)
    {
        var branch = await db.Empleados.Where(e=>e.IdEmpleado==id).Select(e=>(int?)e.IdSucursal).SingleOrDefaultAsync(ct);
        if(branch.HasValue) await new CalendarSafetyService(db,clock).LockAsync(branch.Value,id,ct);
    }
    private static bool Conflict(Exception ex)=>ex is MySqlException {Number:1062 or 1213 or 1205 or 1644} || ex.InnerException is MySqlException {Number:1062 or 1213 or 1205 or 1644};
    private static bool Valid(ReservationForm f)=>System.ComponentModel.DataAnnotations.Validator.TryValidateObject(f,new(f),[],true);
    public static bool CanTransition(string state,string action)=> (state,action) switch
    {
        ("pendiente","confirmar" or "rechazar" or "cancelar")=>true,
        ("confirmada","cancelar" or "iniciar" or "finalizar")=>true,
        _=>false
    };
    private async Task AttributeHistory(int id,ClaimsPrincipal user,CancellationToken ct)
    {
        var row=await db.Historialestadoscita.Where(h=>h.IdCita==id).OrderByDescending(h=>h.IdHistorial).FirstOrDefaultAsync(ct);
        if(row is not null && row.IdUsuarioCambio is null)row.IdUsuarioCambio=AccountService.UserId(user);
    }
    public async Task<ReservationResult> CreateAsync(ClaimsPrincipal user,ReservationForm form,CancellationToken ct)
    {
        if(!user.IsInRole("cliente")||!user.HasClaim("permission","reservarCitas"))return new(null,"No tienes permiso para reservar.");
        if(!Valid(form)||form.Fecha.ToDateTime(TimeOnly.FromTimeSpan(form.Hora))<=LocalNow)return new(null,"Fecha u hora inválida.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        try
        {
            await LockEmployee(form.EmpleadoId,ct);
            var offer=(await db.Sucursalservicios.FromSqlInterpolated($"SELECT * FROM sucursalservicios WHERE idSucursalServicio={form.OfertaId} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
            var valid=offer is not null && offer.IdSucursal==form.SucursalId && offer.Activo && await db.Empleados.AnyAsync(e=>e.IdEmpleado==form.EmpleadoId&&e.IdSucursal==form.SucursalId&&e.Activo,ct)
                && await db.Sucursales.AnyAsync(b=>b.IdSucursal==form.SucursalId&&b.Activo&&db.Barberias.Any(shop=>shop.IdBarberia==b.IdBarberia&&shop.Activo)&&db.Servicios.Any(s=>s.IdServicio==offer.IdServicio&&s.IdBarberia==b.IdBarberia&&s.Activo),ct);
            if(!valid)return new(null,"La selección ya no está disponible.");
            var slots=await availability.FindAsync(form.SucursalId,form.EmpleadoId,form.OfertaId,form.Fecha,ct);
            if(!slots.Contains(form.Hora))
            {
                db.Solicitudesreserva.Add(new SolicitudReserva{IdUsuario=AccountService.UserId(user),IdSucursal=form.SucursalId,FechaSolicitud=LocalNow,Resultado="sinCupo"});
                await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(null,"Ese horario ya no está disponible. Consulta otra franja.");
            }
            var cita=new Cita{IdUsuario=AccountService.UserId(user),IdEmpleado=form.EmpleadoId,IdSucursalServicio=form.OfertaId,Fecha=form.Fecha,HoraInicio=form.Hora,HoraFin=form.Hora+TimeSpan.FromMinutes(offer!.DuracionMinutos),PrecioReservado=offer.Precio,Estado="pendiente",FechaCreacion=LocalNow};
            db.Citas.Add(cita);await db.SaveChangesAsync(ct);
            db.Solicitudesreserva.Add(new SolicitudReserva{IdUsuario=cita.IdUsuario,IdSucursal=form.SucursalId,FechaSolicitud=LocalNow,Resultado="reservada",IdCita=cita.IdCita});
            await AttributeHistory(cita.IdCita,user,ct);audit.Audit(user,"citas","solicitar",cita.IdCita);
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(cita.IdCita,null);
        }
        catch(Exception ex)when(Conflict(ex)){await tx.RollbackAsync(ct);db.ChangeTracker.Clear();return new(null,"El horario cambió o está ocupado. Consulta disponibilidad antes de reintentar.");}
    }
    public async Task<ReservationResult> ActAsync(ClaimsPrincipal user,int id,ReservationAction form,CancellationToken ct)
    {
        if(!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(form,new(form),[],true))return new(null,"Acción o motivo inválido.");
        var visible=await Visible(user).SingleOrDefaultAsync(c=>c.IdCita==id,ct);
        if(visible is null)return new(null,"No se encontró la cita autorizada.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        try
        {
            await LockEmployee(visible.IdEmpleado,ct);
            var cita=(await db.Citas.FromSqlInterpolated($"SELECT * FROM citas WHERE idCita={id} FOR UPDATE").ToListAsync(ct)).Single();
            if(!await Visible(user).AnyAsync(c=>c.IdCita==id,ct))return new(null,"El acceso cambió.");
            bool own=user.IsInRole("cliente")&&user.HasClaim("permission","reservarCitas")&&cita.IdUsuario==AccountService.UserId(user);
            bool manage=await CanManage(user,id,ct);
            bool worker=await access.Appointments(user,"empleado").AnyAsync(c=>c.IdCita==id,ct);
            if(!CanTransition(cita.Estado,form.Accion))return new(null,"El estado actual no permite esta acción.");
            var attention=await db.Atencionescita.SingleOrDefaultAsync(a=>a.IdCita==id,ct);
            var now=LocalNow;
            if(form.Accion is "confirmar" or "rechazar" or "cancelar")
            {
                if(!(manage || (own&&form.Accion=="cancelar")))return new(null,"No tienes permiso para esta acción.");
                if(attention is not null || cita.Fecha.ToDateTime(TimeOnly.FromTimeSpan(cita.HoraInicio))<=now)return new(null,"La cita ya comenzó o su horario pasó.");
                if(form.Accion=="confirmar")
                {
                    if(!await availability.CanConfirmAsync(cita,ct))return new(null,"La disponibilidad cambió. Revisa la agenda antes de confirmar.");
                    cita.Estado="confirmada";
                }
                else
                {
                    if(string.IsNullOrWhiteSpace(form.Motivo))return new(null,"Indica el motivo de cancelación o rechazo.");
                    cita.Estado="cancelada";cita.MotivoCancelacion=form.Motivo.Trim();cita.FechaCancelacion=now;
                }
            }
            else
            {
                if(!worker)return new(null,"Solo el empleado asignado puede registrar la atención.");
                if(form.Accion=="iniciar")
                {
                    if(attention is not null || cita.Fecha!=DateOnly.FromDateTime(now)||cita.HoraInicio>now.TimeOfDay)return new(null,"La atención no puede iniciarse todavía o ya fue registrada.");
                    if(await db.Atencionescita.AnyAsync(a=>a.FinReal==null&&db.Citas.Any(c=>c.IdCita==a.IdCita&&c.IdEmpleado==cita.IdEmpleado),ct))return new(null,"Finaliza tu atención en curso antes de iniciar otra.");
                    db.Atencionescita.Add(new AtencionCita{IdCita=id,InicioReal=now,Observacion=form.Motivo?.Trim()});
                }
                else
                {
                    if(attention is null||attention.FinReal is not null||now<=attention.InicioReal)return new(null,"No hay una atención abierta que pueda finalizarse.");
                    attention.FinReal=now;attention.Observacion=form.Motivo?.Trim()??attention.Observacion;cita.Estado="completada";
                }
            }
            var changed=db.Entry(cita).Property(c=>c.Estado).OriginalValue!=cita.Estado;
            await db.SaveChangesAsync(ct);
            if(changed)await AttributeHistory(id,user,ct);
            audit.Audit(user,"citas",form.Accion,id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(id,null);
        }
        catch(Exception ex)when(Conflict(ex)){await tx.RollbackAsync(ct);db.ChangeTracker.Clear();return new(null,"La cita cambió en otra solicitud. Actualiza su estado antes de reintentar.");}
    }
}
