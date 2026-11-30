using System.Security.Claims;
using System.Data.Common;
using System.Text.RegularExpressions;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class PaymentChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Falta HairFlowTests; sin escrituras.");
        var target = new MySqlConnectionStringBuilder(connection);
        var live = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (target.Database != "bddtproy_test" || target.Database == live.Database)
            throw new InvalidOperationException("Destino rechazado; sin escrituras.");
        var options = new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32))).Options;

        // Every context retains its verified open connection for all subsequent writes.
        async Task<HairFlowContext> Context(bool rejectAudit = false)
        {
            var context = new HairFlowContext(rejectAudit
                ? new DbContextOptionsBuilder<HairFlowContext>(options).AddInterceptors(new RejectPaymentAudit()).Options
                : options);
            try
            {
                await context.Database.OpenConnectionAsync();
                await using var cmd = context.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = "SELECT DATABASE()";
                if (Convert.ToString(await cmd.ExecuteScalarAsync()) != "bddtproy_test")
                    throw new InvalidOperationException("DATABASE() rechazado; sin escrituras.");
                return context;
            }
            catch { await context.DisposeAsync(); throw; }
        }

        await using var setup = await Context();
        await using (var cmd = setup.Database.GetDbConnection().CreateCommand())
        {
            async Task<int> Count(string sql) { cmd.CommandText = sql; return Convert.ToInt32(await cmd.ExecuteScalarAsync()); }
            if (await Count("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE'") != 32 ||
                await Count("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE' AND engine='InnoDB'") != 32 ||
                await Count("SELECT COUNT(*) FROM information_schema.referential_constraints WHERE constraint_schema=DATABASE()") != 43 ||
                await Count("SELECT COUNT(*) FROM information_schema.triggers WHERE trigger_schema=DATABASE()") != 10 ||
                await Count("SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'") != 0)
                throw new InvalidOperationException("Guardas de esquema/datos rechazadas; sin escrituras.");

            var sql = await File.ReadAllTextAsync("docs/hairflow-tests-estructura.sql");
            static string Normalize(string value) => Regex.Replace(value, @"\s+", " ").Trim();
            var expected = Regex.Matches(sql, @"CREATE TRIGGER `([^`]+)`.*?FOR EACH ROW (.*?)\r?\n\$\$", RegexOptions.Singleline)
                .ToDictionary(m => m.Groups[1].Value, m => Normalize(m.Groups[2].Value), StringComparer.OrdinalIgnoreCase);
            cmd.CommandText = "SELECT trigger_name,action_statement FROM information_schema.triggers WHERE trigger_schema=DATABASE()";
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                if (!expected.TryGetValue(reader.GetString(0), out var body) || body != Normalize(reader.GetString(1)))
                    throw new InvalidOperationException("Trigger diferente del SQL sanitizado; sin escrituras.");
        }
        Console.WriteLine("Guardas aprobadas: DATABASE()=bddtproy_test; 32 tablas InnoDB, 43 FKs, 10 triggers coincidentes; usuarios sintéticos.");

        var tag = "hf-pay-" + Guid.NewGuid().ToString("N");
        var users = new Dictionary<string, Usuario>();
        foreach (var key in new[] { "owner", "other", "manager", "employee", "client", "client2" })
        {
            var user = new Usuario { Nombre = "Prueba", Apellido = "Pagos", Correo = $"{tag}-{key}@example.test",
                Contrasena = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N") + "Aa1!", 4),
                Rol = key is "owner" or "other" ? "propietario" : "cliente", Activo = true };
            users.Add(key, user); setup.Usuarios.Add(user);
        }
        await setup.SaveChangesAsync();
        var roles = await setup.Roles.ToDictionaryAsync(r => r.Nombre, r => r.IdRol);
        foreach (var (key, role) in new[] { ("owner","propietario"), ("other","propietario"), ("manager","encargado"), ("employee","empleado"), ("client","cliente"), ("client2","cliente") })
            setup.Usuarioroles.Add(new() { IdUsuario = users[key].IdUsuario, IdRol = roles[role] });
        var business = new Barberia { IdPropietario = users["owner"].IdUsuario, Nombre = tag, Activo = true };
        setup.Barberias.Add(business); await setup.SaveChangesAsync();
        var branches = Enumerable.Range(0, 2).Select(i => new Sucursal { IdBarberia = business.IdBarberia,
            Nombre = tag + i, Direccion = "Prueba sintética", Ciudad = "La Paz", Activo = true }).ToArray();
        setup.Sucursales.AddRange(branches);
        var service = new Servicio { IdBarberia = business.IdBarberia, Nombre = tag, Activo = true };
        setup.Servicios.Add(service); await setup.SaveChangesAsync();
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        var assignment = new EncargadoSucursal { IdUsuario = users["manager"].IdUsuario, IdSucursal = branches[0].IdSucursal,
            FechaInicio = date.AddDays(-30), Activo = true };
        setup.Encargadossucursal.Add(assignment);
        var offers = branches.Select(b => new SucursalServicio { IdSucursal = b.IdSucursal, IdServicio = service.IdServicio,
            Precio = 100, DuracionMinutos = 30, Activo = true }).ToArray();
        var workers = branches.Select(b => new Empleado { IdSucursal = b.IdSucursal, Nombre = "Prueba", Apellido = "Pagos",
            Activo = true, IdUsuario = b == branches[0] ? users["employee"].IdUsuario : null }).ToArray();
        setup.Sucursalservicios.AddRange(offers); setup.Empleados.AddRange(workers); await setup.SaveChangesAsync();
        sbyte day = (sbyte)(((int)date.DayOfWeek + 6) % 7 + 1);
        for (int i = 0; i < 2; i++)
        {
            setup.Horariossucursal.Add(new() { IdSucursal = branches[i].IdSucursal, DiaSemana = day, HoraApertura = TimeSpan.FromHours(8), HoraCierre = TimeSpan.FromHours(20) });
            setup.Horarioempleado.Add(new() { IdEmpleado = workers[i].IdEmpleado, DiaSemana = day, HoraInicio = TimeSpan.FromHours(8), HoraFin = TimeSpan.FromHours(20) });
        }
        await setup.SaveChangesAsync();
        var appointments = Enumerable.Range(0, 9).Select(i => new Cita { IdUsuario = users["client"].IdUsuario,
            IdEmpleado = workers[i == 8 ? 1 : 0].IdEmpleado, IdSucursalServicio = offers[i == 8 ? 1 : 0].IdSucursalServicio,
            Fecha = date, HoraInicio = TimeSpan.FromHours(8 + i), HoraFin = TimeSpan.FromHours(8.5 + i), PrecioReservado = 100,
            Estado = i == 3 ? "cancelada" : i == 4 ? "completada" : i == 0 ? "pendiente" : "confirmada" }).ToArray();
        setup.Citas.AddRange(appointments); await setup.SaveChangesAsync();
        // Later catalog changes must not change any reserved price or payment balance.
        offers[0].Precio = 200; await setup.SaveChangesAsync();
        var accounts = new AccountService(setup, new PasswordVerifier());
        var principals = new Dictionary<string, ClaimsPrincipal>();
        foreach (var (key, user) in users) principals.Add(key, (await accounts.PrincipalAsync(user, default))!);
        PaymentService Service(HairFlowContext db) => new(db, new(db, new PasswordVerifier()), new(db, TimeProvider.System), new(db, TimeProvider.System), TimeProvider.System);
        int checks = 0;
        void Check(bool condition, string name) { if (!condition) throw new Exception("Pagos: " + name); checks++; Console.WriteLine("OK " + name); }
        PagoForm Form(int index, decimal amount, string method, string reference) => new()
            { IdCita = appointments[index].IdCita, Monto = amount, MetodoPago = method, Referencia = tag + ":" + reference };
        async Task<PaymentResult> Register(string who, PagoForm form)
        { await using var db = await Context(); return await Service(db).RegisterAsync(principals[who], form, default); }
        async Task<PaymentResult> Confirm(string who, int id, bool manual = false)
        { await using var db = await Context(); return await Service(db).ConfirmAsync(principals[who], id, manual, default); }
        async Task<List<Pago>> Rows(int index)
        { await using var db = await Context(); return await db.Pagos.AsNoTracking().Where(p => p.IdCita == appointments[index].IdCita).ToListAsync(); }

        foreach (var amount in new[] { 0m, -1m, .001m, 10.001m, 100000000m, 100.01m })
            Check(!(await Register("owner", Form(0, amount, "efectivo", "badamount"))).Success, "importe rechazado " + amount);
        Check(!(await Register("owner", Form(0, 10, "tarjeta", "badmethod"))).Success, "método inválido");
        foreach (var reference in new[] { "", new string('a', 101), "ref con espacios" })
        {
            var form = Form(0, 10, "qr", "invalid"); form.Referencia = reference;
            Check(!(await Register("owner", form)).Success, "referencia inválida");
        }
        foreach (var who in new[] { "other", "client", "employee" })
            Check(!(await Register(who, Form(0, 10, "efectivo", who))).Success, "registro denegado " + who);
        Check(!(await Register("manager", Form(8, 10, "efectivo", "branch"))).Success, "encargado fuera de sucursal");
        var branchPayment = await Register("owner", Form(8, 10, "efectivo", "branch-owner"));
        Check(branchPayment.Success && !(await Confirm("manager", branchPayment.Id!.Value)).Success, "encargado no confirma pago de sucursal ajena");
        Check(!(await Register("owner", Form(3, 10, "efectivo", "cancel"))).Success, "cita cancelada rechaza registro");

        // Inject only an audit-write failure in the isolated test context, after the payment write.
        var rolledBack = false;
        await using (var db = await Context(rejectAudit: true))
        {
            try { await Service(db).RegisterAsync(principals["owner"], Form(7, 20, "efectivo", "rollback-register"), default); }
            catch (DbUpdateException ex) when (ex.InnerException is SyntheticAuditException) { rolledBack = true; }
        }
        Check(rolledBack && (await Rows(7)).Count == 0, "fallo de auditoría revierte registro completo");
        var rollbackPayment = await Register("owner", Form(7, 20, "efectivo", "rollback-confirm"));
        rolledBack = false;
        await using (var db = await Context(rejectAudit: true))
        {
            try { await Service(db).ConfirmAsync(principals["owner"], rollbackPayment.Id!.Value, false, default); }
            catch (DbUpdateException ex) when (ex.InnerException is SyntheticAuditException) { rolledBack = true; }
        }
        Check(rolledBack && (await Rows(7)).Single().Estado == "pendiente", "fallo de auditoría revierte confirmación");

        var partialForm = Form(0, 30.25m, "efectivo", "partial");
        var partial = await Register("owner", partialForm);
        Check(partial.Success && (await Rows(0)).Single().Estado == "pendiente", "anticipo registrado pendiente");
        foreach (var who in new[] { "other", "client", "employee" })
            Check(!(await Confirm(who, partial.Id!.Value)).Success, "confirmación denegada " + who);
        Check((await Confirm("manager", partial.Id!.Value)).Success, "encargado confirma parcial");
        Check((await Confirm("owner", partial.Id.Value)).Repeated, "confirmación repetida idempotente");
        var replay = await Register("owner", partialForm);
        Check(replay.Repeated && replay.Id == partial.Id, "registro repetido idempotente");
        partialForm.Monto = 31;
        Check(!(await Register("owner", partialForm)).Success, "referencia con importe diferente rechazada");
        Check(!(await Register("owner", Form(1, 30.25m, "efectivo", "partial"))).Success, "referencia global única entre citas");
        Check(!(await Register("owner", Form(0, 70, "efectivo", "over"))).Success, "sobrepago parcial rechazado");
        var rest = await Register("manager", Form(0, 69.75m, "qr", "rest"));
        Check(rest.Success, "resto registrado por encargado");
        Check(!(await Confirm("owner", rest.Id!.Value)).Success, "QR requiere verificación manual");
        Check((await Confirm("owner", rest.Id.Value, true)).Success, "QR confirmado manualmente");
        Check((await Rows(0)).Where(p => p.Estado == "confirmado").Sum(p => p.Monto) == 100, "pago completo conserva precio reservado");
        Check(!(await Register("owner", Form(0, .01m, "efectivo", "full"))).Success, "saldo cero rechaza nuevos pagos");

        var completed = await Register("owner", Form(4, 10, "transferencia", "completed"));
        Check(completed.Success && !(await Confirm("owner", completed.Id!.Value)).Success, "transferencia completada exige verificación");
        Check((await Confirm("owner", completed.Id!.Value, true)).Success, "cobro en cita completada");
        var cancelLater = await Register("owner", Form(5, 10, "efectivo", "cancel-later"));
        await using (var db = await Context())
            await db.Citas.Where(c => c.IdCita == appointments[5].IdCita).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, "cancelada"));
        Check(!(await Confirm("owner", cancelLater.Id!.Value)).Success, "cancelación posterior impide confirmar");

        // Terminal records represent legacy/external manual states; service must never reactivate them.
        foreach (var state in new[] { "anulado", "devuelto" })
        {
            var result = await Register("owner", Form(6, 10, "efectivo", state));
            await using (var db = await Context())
                await db.Pagos.Where(p => p.IdPago == result.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Estado, state));
            Check(!(await Confirm("owner", result.Id!.Value)).Success, "estado terminal " + state);
        }
        // Two independent open connections released together.
        async Task<PaymentResult[]> Concurrent(Func<PaymentService, Task<PaymentResult>> a, Func<PaymentService, Task<PaymentResult>> b)
        {
            await using var first = await Context(); await using var second = await Context();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<PaymentResult> Attempt(HairFlowContext context, Func<PaymentService, Task<PaymentResult>> action)
            { await gate.Task; return await action(Service(context)); }
            var one = Attempt(first, a); var two = Attempt(second, b); gate.SetResult();
            return await Task.WhenAll(one, two);
        }
        var raceA = await Register("owner", Form(1, 60, "efectivo", "race-a"));
        var raceB = await Register("owner", Form(1, 60, "efectivo", "race-b"));
        var concurrent = await Concurrent(s => s.ConfirmAsync(principals["owner"], raceA.Id!.Value, false, default),
            s => s.ConfirmAsync(principals["manager"], raceB.Id!.Value, false, default));
        Check(concurrent.Count(r => r.Success) == 1 && (await Rows(1)).Where(p => p.Estado == "confirmado").Sum(p => p.Monto) == 60,
            "dos confirmaciones simultáneas no sobrepagan");
        var sameForm = Form(2, 100, "efectivo", "same");
        concurrent = await Concurrent(s => s.RegisterAsync(principals["owner"], sameForm, default), s => s.RegisterAsync(principals["manager"], sameForm, default));
        Check(concurrent.All(r => r.Success) && concurrent[0].Id == concurrent[1].Id && (await Rows(2)).Count == 1, "registro concurrente única referencia");
        int sameId = concurrent[0].Id!.Value;
        concurrent = await Concurrent(s => s.ConfirmAsync(principals["owner"], sameId, false, default), s => s.ConfirmAsync(principals["manager"], sameId, false, default));
        Check(concurrent.All(r => r.Success) && concurrent.Count(r => r.Repeated) == 1, "doble confirmación concurrente idempotente");

        await using (var db = await Context())
        {
            var paymentService = Service(db);
            Check((await paymentService.ListAsync(principals["client"], appointments[0].IdCita, default)).Count == 2, "cliente lee pagos propios");
            foreach (var who in new[] { "client2", "other", "employee" })
                Check((await paymentService.ListAsync(principals[who], appointments[0].IdCita, default)).Count == 0, "lectura denegada " + who);
            Check(await db.Auditoria.CountAsync(a => a.Tabla == "pagos" && a.Accion == "confirmar" && a.Detalle!.StartsWith($"Pago {sameId};")) == 1,
                "confirmación auditada exactamente una vez");
            Check(await db.Auditoria.CountAsync(a => a.Tabla == "pagos" && a.Accion == "registrar" && a.Detalle!.StartsWith($"Pago {sameId};")) == 1,
                "registro auditado exactamente una vez");
            Check(await db.Auditoria.AnyAsync(a => a.Tabla == "pagos" && a.IdUsuario == users["manager"].IdUsuario && a.Detalle!.StartsWith($"Pago {partial.Id};")), "auditoría identifica operador");
            await db.Encargadossucursal.Where(a => a.IdUsuario == users["manager"].IdUsuario).ExecuteUpdateAsync(s => s.SetProperty(a => a.Activo, false));
        }
        Check(!(await Register("manager", Form(7, 10, "efectivo", "revoked"))).Success, "asignación revocada con sesión anterior");
        await using (var db = await Context())
            await db.Usuarios.Where(u => u.IdUsuario == users["owner"].IdUsuario).ExecuteUpdateAsync(s => s.SetProperty(u => u.Activo, false));
        Check(!(await Register("owner", Form(7, 10, "efectivo", "role-revoked"))).Success, "cuenta desactivada con sesión anterior");
        Console.WriteLine($"Pagos: {checks} comprobaciones aprobadas. Datos sintéticos conservados: {tag}. Sin DDL ni escrituras en bddtproy.");
    }

    private sealed class SyntheticAuditException : Exception { }
    private sealed class RejectPaymentAudit : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO `auditoria`", StringComparison.OrdinalIgnoreCase))
                throw new SyntheticAuditException();
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
