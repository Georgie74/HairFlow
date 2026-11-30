using HairFlow.Data;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using System.Security.Claims;

internal static class StatisticsChecks
{
    public static async Task ReadLiveAsync(IConfiguration config)
    {
        var connection=config.GetConnectionString("HairFlow");
        if(string.IsNullOrEmpty(connection)||new MySqlConnectionStringBuilder(connection).Database!="bddtproy")throw new Exception("Lectura real no configurada.");
        await using var db=new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(connection,new MariaDbServerVersion(new Version(10,4,32))).Options);
        await db.Database.OpenConnectionAsync();
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT DATABASE()";if(Convert.ToString(await cmd.ExecuteScalarAsync())!="bddtproy")throw new Exception("Destino de lectura inesperado.");}
        var owner=await (from u in db.Usuarios join ur in db.Usuarioroles on u.IdUsuario equals ur.IdUsuario join role in db.Roles on ur.IdRol equals role.IdRol where u.Activo && role.Nombre=="propietario" && db.Barberias.Any(b=>b.IdPropietario==u.IdUsuario) select u).FirstAsync();
        var accounts=new AccountService(db,new PasswordVerifier());
        var service=new StatisticsService(db,accounts,new(db,TimeProvider.System),TimeProvider.System);
        var result=await service.QueryAsync((await accounts.PrincipalAsync(owner,default))!,new(),default);
        if(result?.Reporte is null)throw new Exception("Consulta real no disponible.");
        Console.WriteLine($"Lectura real bddtproy: resumen autorizado generado; {result.Reporte.Total} citas en los últimos 30 días cerrados. Sin escrituras ni datos personales en salida.");
    }

    public static async Task RunAsync(IConfiguration config)
    {
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new Exception("Estadísticas: "+name); checks++; Console.WriteLine("OK "+name);}
        var d=StatisticsService.Describe([1,2,2,3,4]);
        Check(d.N==5 && d.Media==2.4m && d.Mediana==2 && d.Modas.SequenceEqual([2m]),"media mediana impar moda");
        Check(d.Varianza==1.04m && Math.Abs(d.Desviacion!.Value-Math.Sqrt(1.04))<1e-12,"varianza poblacional y desviación");
        d=StatisticsService.Describe([1,2,3,4]); Check(d.Mediana==2.5m && d.Modas.Count==0 && d.Varianza==1.25m,"mediana par y sin moda");
        d=StatisticsService.Describe([1,1,3,3]); Check(d.Modas.SequenceEqual([1m,3m]),"multimodal");
        d=StatisticsService.Describe([]); Check(d.Media is null && d.Varianza is null && d.Desviacion is null,"vacío no produce cero ficticio");
        d=StatisticsService.Describe([10]); Check(d.Media==10 && d.Mediana==10 && d.Varianza==0 && d.Modas.Count==0,"observación única");
        var facts=new AppointmentFact[]{new(1,"Corte",9,"completada",10),new(1,"Corte",9,"cancelada",20),new(2,"Corte",10,"pendiente",30),new(2,"Corte",10,"confirmada",40)};
        var r=StatisticsService.Calculate(facts);
        Check(r.Cancelacion==.5m && r.Resueltas==2 && r.NoResueltas==2,"cancelación excluye sin resolver");
        Check(r.Precios.N==1 && r.Precios.Media==10,"solo precios de completadas");
        Check(r.Servicios.Count==2 && r.Servicios.All(f=>f.Frecuencia==2 && f.Porcentaje==50),"servicios por ID aunque mismo nombre");
        Check(r.Horarios.Count==2 && r.Horarios.Sum(f=>f.Frecuencia)==4,"frecuencia horarios sin duplicación");
        r=StatisticsService.Calculate([new(1,"Corte",9,"pendiente",10)]);Check(r.Cancelacion is null,"denominador cero no calculable");
        r=StatisticsService.Calculate([new(1,"Corte",9,"completada",-1)]);Check(r.PreciosInvalidos==1 && r.Precios.N==0,"precio inválido excluido");
        var connection=config.GetConnectionString("HairFlowTests");
        if(string.IsNullOrEmpty(connection)||new MySqlConnectionStringBuilder(connection).Database!="bddtproy_test")throw new Exception("Falta base aislada; matemática aprobada, permisos pendientes.");
        await using var db=new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(connection,new MariaDbServerVersion(new Version(10,4,32))).Options);
        await db.Database.OpenConnectionAsync();
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT DATABASE()";Check(Convert.ToString(await cmd.ExecuteScalarAsync())=="bddtproy_test","destino aislado, solo lectura");}
        var accounts=new AccountService(db,new PasswordVerifier());
        var service=new StatisticsService(db,accounts,new(db,TimeProvider.System),TimeProvider.System);
        var owner=await (from u in db.Usuarios join ur in db.Usuarioroles on u.IdUsuario equals ur.IdUsuario join role in db.Roles on ur.IdRol equals role.IdRol where role.Nombre=="propietario" && u.Activo && db.Barberias.Any(b=>b.IdPropietario==u.IdUsuario && db.Sucursales.Any(s=>s.IdBarberia==b.IdBarberia)) select u).FirstAsync();
        var principal=(await accounts.PrincipalAsync(owner,default))!;
        var shop=await db.Barberias.FirstAsync(b=>b.IdPropietario==owner.IdUsuario);
        var branch=await db.Sucursales.FirstAsync(s=>s.IdBarberia==shop.IdBarberia);
        var foreign=await db.Sucursales.FirstAsync(s=>db.Barberias.Any(b=>b.IdBarberia==s.IdBarberia&&b.IdPropietario!=owner.IdUsuario));
        var yesterday=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"America/La_Paz").DateTime).AddDays(-1);
        StatisticsFilter Filter()=>new(){BarberiaId=shop.IdBarberia,SucursalId=branch.IdSucursal,Desde=yesterday.AddDays(-365),Hasta=yesterday};
        var result=await service.QueryAsync(principal,Filter(),default);
        Check(result?.Reporte is not null,"propietario accede a sucursal propia");
        var expected=await db.Citas.CountAsync(c=>c.Fecha>=yesterday.AddDays(-365) && c.Fecha<=yesterday && db.Sucursalservicios.Any(o=>o.IdSucursalServicio==c.IdSucursalServicio&&o.IdSucursal==branch.IdSucursal));
        Check(result!.Reporte!.Total==expected,"conteo coincide con SQL filtrado por sucursal y fecha");
        Check(result.Barberias.All(b=>db.Barberias.Any(s=>s.IdBarberia==b.Id&&s.IdPropietario==owner.IdUsuario)),"selectores sin negocios ajenos");
        var bad=Filter();bad.BarberiaId=foreign.IdBarberia;bad.SucursalId=null;Check(await service.QueryAsync(principal,bad,default) is null,"barbería ajena denegada");
        bad=Filter();bad.SucursalId=foreign.IdSucursal;Check(await service.QueryAsync(principal,bad,default) is null,"sucursal ajena y combinación manipulada denegadas");
        Check(await service.QueryAsync(new ClaimsPrincipal(new ClaimsIdentity()),Filter(),default) is null,"anónimo denegado");
        foreach(var roleName in new[]{"cliente","encargado","empleado"})
        {
            var user=await (from u in db.Usuarios join ur in db.Usuarioroles on u.IdUsuario equals ur.IdUsuario join role in db.Roles on ur.IdRol equals role.IdRol where role.Nombre==roleName && !db.Usuarioroles.Any(x=>x.IdUsuario==u.IdUsuario&&db.Roles.Any(r=>r.IdRol==x.IdRol&&r.Nombre=="propietario")) select u).FirstAsync();
            var identity=(await accounts.PrincipalAsync(user,default))!;
            ((ClaimsIdentity)identity.Identity!).AddClaim(new(ClaimTypes.Role,"propietario"));
            Check(await service.QueryAsync(identity,Filter(),default) is null,"rol persistido rechaza "+roleName+" con claim falsificado");
        }
        bad=Filter();bad.Desde=yesterday.AddDays(1);Check((await service.QueryAsync(principal,bad,default))?.Error is not null,"período invertido");
        bad=Filter();bad.Hasta=yesterday.AddDays(1);Check((await service.QueryAsync(principal,bad,default))?.Error is not null,"día abierto excluido");
        bad=Filter();bad.Desde=yesterday.AddDays(-366);Check((await service.QueryAsync(principal,bad,default))?.Error is not null,"rango excesivo");
        Console.WriteLine($"Estadísticas: {checks} comprobaciones aprobadas; sin escrituras.");
    }
}
