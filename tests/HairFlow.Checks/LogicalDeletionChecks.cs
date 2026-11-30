using HairFlow.Data;
using HairFlow.Services;
using HairFlow.Models;
using HairFlow.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using MySqlConnector;
using System.Data.Common;
using System.Security.Claims;

internal static class LogicalDeletionChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
        var offline=new DbContextOptionsBuilder<HairFlowContext>().UseMySql("Server=127.0.0.1;Port=1;Database=never_connect",new MariaDbServerVersion(new Version(10,4,32))).Options;
        using(var metadata=new HairFlowContext(offline))
        {
            var entities=metadata.Model.GetEntityTypes().ToArray();
            Check(entities.Length==32,"32 tablas");
            Check(entities.SelectMany(e=>e.GetForeignKeys()).Count()==43 && entities.SelectMany(e=>e.GetForeignKeys()).All(f=>f.DeleteBehavior==DeleteBehavior.Restrict),"43 FKs RESTRICT");
            Check(entities.All(e=>e.GetQueryFilter() is null),"sin filtros globales que oculten historia");
            foreach(var entity in entities)for(int mode=0;mode<4;mode++)
            {
                await using var db=new HairFlowContext(offline);
                var obj=Activator.CreateInstance(entity.ClrType)!;
                foreach(var key in entity.FindPrimaryKey()!.Properties)key.PropertyInfo!.SetValue(obj,1);
                db.Entry(obj).State=EntityState.Deleted;
                bool rejected=false;
                try { switch(mode){case 0:db.SaveChanges();break;case 1:db.SaveChanges(false);break;case 2:await db.SaveChangesAsync();break;case 3:await db.SaveChangesAsync(false);break;} }
                catch(InvalidOperationException ex)when(ex.Message.StartsWith("HairFlow no permite")){rejected=true;}
                Check(rejected,entity.Name+" protege SaveChanges "+mode);
            }
            var owner=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"1"),new(ClaimTypes.Role,"propietario"),new("permission","administrarBarberias")],"test"));
            var scope=new ResourceAccessService(metadata,TimeProvider.System);
            Check(!scope.HistoricalAppointments(owner,"propietario").ToQueryString().Contains("`activo`"),"historial no pierde inactivos");
            Check(scope.Appointments(owner,"propietario").ToQueryString().Contains("`activo`"),"operaciones siguen exigiendo activos");
        }
        var connection=config.GetConnectionString("HairFlowTests");
        if(string.IsNullOrWhiteSpace(connection)||new MySqlConnectionStringBuilder(connection).Database!="bddtproy_test")throw new Exception("Falta bddtproy_test para lecturas focalizadas; sin escrituras.");
        await using var live=new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(connection,new MariaDbServerVersion(new Version(10,4,32))).AddInterceptors(new ReadOnlyCommands()).Options);
        await live.Database.OpenConnectionAsync();
        await using(var cmd=live.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT DATABASE()";Check(Convert.ToString(await cmd.ExecuteScalarAsync())=="bddtproy_test","DATABASE confirmado");}
        Check(!(await new InventoryMovementService(live).RegisterAsync(int.MaxValue,int.MaxValue,"entrada",1,"Sin escritura",1,default)).Succeeded,"recurso no operativo rechaza antes del INSERT");
        var row=await (from link in live.Empleadohabilidades join employee in live.Empleados on link.IdEmpleado equals employee.IdEmpleado join branch in live.Sucursales on employee.IdSucursal equals branch.IdSucursal join shop in live.Barberias on branch.IdBarberia equals shop.IdBarberia join user in live.Usuarios on shop.IdPropietario equals user.IdUsuario where user.Activo && live.Usuarioroles.Any(ur=>ur.IdUsuario==user.IdUsuario && live.Roles.Any(r=>r.IdRol==ur.IdRol&&r.Nombre=="propietario")) select new{link.IdEmpleado,link.IdHabilidad,User=user}).FirstOrDefaultAsync();
        if(row is null)throw new Exception("No existe fixture de habilidad autorizado; prueba pendiente, no se insertan datos.");
        var principal=(await new AccountService(live,new PasswordVerifier()).PrincipalAsync(row.User,default))!;
        var controller=new HabilidadesController(live,new(live,TimeProvider.System)){ControllerContext=new(){HttpContext=new DefaultHttpContext{User=principal}}};
        Check(await controller.Remove(row.IdEmpleado,row.IdHabilidad,default) is ConflictObjectResult,"retirada bloqueada sin borrar");
        Check(await live.Empleadohabilidades.AnyAsync(e=>e.IdEmpleado==row.IdEmpleado&&e.IdHabilidad==row.IdHabilidad),"vínculo conservado");
        controller.ControllerContext.HttpContext.User=new ClaimsPrincipal(new ClaimsIdentity());
        Check(await controller.Remove(row.IdEmpleado,row.IdHabilidad,default) is NotFoundResult,"ID ajeno denegado");
        var access=new ResourceAccessService(live,TimeProvider.System);
        var history=await access.HistoricalAppointments(principal,"propietario").Select(c=>c.IdCita).ToListAsync();
        var expected=await (from c in live.Citas join o in live.Sucursalservicios on c.IdSucursalServicio equals o.IdSucursalServicio join s in live.Sucursales on o.IdSucursal equals s.IdSucursal join b in live.Barberias on s.IdBarberia equals b.IdBarberia where b.IdPropietario==row.User.IdUsuario select c.IdCita).ToListAsync();
        Check(history.Order().SequenceEqual(expected.Order()),"historial completo limitado al propietario");
        Console.WriteLine($"Bajas lógicas: {checks} comprobaciones aprobadas. Cero escrituras; comandos BD restringidos a SELECT.");
    }
    private sealed class ReadOnlyCommands:DbCommandInterceptor
    {
        private static void Guard(DbCommand cmd){if(!cmd.CommandText.TrimStart().StartsWith("SELECT",StringComparison.OrdinalIgnoreCase))throw new Exception("Escritura bloqueada por la prueba.");}
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c,CommandEventData d,InterceptionResult<DbDataReader> r,CancellationToken ct=default){Guard(c);return base.ReaderExecutingAsync(c,d,r,ct);}
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand c,CommandEventData d,InterceptionResult<int> r,CancellationToken ct=default){Guard(c);return base.NonQueryExecutingAsync(c,d,r,ct);}
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand c,CommandEventData d,InterceptionResult<object> r,CancellationToken ct=default){Guard(c);return base.ScalarExecutingAsync(c,d,r,ct);}
    }
}
