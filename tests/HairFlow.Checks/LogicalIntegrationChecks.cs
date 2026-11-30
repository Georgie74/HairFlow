using System.Security.Claims;
using System.Text.Json;
using HairFlow.Controllers;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class LogicalIntegrationChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var cs = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new Exception("Falta configuración."))
        { Database="hairflow_bajas_test_20261123",AllowUserVariables=true,UseAffectedRows=false };
        // No se abre conexión a la base normal ni a bddtproy_test. Solo se reutiliza el acceso local.
        HairFlowContext Context()=>new(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(cs.ConnectionString,new MariaDbServerVersion(new Version(10,4,32))).Options);
        LogicalDeletionService Service(HairFlowContext d)=>new(d,new(d,new PasswordVerifier()),new(d,TimeProvider.System),TimeProvider.System);
        var passed=new List<string>();
        void Check(bool value,string name){if(!value)throw new Exception(name);passed.Add(name);Console.WriteLine("OK: "+name);}
        await using var setup=Context();
        await setup.Database.OpenConnectionAsync();
        await using(var c=setup.Database.GetDbConnection().CreateCommand()){c.CommandText="SELECT DATABASE()";Check(Convert.ToString(await c.ExecuteScalarAsync())=="hairflow_bajas_test_20261123","Destino aislado confirmado antes de escribir");}
        Check(await new LogicalDeletionSchema(setup).ReadyAsync(default),"Esquema migrado disponible");
        string tag="bajas-"+Guid.NewGuid().ToString("N")[..10];
        string password=Guid.NewGuid().ToString("N");
        string hash=BCrypt.Net.BCrypt.HashPassword(password);
        async Task<Usuario> User(string role)
        {
            var u=new Usuario{Nombre=tag,Apellido=role,Correo=$"{role}-{Guid.NewGuid():N}@example.invalid",Contrasena=hash,Rol="cliente",Activo=true};
            setup.Usuarios.Add(u);await setup.SaveChangesAsync();
            setup.Usuarioroles.Add(new(){IdUsuario=u.IdUsuario,IdRol=await setup.Roles.Where(r=>r.Nombre==role).Select(r=>r.IdRol).SingleAsync()});await setup.SaveChangesAsync();return u;
        }
        var owner=await User("propietario");var other=await User("propietario");var manager=await User("encargado");var worker=await User("empleado");var client=await User("cliente");var stranger=await User("cliente");
        var shop=new Barberia{IdPropietario=owner.IdUsuario,Nombre=tag,Activo=true};var otherShop=new Barberia{IdPropietario=other.IdUsuario,Nombre=tag+"-ajena",Activo=true};
        setup.Barberias.AddRange(shop,otherShop);await setup.SaveChangesAsync();
        var branch=new Sucursal{IdBarberia=shop.IdBarberia,Nombre=tag,Direccion="Sintética",Ciudad="Ensayo",Activo=true};
        var otherBranch=new Sucursal{IdBarberia=otherShop.IdBarberia,Nombre=tag,Direccion="Sintética",Ciudad="Ensayo",Activo=true};
        setup.Sucursales.AddRange(branch,otherBranch);await setup.SaveChangesAsync();
        var employee=new Empleado{IdSucursal=branch.IdSucursal,Nombre=tag,Apellido="Empleado",IdUsuario=worker.IdUsuario,Activo=true};
        var skill=new Habilidad{Nombre=tag};var svc=new Servicio{IdBarberia=shop.IdBarberia,Nombre="Corte "+tag,Activo=true};
        setup.Empleados.Add(employee);setup.Habilidades.Add(skill);setup.Servicios.Add(svc);
        setup.Encargadossucursal.Add(new(){IdUsuario=manager.IdUsuario,IdSucursal=branch.IdSucursal,FechaInicio=new(2020,1,1),Activo=true});await setup.SaveChangesAsync();
        var offer=new SucursalServicio{IdSucursal=branch.IdSucursal,IdServicio=svc.IdServicio,Precio=50,DuracionMinutos=30,Activo=true};
        var hours=new HorarioEmpleado{IdEmpleado=employee.IdEmpleado,DiaSemana=1,HoraInicio=TimeSpan.FromHours(8),HoraFin=TimeSpan.FromHours(18)};
        var opening=new HorarioSucursal{IdSucursal=branch.IdSucursal,DiaSemana=1,HoraApertura=TimeSpan.FromHours(8),HoraCierre=TimeSpan.FromHours(21)};
        var foreignOpening=new HorarioSucursal{IdSucursal=otherBranch.IdSucursal,DiaSemana=1,HoraApertura=TimeSpan.FromHours(8),HoraCierre=TimeSpan.FromHours(21)};
        var rest=new DescansoEmpleado{IdEmpleado=employee.IdEmpleado,Fecha=new(2030,1,7),HoraInicio=TimeSpan.FromHours(12),HoraFin=TimeSpan.FromHours(13)};
        var shift=new TurnoEspecial{IdEmpleado=employee.IdEmpleado,Fecha=new(2030,1,7),HoraInicio=TimeSpan.FromHours(19),HoraFin=TimeSpan.FromHours(20)};
        var link=new EmpleadoHabilidad{IdEmpleado=employee.IdEmpleado,IdHabilidad=skill.IdHabilidad};
        var favorite=new Favorito{IdUsuario=client.IdUsuario,IdBarberia=shop.IdBarberia};
        setup.AddRange(offer,hours,opening,foreignOpening,rest,shift,link,favorite);await setup.SaveChangesAsync();
        var historical=new Cita{IdUsuario=client.IdUsuario,IdEmpleado=employee.IdEmpleado,IdSucursalServicio=offer.IdSucursalServicio,Fecha=new(2020,1,6),HoraInicio=TimeSpan.FromHours(8),HoraFin=TimeSpan.FromHours(8.5),PrecioReservado=37.50m,Estado="completada"};
        setup.Citas.Add(historical);await setup.SaveChangesAsync();
        var rating=new Calificacion{IdCita=historical.IdCita,Puntuacion=5,Comentario="Ensayo sintético"};
        var employeeRating=new CalificacionEmpleado{IdCita=historical.IdCita,Puntuacion=4,Comentario="Ensayo sintético"};
        setup.AddRange(rating,employeeRating);await setup.SaveChangesAsync();
        async Task<ClaimsPrincipal> Principal(Usuario u)=> (await new AccountService(setup,new PasswordVerifier()).PrincipalAsync(u,default))!;
        var ownerP=await Principal(owner);var otherP=await Principal(other);var managerP=await Principal(manager);var workerP=await Principal(worker);var clientP=await Principal(client);var strangerP=await Principal(stranger);
        var items=new (string Kind,int Id,ClaimsPrincipal Caller)[]{("habilidades",link.IdEmpleadoHabilidad,ownerP),("favoritos",favorite.IdFavorito,clientP),("horarios",hours.IdHorarioEmpleado,ownerP),("apertura",opening.IdHorario,managerP),("descansos",rest.IdDescanso,managerP),("turnos",shift.IdTurnoEspecial,ownerP),("calificaciones",rating.IdCalificacion,clientP),("calificacionesempleado",employeeRating.IdCalificacionEmpleado,managerP)};
        async Task<LogicalChangeResult> Change(ClaimsPrincipal who,string kind,int id,bool active,string? reason="Ensayo autorizado")
        {
            await using var d=Context();
            return await Service(d).ChangeAsync(who,new(){Tipo=kind,Id=id,Activo=active,EstadoAnterior=!active,Motivo=reason},default);
        }
        foreach(var (kind,id,caller) in items)
        {
            Check((await Change(caller,kind,id,false)).Success,"Baja persistida: "+kind);
            await using(var d=Context())
            {
                var row=await Service(d).FindAsync(caller,kind,id,default);
                Check(row is {Active:false} && row.Id==id,"Misma identidad inactiva: "+kind);
                string table=kind switch{"habilidades"=>"empleadohabilidades","horarios"=>"horarioempleado","apertura"=>"horariossucursal","descansos"=>"descansosempleado","turnos"=>"turnosespeciales",_=>kind};
                string prefix=$"ID={id};";
                Check(await d.Auditoria.AnyAsync(a=>a.Tabla==table && a.Detalle!=null && a.Detalle.StartsWith(prefix) && a.Detalle.Contains("True->False") && a.Accion=="bajaLogica" && a.IdUsuario==AccountService.UserId(caller)),"Auditoría persistida con identidad y transición: "+kind);
                if(kind=="calificacionesempleado") Check(!await new LogicalDeletionSchema(d).VisibleEmployeeRatings().AnyAsync(r=>r.IdCalificacionEmpleado==id),"Filtro visible de calificación de empleado");
                int count=await d.Auditoria.CountAsync(a=>a.IdUsuario==AccountService.UserId(caller)&&a.Accion=="bajaLogica");
                Check((await Service(d).ChangeAsync(caller,new(){Tipo=kind,Id=id,Activo=false,EstadoAnterior=true,Motivo="Repetición"},default)).Success,"Repetición segura: "+kind);
                Check(await d.Auditoria.CountAsync(a=>a.IdUsuario==AccountService.UserId(caller)&&a.Accion=="bajaLogica")==count,"Sin auditoría duplicada: "+kind);
            }
            Check((await Change(caller,kind,id,true)).Success,"Reactivación persistida: "+kind);
            await using(var d=Context()) Check((await Service(d).FindAsync(caller,kind,id,default)) is {Active:true},"Estado restaurado: "+kind);
        }
        Check(!(await Change(otherP,"horarios",hours.IdHorarioEmpleado,false)).Success,"Propietario ajeno denegado");
        Check(!(await Change(managerP,"apertura",foreignOpening.IdHorario,false)).Success,"Encargado de otra sucursal denegado");
        Check(!(await Change(workerP,"horarios",hours.IdHorarioEmpleado,false)).Success,"Empleado no administra agenda");
        Check(!(await Change(workerP,"calificaciones",rating.IdCalificacion,false)).Success,"Empleado no modera");
        Check(!(await Change(strangerP,"favoritos",favorite.IdFavorito,false)).Success,"Favorito de otro cliente denegado");
        Check(!(await Change(strangerP,"calificaciones",rating.IdCalificacion,false)).Success,"Calificación de otro cliente denegada");
        Check(!(await Change(ownerP,"calificaciones",rating.IdCalificacion,false,null)).Success,"Moderación sin motivo rechazada");
        Check((await Change(ownerP,"calificaciones",rating.IdCalificacion,false)).Success,"Propietario autorizado modera");
        await using(var d=Context())
        {
            var catalog=await new CatalogService(d).Query(new()).SingleAsync(s=>s.Id==shop.IdBarberia);
            var map=await new CatalogService(d).GetMapBranchesAsync(new(){Texto=tag},default);
            Check(map.Single(b=>b.IdSucursal==branch.IdSucursal).Opiniones==0,"Mapa excluye calificación oculta");
            Check(catalog.Opiniones==0 && catalog.Calificacion is null,"Calificación oculta no contribuye a promedio ni denominador");
            Check(await d.Calificaciones.AnyAsync(r=>r.IdCalificacion==rating.IdCalificacion && r.Puntuacion==5 && r.Comentario=="Ensayo sintético"),"Comentario y puntuación conservados");
        }
        Check((await Change(clientP,"calificaciones",rating.IdCalificacion,true)).Success,"Autor restaura con motivo");
        // Caso pendiente anterior: una oferta existente no puede activarse con servicio inactivo.
        await using(var d=Context())
        {
            var s=await d.Servicios.SingleAsync(s=>s.IdServicio==svc.IdServicio);s.Activo=false;await d.SaveChangesAsync();
            var c=new OfertasController(d,new(d,TimeProvider.System)){ControllerContext=new(){HttpContext=new DefaultHttpContext{User=ownerP}}};
            Check(await c.Edit(branch.IdSucursal,offer.IdSucursalServicio,new(){IdServicio=svc.IdServicio,Precio=60,DuracionMinutos=40,Activo=true},default) is ViewResult && !c.ModelState.IsValid,"Oferta con servicio inactivo rechazada");
            d.ChangeTracker.Clear();
            Check(await d.Sucursalservicios.AnyAsync(o=>o.IdSucursalServicio==offer.IdSucursalServicio&&o.Precio==50&&o.DuracionMinutos==30),"Oferta rechazada no cambia precio ni duración");
            s=await d.Servicios.SingleAsync(s=>s.IdServicio==svc.IdServicio);s.Activo=true;await d.SaveChangesAsync();
        }
        int appointmentId;
        await using(var d=Context())
        {
            var c=new Cita{IdUsuario=client.IdUsuario,IdEmpleado=employee.IdEmpleado,IdSucursalServicio=offer.IdSucursalServicio,Fecha=new(2030,1,7),HoraInicio=TimeSpan.FromHours(10),HoraFin=TimeSpan.FromHours(10.5),PrecioReservado=50,Estado="pendiente"};d.Citas.Add(c);await d.SaveChangesAsync();appointmentId=c.IdCita;
        }
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<LogicalChangeResult> Disable(){await gate.Task;return await Change(ownerP,"horarios",hours.IdHorarioEmpleado,false);}
        async Task<ReservationResult> Confirm()
        {
            await using var d=Context();await gate.Task;
            var r=new ReservationService(d,new(d,TimeProvider.System),new(d,TimeProvider.System),new(d,TimeProvider.System),TimeProvider.System);
            return await r.ActAsync(ownerP,appointmentId,new(){Accion="confirmar",Motivo="Concurrencia sintética"},default);
        }
        var disable=Disable();var confirm=Confirm();gate.SetResult();await Task.WhenAll(disable,confirm);
        Check(!disable.Result.Success && confirm.Result.Success,"Concurrencia: baja rechazada, confirmación válida preservada");
        await using(var d=Context())
        {
            Check(await d.Citas.AnyAsync(c=>c.IdCita==appointmentId&&c.Estado=="confirmada"&&c.PrecioReservado==50),"Confirmación concurrente persistida");
            Check((await Service(d).FindAsync(ownerP,"horarios",hours.IdHorarioEmpleado,default)) is {Active:true},"Rollback conserva horario activo");
            Check(await d.Historialestadoscita.CountAsync(h=>h.IdCita==appointmentId)==2,"Historia creación y confirmación conservada");
            Check(await d.Citas.AnyAsync(c=>c.IdCita==historical.IdCita&&c.Estado=="completada"&&c.PrecioReservado==37.50m),"Cita histórica y precio intactos");
            var controller=new AgendaController(d,new(d,TimeProvider.System)){ControllerContext=new(){HttpContext=new DefaultHttpContext{User=ownerP}}};
            Check(await controller.Edit(employee.IdEmpleado,new(){Tipo="horario",Id=hours.IdHorarioEmpleado,DiaSemana=1,Inicio=TimeSpan.FromHours(11),Fin=TimeSpan.FromHours(18)},default) is ViewResult,"Edición no elude cobertura de citas");
            d.ChangeTracker.Clear();Check(await d.Horarioempleado.AnyAsync(h=>h.IdHorarioEmpleado==hours.IdHorarioEmpleado&&h.HoraInicio==TimeSpan.FromHours(8)),"Edición conflictiva revertida");
            Check(typeof(BajasController).GetMethods().Single(m=>m.Name=="Cambiar"&&m.GetParameters().Any(p=>p.ParameterType==typeof(LogicalDeletionForm))).IsDefined(typeof(ValidateAntiForgeryTokenAttribute),true),"Antiforgery en cambio de estado");
        }
        // Rehabilitar un descanso sobre una cita existente también debe serializar y rechazarse.
        Check((await Change(managerP,"descansos",rest.IdDescanso,false)).Success,"Retirada de descanso compatible persistida");
        int noonId;
        await using(var d=Context())
        {
            var c=new Cita{IdUsuario=client.IdUsuario,IdEmpleado=employee.IdEmpleado,IdSucursalServicio=offer.IdSucursalServicio,Fecha=new(2030,1,7),HoraInicio=TimeSpan.FromHours(12),HoraFin=TimeSpan.FromHours(12.5),PrecioReservado=50,Estado="pendiente"};d.Citas.Add(c);await d.SaveChangesAsync();noonId=c.IdCita;
        }
        var restGate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<LogicalChangeResult> RestoreRest(){await restGate.Task;return await Change(managerP,"descansos",rest.IdDescanso,true);}
        async Task<ReservationResult> ConfirmNoon()
        {
            await using var d=Context();await restGate.Task;
            return await new ReservationService(d,new(d,TimeProvider.System),new(d,TimeProvider.System),new(d,TimeProvider.System),TimeProvider.System)
                .ActAsync(managerP,noonId,new(){Accion="confirmar",Motivo="Concurrencia de descanso"},default);
        }
        var restAttempt=RestoreRest();var noonConfirm=ConfirmNoon();restGate.SetResult();await Task.WhenAll(restAttempt,noonConfirm);
        Check(!restAttempt.Result.Success && noonConfirm.Result.Success,"Concurrencia: reactivar descanso no invalida confirmación");
        Check(!(await Change(ownerP,"apertura",opening.IdHorario,false)).Success,"Baja de apertura preserva todas las citas de sucursal");
        var forged=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,worker.IdUsuario.ToString()),new(ClaimTypes.Role,"propietario"),new("permission","administrarBarberias")],"test"));
        Check(!(await Change(forged,"horarios",hours.IdHorarioEmpleado,false)).Success,"Claims falsificados no sustituyen permisos persistidos");
        await using(var d=Context())
        {
            Check((await Service(d).FindAsync(managerP,"descansos",rest.IdDescanso,default)) is {Active:false},"Descanso conflictivo permanece inactivo");
            Check(await d.Citas.AnyAsync(c=>c.IdCita==noonId&&c.Estado=="confirmada"),"Confirmación de mediodía persistida");
            var prefix=$"ID={hours.IdHorarioEmpleado};";
            Check(await d.Auditoria.CountAsync(a=>a.Tabla=="horarioempleado"&&a.Detalle!=null&&a.Detalle.StartsWith(prefix))==2,"Cambio rechazado no deja auditoría de éxito");
            Check(!(await Service(d).ChangeAsync(ownerP,new(){Tipo="turnos",Id=shift.IdTurnoEspecial,Activo=false,EstadoAnterior=false},default)).Success,"Formulario con estado anterior obsoleto rechazado");
        }
        await LogicalHttpChecks.RunAsync(cs.ConnectionString,owner.Correo,client.Correo,password,link.IdEmpleadoHabilidad,Check);
        await using(var d=Context())
        {
            Check((await Service(d).FindAsync(ownerP,"habilidades",link.IdEmpleadoHabilidad,default)) is {Active:true},"Estado final MVC comprobado en MariaDB");
            var prefix=$"ID={link.IdEmpleadoHabilidad};";
            Check(await d.Auditoria.CountAsync(a=>a.Tabla=="empleadohabilidades" && a.Detalle!=null && a.Detalle.StartsWith(prefix))==4,"Dos ciclos servicio/MVC auditados y persistidos");
        }
        await File.WriteAllTextAsync("docs/resultado-integracion-bajas-2026-11-23.json",JsonSerializer.Serialize(new{Database=cs.Database,Fixture=tag,VisualHtmlDirectory=LogicalHttpChecks.VisualDirectory,Checks=passed.Count,Passed=passed,ProductionAccess=false,PhysicalDeletes=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Integración de bajas: {passed.Count} comprobaciones aprobadas; fixtures sintéticas conservadas.");
    }
}
