using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;

// Invoked only from CrudChecks after its isolated-database guards and synthetic setup.
internal static class ReservationChecks
{
    public static async Task RunAsync(string connection,ClaimsPrincipal client,ClaimsPrincipal secondClient,ClaimsPrincipal manager,
        ClaimsPrincipal employee,ClaimsPrincipal otherOwner,int branch,int worker,int offer,DateOnly date)
    {
        HairFlowContext Context()=>new(new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection,new MariaDbServerVersion(new Version(10,4,32))).Options);
        ReservationService Service(HairFlowContext db,TimeProvider clock)=>new(db,new(db,clock),new(db,clock),new(db,clock),clock);
        int checks=0;
        void Check(bool condition,string message){if(!condition)throw new Exception("Reservas aisladas: "+message);checks++;}
        ReservationForm Form(TimeSpan hour)=>new(){SucursalId=branch,EmpleadoId=worker,OfertaId=offer,Fecha=date,Hora=hour};
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<ReservationResult> Attempt(ClaimsPrincipal caller)
        {
            await using var db=Context();await gate.Task;
            return await Service(db,TimeProvider.System).CreateAsync(caller,Form(TimeSpan.FromHours(9)),default);
        }
        var first=Attempt(client);var second=Attempt(secondClient);gate.SetResult();
        var concurrent=await Task.WhenAll(first,second);
        Check(concurrent.Count(r=>r.Success)==1,"exactamente una reserva concurrente aceptada");
        int id=concurrent.Single(r=>r.Success).Id!.Value;
        if(concurrent[1].Success) client=secondClient;
        await using(var db=Context())
        {
            Check(await db.Citas.CountAsync(c=>c.IdEmpleado==worker&&c.Fecha==date&&c.HoraInicio==TimeSpan.FromHours(9)&&c.Estado!="cancelada")==1,"sin solapamiento persistido");
            Check(await db.Solicitudesreserva.AnyAsync(s=>s.IdCita==id&&s.Resultado=="reservada"),"solicitud vinculada");
            Check(await db.Citas.AnyAsync(c=>c.IdCita==id&&c.Estado=="pendiente"),"creación pendiente");
            Check(await db.Historialestadoscita.CountAsync(h=>h.IdCita==id)==1,"historia de trigger sin duplicado");
            Check(!await Service(db,TimeProvider.System).Visible(otherOwner).AnyAsync(c=>c.IdCita==id),"propietario ajeno no ve cita");
        }
        async Task<ReservationResult> Act(ClaimsPrincipal who,string action,TimeProvider? clock=null)
        {await using var db=Context();return await Service(db,clock??TimeProvider.System).ActAsync(who,id,new(){Accion=action,Motivo="Prueba sintética"},default);}
        Check(!(await Act(client,"confirmar")).Success,"cliente no confirma");
        Check(!(await Act(otherOwner,"cancelar")).Success,"propietario ajeno no cancela");
        // Preserve captured duration and price despite later changes to offer.
        decimal reservedPrice;TimeSpan reservedEnd;
        await using(var db=Context())
        {
            var c=await db.Citas.AsNoTracking().SingleAsync(c=>c.IdCita==id);reservedPrice=c.PrecioReservado;reservedEnd=c.HoraFin;
            var o=await db.Sucursalservicios.SingleAsync(o=>o.IdSucursalServicio==offer);o.Precio+=1;o.DuracionMinutos+=1;
            db.Descansosempleado.Add(new(){IdEmpleado=worker,Fecha=date,HoraInicio=TimeSpan.FromHours(9),HoraFin=TimeSpan.FromHours(10)});await db.SaveChangesAsync();
        }
        Check(!(await Act(manager,"confirmar")).Success,"descanso añadido impide confirmar");
        await using(var db=Context())
        {
            var pause=await db.Descansosempleado.SingleAsync(d=>d.IdEmpleado==worker&&d.Fecha==date&&d.HoraInicio==TimeSpan.FromHours(9));
            pause.HoraInicio=TimeSpan.FromHours(12);pause.HoraFin=TimeSpan.FromHours(13);
            db.Ausenciasempleado.Add(new(){IdEmpleado=worker,FechaInicio=date,FechaFin=date,Motivo="Prueba sintética",Estado="aprobada"});await db.SaveChangesAsync();
        }
        Check(!(await Act(manager,"confirmar")).Success,"ausencia añadida impide confirmar");
        await using(var db=Context())
        {
            var absence=await db.Ausenciasempleado.SingleAsync(a=>a.IdEmpleado==worker&&a.FechaInicio==date);absence.Estado="rechazada";await db.SaveChangesAsync();
        }
        Check((await Act(manager,"confirmar")).Success,"confirmación válida excluye cita propia");
        await using(var db=Context())
        {
            var c=await db.Citas.AsNoTracking().SingleAsync(c=>c.IdCita==id);
            Check(c.PrecioReservado==reservedPrice&&c.HoraFin==reservedEnd,"precio y duración originales intactos");
            var failed=await Service(db,TimeProvider.System).CreateAsync(client,Form(TimeSpan.FromHours(9)),default);
            Check(!failed.Success,"horario ocupado rechazado");
        }
        var start=new FixedClock(new DateTimeOffset(date.ToDateTime(new TimeOnly(9,1)),TimeSpan.FromHours(-4)));
        Check((await Act(employee,"iniciar",start)).Success,"inicio real autorizado");
        Check(!(await Act(employee,"iniciar",start)).Success,"doble inicio rechazado");
        var finish=new FixedClock(start.GetUtcNow().AddMinutes(30));
        Check((await Act(employee,"finalizar",finish)).Success,"finalización y estado atómicos");
        await using(var db=Context())
        {
            var a=await db.Atencionescita.SingleAsync(a=>a.IdCita==id);
            Check(a.FinReal-a.InicioReal==TimeSpan.FromMinutes(30),"duración real almacenada");
            Check(await db.Citas.AnyAsync(c=>c.IdCita==id&&c.Estado=="completada"),"completada persistida");
            Check(await db.Historialestadoscita.CountAsync(h=>h.IdCita==id)==3,"historia creación confirmación finalización");
        }
        Check(!(await Act(client,"cancelar")).Success,"histórico completado no cancelable");
        await using(var db=Context())
        {
            var created=await Service(db,TimeProvider.System).CreateAsync(client,Form(TimeSpan.FromHours(14)),default);
            Check(created.Success,"segunda cita válida");id=created.Id!.Value;
        }
        Check((await Act(client,"cancelar")).Success,"cliente cancela pendiente propia");
        await using(var db=Context())
        {
            Check(await db.Citas.AnyAsync(c=>c.IdCita==id&&c.Estado=="cancelada"&&c.FechaCancelacion!=null),"cancelación persistida sin borrar");
        }
        Console.WriteLine($"Reservas aisladas: {checks} comprobaciones aprobadas; datos sintéticos conservados.");
    }
    private sealed class FixedClock(DateTimeOffset instant):TimeProvider
    {public override DateTimeOffset GetUtcNow()=>instant.ToUniversalTime();}
}
