using System.Security.Claims;
using HairFlow.Controllers;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class CrudChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection)) { Console.WriteLine("CRUD NO EJECUTADO: falta ConnectionStrings:HairFlowTests para un esquema aislado existente."); return; }
        var target = new MySqlConnectionStringBuilder(connection);
        var real = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (string.IsNullOrWhiteSpace(target.Database) || target.Database.Equals("bddtproy", StringComparison.OrdinalIgnoreCase) || target.Database.Equals(real.Database, StringComparison.OrdinalIgnoreCase) || !(target.Database.EndsWith("_test", StringComparison.OrdinalIgnoreCase) || target.Database.EndsWith("_tests", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("CRUD rechazado: se exige otra base terminada en _test o _tests. No se crea el esquema.");
        await using var db = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(connection, new MariaDbServerVersion(new Version(10,4,32))).Options);
        await db.Database.OpenConnectionAsync();
        if (await db.Roles.CountAsync() != 4 || await db.Permisos.CountAsync() < 8) throw new InvalidOperationException("Esquema aislado sin roles/permisos completos. No se escribieron pruebas.");
        var tag = "hfcheck-" + Guid.NewGuid().ToString("N");
        var password = Guid.NewGuid().ToString("N") + "Aa1!";
        int checks = 0;
        void Check(bool condition, string label) { if (!condition) throw new Exception("CRUD: " + label); checks++; }
        var registration = new RegistrationService(db);
        var accounts = new AccountService(db, new PasswordVerifier());
        var access = new ManagementAccess(db, TimeProvider.System);
        var users = new Dictionary<string,int>();
        foreach (var key in new[] { "ownerA", "ownerB", "manager", "employee", "client", "client2" })
        {
            var form = new RegisterViewModel { Nombre = "Prueba", Apellido = key, Correo = $"{tag}-{key}@example.test", Contrasena = password, Confirmacion = password };
            Check(await registration.RegisterAsync(form, default), "registro");
            Check(!await registration.RegisterAsync(form, default), "duplicado rechazado");
            var user = await accounts.AuthenticateAsync(form.Correo, password, default);
            Check(user is not null, "bcrypt de cuenta nueva"); users[key] = user!.IdUsuario;
        }
        await registration.PromoteAsync(users["ownerA"], default);
        await registration.PromoteAsync(users["ownerB"], default);
        async Task<ClaimsPrincipal> Principal(string key) => (await accounts.PrincipalAsync(await db.Usuarios.AsNoTracking().SingleAsync(u => u.IdUsuario == users[key]), default))!;
        T As<T>(T controller, ClaimsPrincipal principal) where T : Controller
        { controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }; return controller; }
        int Id(IActionResult result) => Convert.ToInt32(((RedirectToActionResult)result).RouteValues!["id"]);
        var owner = await Principal("ownerA");
        Check(owner.IsInRole("cliente") && owner.IsInRole("propietario"), "promoción conserva cliente");
        var businesses = As(new BarberiasController(db, access), owner);
        int businessId = Id(await businesses.Create(new BarberiaForm { Nombre = tag }, default));
        Check(await As(new BarberiasController(db, access), await Principal("ownerB")).Details(businessId, default) is NotFoundResult, "aislamiento propietario");
        Check(await As(new BarberiasController(db, access), await Principal("client")).Create(new BarberiaForm { Nombre = tag }, default) is ForbidResult, "cliente no crea negocio");
        var branches = As(new SucursalesController(db, access), owner);
        int branchId = Id(await branches.Create(businessId, new SucursalForm { Nombre = tag + " 1", Direccion = "Prueba", Ciudad = "Prueba" }, default));
        int branch2 = Id(await branches.Create(businessId, new SucursalForm { Nombre = tag + " 2", Direccion = "Prueba", Ciudad = "Prueba" }, default));
        Check(branchId != branch2, "varias sucursales");
        var coordinateForm = new SucursalForm { Nombre = tag + " 1", Direccion = "Prueba", Ciudad = "Prueba", Latitud = -16.5001234m, Longitud = -68.1501234m };
        Check(await branches.Edit(branchId, coordinateForm, default) is RedirectToActionResult, "propietario guarda coordenadas mediante MVC");
        var savedCoordinates = await db.Sucursales.AsNoTracking().SingleAsync(s => s.IdSucursal == branchId);
        Check(savedCoordinates.Latitud == coordinateForm.Latitud && savedCoordinates.Longitud == coordinateForm.Longitud, "persistencia exacta de latitud y longitud");
        var invalidEdit = As(new SucursalesController(db, access), owner);
        invalidEdit.ModelState.AddModelError(nameof(SucursalForm.Latitud), "Coordenada inválida");
        Check(await invalidEdit.Edit(branchId, new SucursalForm { Nombre = tag + " 1", Direccion = "Prueba", Ciudad = "Prueba", Latitud = 91m, Longitud = 0m }, default) is ViewResult, "edición MVC rechaza ModelState inválido");
        var afterInvalidEdit = await db.Sucursales.AsNoTracking().SingleAsync(s => s.IdSucursal == branchId);
        Check(afterInvalidEdit.Latitud == coordinateForm.Latitud && afterInvalidEdit.Longitud == coordinateForm.Longitud, "coordenadas conservadas tras rechazo");
        Check(await As(new SucursalesController(db, access), await Principal("ownerB")).Edit(branchId, coordinateForm, default) is NotFoundResult, "propietario ajeno no edita coordenadas");
        var mapBranches = await new CatalogService(db).GetMapBranchesAsync(new MapFilterForm(), default);
        Check(mapBranches.Any(s => s.IdSucursal == branchId && s.TieneCoordenadas && s.Latitud == coordinateForm.Latitud && s.Longitud == coordinateForm.Longitud), "catálogo del mapa expone coordenadas guardadas");
        Check(mapBranches.Any(s => s.IdSucursal == branch2 && !s.TieneCoordenadas), "catálogo del mapa conserva sucursales sin coordenadas");
        var services = As(new ServiciosController(db, access), owner);
        await services.Create(businessId, new ServicioForm { Nombre = tag }, default);
        int serviceId = await db.Servicios.Where(s => s.IdBarberia == businessId && s.Nombre == tag).Select(s => s.IdServicio).SingleAsync();
        var offers = As(new OfertasController(db, access), owner);
        Check(await offers.Edit(branchId, null, new OfertaForm { IdServicio = serviceId, Precio = 25.50m, DuracionMinutos = 30 }, default) is RedirectToActionResult, "crear oferta");
        int offerId = await db.Sucursalservicios.Where(s => s.IdSucursal == branchId && s.IdServicio == serviceId).Select(s => s.IdSucursalServicio).SingleAsync();
        var assignments = As(new AssignmentsController(db, access), owner);
        foreach (var (key, role) in new[] { ("manager","encargado"), ("employee","empleado") })
        {
            Check(await assignments.Edit(branchId, new AssignmentForm { Correo = $"{tag}-{key}@example.test", Rol = role, FechaInicio = new DateOnly(2000,1,1), Activo = true }, default) is RedirectToActionResult, "asignar " + role);
            Check((await Principal(key)).IsInRole(role), "rol guardado " + role);
        }
        var manager = await Principal("manager");
        Check(await As(new SucursalesController(db, access), manager).Create(businessId, new SucursalForm(), default) is NotFoundResult, "encargado no crea sucursal");
        Check(await As(new SucursalesController(db, access), manager).Edit(branch2, new SucursalForm(), default) is NotFoundResult, "encargado no edita sucursal ajena");
        Check(await As(new OfertasController(db, access), manager).Edit(branchId, offerId, new OfertaForm { IdServicio = serviceId, Precio = 30.25m, DuracionMinutos = 40 }, default) is RedirectToActionResult, "encargado edita oferta");
        Check((await db.Sucursalservicios.AsNoTracking().SingleAsync(s => s.IdSucursalServicio == offerId)).Precio == 30.25m, "precio exacto");
        Check(!await access.Branches(await Principal("employee")).AnyAsync(), "empleado sin administración");
        Check(await new CatalogService(db).Query(new SearchForm { Texto = tag }).AnyAsync(b => b.Id == businessId), "búsqueda real de alta");
        int employeeId=await db.Empleados.Where(e=>e.IdUsuario==users["employee"]).Select(e=>e.IdEmpleado).SingleAsync();
        var employees=As(new EmpleadosController(db,access),owner);
        Check(await employees.Edit(branch2,null,new EmpleadoForm{Nombre=tag,Apellido="Ficha",Especialidad="Corte"},default) is RedirectToActionResult,"alta empleado sin cuenta");
        int otherEmployee=await db.Empleados.Where(e=>e.IdSucursal==branch2&&e.Nombre==tag).Select(e=>e.IdEmpleado).SingleAsync();
        Check(await As(new EmpleadosController(db,access),manager).Edit(branch2,otherEmployee,new EmpleadoForm{Nombre="No",Apellido="Permitido"},default) is NotFoundResult,"encargado no escribe empleado de otra sucursal");
        Check(await As(new EmpleadosController(db,access),await Principal("ownerB")).Index(branchId,default) is NotFoundResult,"otro propietario no lista empleados");
        Check(await employees.Edit(branchId,employeeId,new EmpleadoForm{Nombre="Empleado",Apellido="Prueba",Especialidad="Corte",Activo=true},default) is RedirectToActionResult,"edición especialidad");
        var agenda=As(new AgendaController(db,access),manager);
        var date=DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        sbyte day=(sbyte)(((int)date.DayOfWeek+6)%7+1);
        db.Horariossucursal.Add(new HorarioSucursal{IdSucursal=branchId,DiaSemana=day,HoraApertura=TimeSpan.FromHours(8),HoraCierre=TimeSpan.FromHours(19)});
        await db.SaveChangesAsync();
        Check(await agenda.Edit(employeeId,new AgendaForm{Tipo="horario",DiaSemana=day,Inicio=TimeSpan.FromHours(9),Fin=TimeSpan.FromHours(17)},default) is RedirectToActionResult,"horario semanal");
        Check(await agenda.Edit(employeeId,new AgendaForm{Tipo="descanso",Fecha=date,Inicio=TimeSpan.FromHours(12),Fin=TimeSpan.FromHours(13)},default) is RedirectToActionResult,"descanso");
        Check(await agenda.Edit(employeeId,new AgendaForm{Tipo="especial",Fecha=date,Inicio=TimeSpan.FromHours(17),Fin=TimeSpan.FromHours(18)},default) is RedirectToActionResult,"turno especial");
        var avail=new AvailabilityService(db,TimeProvider.System);
        var slots=await avail.FindAsync(branchId,employeeId,offerId,date,default);
        Check(slots.Contains(TimeSpan.FromHours(9))&&!slots.Contains(TimeSpan.FromHours(12))&&slots.Contains(TimeSpan.FromHours(17)),"disponibilidad respeta descanso y turno especial");
        Check((await avail.FindAsync(branch2,employeeId,offerId,date,default)).Count==0,"disponibilidad no mezcla sucursales");
        Check(await As(new AgendaController(db,access),await Principal("employee")).Index(employeeId,default) is ViewResult,"empleado lee agenda propia");
        Check(await As(new AgendaController(db,access),await Principal("employee")).Index(otherEmployee,default) is NotFoundResult,"empleado no lee agenda ajena");
        Check(await As(new AgendaController(db,access),await Principal("employee")).Edit(employeeId,new AgendaForm(),default) is NotFoundResult,"empleado no modifica agenda");
        Check(await As(new AgendaController(db,access),manager).Edit(otherEmployee,new AgendaForm(),default) is NotFoundResult,"encargado no modifica agenda ajena");
        var skills=As(new HabilidadesController(db,access),manager);
        Check(await skills.Index(employeeId,new HabilidadesForm{Nombre=tag},default) is RedirectToActionResult,"alta y asignación de habilidad");
        Check(await As(new HabilidadesController(db,access),await Principal("ownerB")).Index(employeeId,new HabilidadesForm{Nombre=tag},default) is NotFoundResult,"habilidades protegidas por propiedad");
        // Solo datos sintéticos de esta ejecución en el esquema aislado.
        var historical=new Cita{IdUsuario=users["client"],IdSucursalServicio=offerId,IdEmpleado=employeeId,Fecha=date.AddDays(-14),HoraInicio=TimeSpan.FromHours(9),HoraFin=TimeSpan.FromHours(9.5),PrecioReservado=25.50m,Estado="completada"};
        db.Citas.Add(historical);await db.SaveChangesAsync();
        var original=await db.Citas.AsNoTracking().SingleAsync(c=>c.IdCita==historical.IdCita);
        var reserved=new Cita{IdUsuario=users["client"],IdSucursalServicio=offerId,IdEmpleado=employeeId,Fecha=date,HoraInicio=TimeSpan.FromHours(10),HoraFin=TimeSpan.FromHours(11),PrecioReservado=30.25m,Estado="confirmada"};
        db.Citas.Add(reserved);await db.SaveChangesAsync();
        slots=await avail.FindAsync(branchId,employeeId,offerId,date,default);
        Check(!slots.Contains(TimeSpan.FromHours(10))&&slots.Contains(TimeSpan.FromHours(11)),"cita bloquea intervalo y libera límite final");
        Check(await agenda.Edit(employeeId,new AgendaForm{Tipo="ausencia",Fecha=date,FechaFin=date,Motivo="Prueba aislada",Estado="aprobada"},default) is RedirectToActionResult,"ausencia aprobada");
        Check((await avail.FindAsync(branchId,employeeId,offerId,date,default)).Count==0,"ausencia bloquea fecha completa");
        await offers.Edit(branchId,offerId,new OfertaForm{IdServicio=serviceId,Precio=45m,DuracionMinutos=50},default);
        var retained=await db.Citas.AsNoTracking().SingleAsync(c=>c.IdCita==historical.IdCita);
        Check(System.Text.Json.JsonSerializer.Serialize(original)==System.Text.Json.JsonSerializer.Serialize(retained),"cita histórica y precio intactos tras CRUD de agenda y oferta");
        await ReservationChecks.RunAsync(connection,await Principal("client"),await Principal("client2"),manager,await Principal("employee"),await Principal("ownerB"),branchId,employeeId,offerId,date.AddDays(7));
        var profile = As(new ProfileController(db), owner);
        profile.TempData = new TempDataDictionary(profile.HttpContext, new TestTempData());
        var oldHash = await db.Usuarios.Where(u => u.IdUsuario == users["ownerA"]).Select(u => u.Contrasena).SingleAsync();
        await profile.Index(new ProfileViewModel { Nombre = "Nombre cambiado", Apellido = "Prueba" }, default);
        Check(await db.Usuarios.AnyAsync(u => u.IdUsuario == users["ownerA"] && u.Nombre == "Nombre cambiado" && u.Contrasena == oldHash), "perfil y hash conservado");
        await assignments.Edit(branchId, new AssignmentForm { Correo = $"{tag}-manager@example.test", Rol = "encargado", FechaInicio = new DateOnly(2000,1,1), Activo = false }, default);
        Check(!await access.Branches(manager).AnyAsync(), "revocación aun con claims anteriores");
        await businesses.Edit(businessId, new BarberiaForm { Nombre = tag, Activo = false }, default);
        Check(!await new CatalogService(db).Query(new SearchForm { Texto = tag }).AnyAsync(), "baja lógica fuera de catálogo");
        Check(await db.Barberias.AnyAsync(b => b.IdBarberia == businessId), "registro conservado");
        Console.WriteLine($"CRUD aislado: {checks} comprobaciones correctas. Registros de esta ejecución conservados con prefijo {tag}; sin DDL ni borrados.");
    }
    private sealed class TestTempData : ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext context) => new Dictionary<string,object>();
        public void SaveTempData(HttpContext context, IDictionary<string,object> values) { }
    }
}
