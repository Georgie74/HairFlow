using System.Data.Common;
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
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class LifecycleChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        int checks = 0, pending = 0;
        void Check(bool value, string label) { if (!value) throw new Exception(label); checks++; }
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection) || new MySqlConnectionStringBuilder(connection).Database != "bddtproy_test")
            throw new Exception("Se requiere bddtproy_test. No se ejecutó ninguna escritura.");
        var saves = new SuppressWrites();
        await using var db = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)))
            .AddInterceptors(saves, new SelectOnly()).Options);
        await db.Database.OpenConnectionAsync();
        await using (var cmd = db.Database.GetDbConnection().CreateCommand())
        {
            cmd.CommandText = "SELECT DATABASE()";
            Check(Convert.ToString(await cmd.ExecuteScalarAsync()) == "bddtproy_test", "Destino aislado");
        }
        var fixture = await (from p in db.Productos join b in db.Barberias on p.IdBarberia equals b.IdBarberia
            join u in db.Usuarios on b.IdPropietario equals u.IdUsuario
            where b.Activo && u.Activo select new { Product = p, User = u }).FirstAsync();
        var principal = await new AccountService(db, new PasswordVerifier()).PrincipalAsync(fixture.User, default);
        if (principal is null || !principal.IsInRole("propietario")) throw new Exception("Falta fixture propietario.");
        var access = new ManagementAccess(db, TimeProvider.System);
        var inventory = new InventoryAccessService(db, access);
        var http = new DefaultHttpContext { User = principal };
        var controller = new InventarioController(db, inventory, new InventoryMovementService(db), access)
        {
            ControllerContext = new() { HttpContext = http },
            TempData = new TempDataDictionary(http, new MemoryTempData())
        };
        // Solo cambio local del objeto seguido; SaveChanges está suprimido y SQL limitado a SELECT.
        fixture.Product.Activo = false;
        Check(await controller.Reactivar(fixture.Product.IdProducto, default) is ViewResult, "Confirmación autorizada");
        Check(await controller.ConfirmarReactivacion(fixture.Product.IdProducto, default) is RedirectToActionResult, "Reactivación autorizada");
        Check(fixture.Product.Activo && saves.Calls == 1, "Estado activo preparado sin persistencia");
        Check(db.ChangeTracker.Entries<Auditoria>().Count(e => e.Entity.Accion == "reactivar") == 1, "Auditoría preparada");
        Check(db.ChangeTracker.Entries().All(e => e.Entity is Producto or Auditoria || e.State == EntityState.Unchanged), "No cambia existencias ni historial");
        await controller.ConfirmarReactivacion(fixture.Product.IdProducto, default);
        Check(saves.Calls == 1, "Repetición no añade auditoría ni guardado");
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.Role, "empleado")], "test"));
        Check(await controller.ConfirmarReactivacion(fixture.Product.IdProducto, default) is ForbidResult, "Empleado denegado");
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, int.MaxValue.ToString()),
            new(ClaimTypes.Role, "propietario"), new("permission", "administrarBarberias"), new("permission", "gestionarInventario")], "test"));
        Check(await controller.ConfirmarReactivacion(fixture.Product.IdProducto, default) is NotFoundResult, "Propietario ajeno denegado");
        Check(typeof(InventarioController).GetMethod("ConfirmarReactivacion")!.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), true), "Antiforgery");
        db.ChangeTracker.Clear();

        var manager = await (from ur in db.Usuarioroles join r in db.Roles on ur.IdRol equals r.IdRol
            join u in db.Usuarios on ur.IdUsuario equals u.IdUsuario where r.Nombre == "encargado" && u.Activo select u).FirstAsync();
        var beforeAssignments = await new AccountService(db, new PasswordVerifier(), new EarlyClock()).PrincipalAsync(manager, default);
        Check(beforeAssignments?.IsInRole("encargado") != true, "Rol retirado antes de la vigencia");
        var expectedPermissions = beforeAssignments is null ? [] : await (from ur in db.Usuarioroles
            join r in db.Roles on ur.IdRol equals r.IdRol join rp in db.Rolpermisos on r.IdRol equals rp.IdRol
            join p in db.Permisos on rp.IdPermiso equals p.IdPermiso
            where ur.IdUsuario == manager.IdUsuario select new { Role = r.Nombre, Permission = p.Nombre }).ToListAsync();
        Check(beforeAssignments is null || beforeAssignments.FindAll("permission").Select(c => c.Value).Order().SequenceEqual(
            expectedPermissions.Where(p => beforeAssignments.IsInRole(p.Role)).Select(p => p.Permission).Distinct().Order()), "Permisos solo de roles efectivos");
        Check(await db.Usuarioroles.AnyAsync(ur => ur.IdUsuario == manager.IdUsuario && db.Roles.Any(r => r.IdRol == ur.IdRol && r.Nombre == "encargado")), "Asignación histórica conservada");

        var inactiveOffer = await (from o in db.Sucursalservicios join s in db.Servicios on o.IdServicio equals s.IdServicio
            join branch in db.Sucursales on o.IdSucursal equals branch.IdSucursal
            join shop in db.Barberias on branch.IdBarberia equals shop.IdBarberia
            join user in db.Usuarios on shop.IdPropietario equals user.IdUsuario
            where !s.Activo && branch.Activo && shop.Activo && user.Activo select new { Offer = o, User = user }).FirstOrDefaultAsync();
        if (inactiveOffer is null)
        {
            pending++;
            Console.WriteLine("Pendiente: no existe fixture de oferta con servicio inactivo; no se crean datos.");
        }
        else
        {
            var offerPrincipal = (await new AccountService(db, new PasswordVerifier()).PrincipalAsync(inactiveOffer.User, default))!;
            var offers = new OfertasController(db, access) { ControllerContext = new() { HttpContext = new DefaultHttpContext { User = offerPrincipal } } };
            var o = inactiveOffer.Offer;
            int previousSaves = saves.Calls;
            Check(await offers.Edit(o.IdSucursal, o.IdSucursalServicio, new OfertaForm { IdServicio = o.IdServicio, Precio = o.Precio, DuracionMinutos = o.DuracionMinutos, Activo = true }, default) is ViewResult, "Oferta incompatible rechazada");
            Check(offers.ModelState[nameof(OfertaForm.Activo)]?.Errors.Count > 0 && saves.Calls == previousSaves, "Error explícito sin guardado");
        }
        Console.WriteLine($"Ciclo de bajas: {checks} comprobaciones aprobadas; {pending} caso(s) pendiente(s). Solo SELECT, SaveChanges suprimido; persistencia no ensayada.");
    }
    private sealed class EarlyClock : TimeProvider { public override DateTimeOffset GetUtcNow() => new(1900, 1, 1, 12, 0, 0, TimeSpan.Zero); }
    private sealed class SuppressWrites : SaveChangesInterceptor
    {
        public int Calls { get; private set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData d, InterceptionResult<int> r, CancellationToken ct = default)
        { Calls++; return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0)); }
    }
    private sealed class SelectOnly : DbCommandInterceptor
    {
        private static void Guard(DbCommand c) { if (!c.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)) throw new Exception("Escritura bloqueada."); }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c, CommandEventData d, InterceptionResult<DbDataReader> r, CancellationToken ct = default) { Guard(c); return base.ReaderExecutingAsync(c, d, r, ct); }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand c, CommandEventData d, InterceptionResult<int> r, CancellationToken ct = default) { Guard(c); return base.NonQueryExecutingAsync(c, d, r, ct); }
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand c, CommandEventData d, InterceptionResult<object> r, CancellationToken ct = default) { Guard(c); return base.ScalarExecutingAsync(c, d, r, ct); }
    }
    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext c) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext c, IDictionary<string, object> v) { }
    }
}
