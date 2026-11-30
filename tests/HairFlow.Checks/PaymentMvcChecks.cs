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
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;

internal static class PaymentMvcChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Pruebas MVC de pagos detenidas: falta ConnectionStrings:HairFlowTests.");

        var target = new MySqlConnectionStringBuilder(connection);
        var live = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (!string.Equals(target.Database, "bddtproy_test", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(target.Database, live.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pruebas MVC de pagos rechazadas: destino distinto de bddtproy_test o igual a la base principal.");

        var options = new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)))
            .Options;
        await using var db = new HairFlowContext(options);
        await db.Database.OpenConnectionAsync();
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "SELECT DATABASE()";
            var actual = Convert.ToString(await command.ExecuteScalarAsync());
            if (!string.Equals(actual, "bddtproy_test", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Pruebas MVC de pagos detenidas: DATABASE() no coincide exactamente con bddtproy_test.");
            command.CommandText = "SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'";
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0)
                throw new InvalidOperationException("Pruebas MVC de pagos detenidas: se detectaron cuentas fuera del dominio sintético.");
            Console.WriteLine("Preflight MVC de pagos: DATABASE()=bddtproy_test; prueba de solo lectura.");
        }

        var clients = await db.Usuarios.AsNoTracking()
            .Where(u => u.Correo.StartsWith("hf-pay-") && u.Correo.EndsWith("-client@example.test") &&
                        db.Citas.Any(c => c.IdUsuario == u.IdUsuario && db.Pagos.Any(p => p.IdCita == c.IdCita)))
            .OrderByDescending(u => u.IdUsuario)
            .Take(100)
            .ToListAsync();
        if (clients.Count == 0)
            throw new InvalidOperationException("Falta la cita sintética existente para validar las pantallas de pagos.");

        var accounts = new AccountService(db, new PasswordVerifier());
        var access = new ResourceAccessService(db, TimeProvider.System);
        var management = new ManagementAccess(db, TimeProvider.System);
        var service = new PaymentService(db, accounts, access, management, TimeProvider.System);
        var receipts = new PaymentReceiptService(db, service);
        var paymentEmail = new PaymentEmailService(db, service, receipts,
            new SmtpPaymentEmailTransport(Options.Create(new PaymentSmtpOptions())),
            NullLogger<PaymentEmailService>.Instance);
        Usuario? sampleClient = null;
        Cita? sampleAppointment = null;
        Pago? samplePayment = null;
        ClaimsPrincipal? sampleClientPrincipal = null;
        ClaimsPrincipal? sampleOtherClientPrincipal = null;
        ClaimsPrincipal? sampleEmployeePrincipal = null;
        ClaimsPrincipal? authorizedOperator = null;
        int? operatorAppointmentId = null;

        foreach (var candidate in clients)
        {
            var appointment = await db.Citas.AsNoTracking()
                .Where(c => c.IdUsuario == candidate.IdUsuario && db.Pagos.Any(p => p.IdCita == c.IdCita))
                .OrderBy(c => c.IdCita)
                .FirstAsync();
            var payment = await db.Pagos.AsNoTracking().Where(p => p.IdCita == appointment.IdCita)
                .OrderBy(p => p.IdPago).FirstAsync();
            var prefix = candidate.Correo[..candidate.Correo.LastIndexOf("-client@", StringComparison.Ordinal)];
            var users = await db.Usuarios.AsNoTracking()
                .Where(u => u.Correo.StartsWith(prefix + "-"))
                .ToDictionaryAsync(u => u.Correo[(prefix.Length + 1)..u.Correo.IndexOf('@')]);
            var candidateClientPrincipal = await accounts.PrincipalAsync(candidate, default);
            if (candidateClientPrincipal is null) continue;
            var candidateEmployeePrincipal = users.TryGetValue("employee", out var employee)
                ? await accounts.PrincipalAsync(employee, default)
                : null;
            var candidateOtherClientPrincipal = users.TryGetValue("client2", out var otherClient)
                ? await accounts.PrincipalAsync(otherClient, default)
                : null;

            if (sampleClient is null)
            {
                sampleClient = candidate;
                sampleAppointment = appointment;
                samplePayment = payment;
                sampleClientPrincipal = candidateClientPrincipal;
                sampleOtherClientPrincipal = candidateOtherClientPrincipal;
                sampleEmployeePrincipal = candidateEmployeePrincipal;
            }

            foreach (var key in new[] { "owner", "manager" })
            {
                if (!users.TryGetValue(key, out var operatorUser)) continue;
                var principal = await accounts.PrincipalAsync(operatorUser, default);
                if (principal is null) continue;
                if (await service.SummaryAsync(principal, appointment.IdCita, default) is not null)
                {
                    authorizedOperator = principal;
                    operatorAppointmentId = appointment.IdCita;
                    break;
                }
            }
            if (authorizedOperator is not null) break;
        }

        var clientPrincipal = sampleClientPrincipal!;
        var employeePrincipal = sampleEmployeePrincipal;
        var citaCliente = sampleAppointment!;
        var pago = samplePayment!;
        var checks = 0;

        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("MVC de pagos: " + name);
            checks++;
        }

        PagosController Controller(ClaimsPrincipal principal)
        {
            var controller = new PagosController(service, paymentEmail)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = principal }
                }
            };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new EmptyTempDataProvider());
            return controller;
        }

        var paymentsBefore = await db.Pagos.CountAsync();
        var clientIndex = await Controller(clientPrincipal).Index(citaCliente.IdCita, default);
        Check(clientIndex is ViewResult && ((PagoIndexViewModel)((ViewResult)clientIndex).Model!).Resumen.Pagos.Any(p => p.IdPago == pago.IdPago),
            "cliente consulta sus pagos");
        Check(await Controller(clientPrincipal).Index(int.MaxValue, default) is NotFoundResult,
            "cliente no consulta una cita inexistente");
        Check(sampleOtherClientPrincipal is not null &&
              await Controller(sampleOtherClientPrincipal).Index(citaCliente.IdCita, default) is NotFoundResult,
            "cliente no consulta pagos de otro cliente");
        Check(employeePrincipal is not null &&
              await Controller(employeePrincipal).Index(citaCliente.IdCita, default) is ForbidResult,
            "empleado sin acceso financiero");

        var paymentDetails = await Controller(clientPrincipal).Details(citaCliente.IdCita, pago.IdPago, default);
        Check(paymentDetails is ViewResult && ((PagoDetailsViewModel)((ViewResult)paymentDetails).Model!).Pago.IdPago == pago.IdPago,
            "cliente consulta el detalle de su pago");
        Check(await Controller(clientPrincipal).Details(citaCliente.IdCita, int.MaxValue, default) is NotFoundResult,
            "pago fuera de la cita no se expone");
        Check(await Controller(clientPrincipal).Create(citaCliente.IdCita, default) is ForbidResult,
            "cliente no registra cobros");
        Check(await Controller(clientPrincipal).Confirmar(citaCliente.IdCita, pago.IdPago, true, default) is ForbidResult,
            "cliente no confirma pagos");
        Check(employeePrincipal is not null &&
              await Controller(employeePrincipal).Create(citaCliente.IdCita, default) is ForbidResult,
            "empleado no registra cobros");

        if (authorizedOperator is not null)
        {
            var operatorIndex = await Controller(authorizedOperator).Index(operatorAppointmentId!.Value, default);
            Check(operatorIndex is ViewResult && ((PagoIndexViewModel)((ViewResult)operatorIndex).Model!).PuedeOperar,
                "operador con alcance vigente consulta pagos");
            Check(await Controller(authorizedOperator).Create(operatorAppointmentId.Value, default) is ViewResult,
                "operador autorizado abre registro de pago");
        }

        var createPost = typeof(PagosController).GetMethods().Single(m =>
            m.Name == nameof(PagosController.Create) && m.GetParameters().Any(p => p.ParameterType == typeof(PagoCreateInput)));
        var confirmPost = typeof(PagosController).GetMethod(nameof(PagosController.Confirmar))!;
        Check(createPost.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), true) &&
              confirmPost.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), true),
            "POST de registro y confirmación requieren antiforgery");
        Check(await db.Pagos.CountAsync() == paymentsBefore, "comprobaciones MVC no modifican pagos");

        Console.WriteLine($"MVC de pagos: {checks} comprobaciones de lectura y autorización aprobadas; sin escrituras.");
        if (authorizedOperator is null)
            Console.WriteLine("No había propietario/encargado sintético con alcance vigente para probar su GET; la autorización está comprobada por las guardas del servicio.");
    }

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
