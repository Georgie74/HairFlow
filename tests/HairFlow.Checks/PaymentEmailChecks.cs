using System.Security.Claims;
using HairFlow.Controllers;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using PdfSharp.Pdf.IO;

internal static class PaymentEmailChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Pruebas de correo detenidas: falta ConnectionStrings:HairFlowTests.");

        var target = new MySqlConnectionStringBuilder(connection);
        var live = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (!string.Equals(target.Database, "bddtproy_test", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(target.Database, live.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pruebas de correo rechazadas: destino distinto de bddtproy_test o igual a la base principal.");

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
                throw new InvalidOperationException("Pruebas de correo detenidas: DATABASE() no coincide exactamente con bddtproy_test.");
            command.CommandText = "SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'";
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0)
                throw new InvalidOperationException("Pruebas de correo detenidas: se detectaron cuentas fuera del dominio sintético.");
            Console.WriteLine("Preflight de correo: DATABASE()=bddtproy_test; transporte SMTP real desactivado.");
        }

        var initialPaymentCount = await db.Pagos.CountAsync();
        var accounts = new AccountService(db, new PasswordVerifier());
        var paymentService = new PaymentService(
            db, accounts, new ResourceAccessService(db, TimeProvider.System),
            new ManagementAccess(db, TimeProvider.System), TimeProvider.System);
        var receipts = new PaymentReceiptService(db, paymentService);
        Usuario? sampleClient = null;
        ClaimsPrincipal? clientPrincipal = null;
        ClaimsPrincipal? operatorPrincipal = null;
        Cita? confirmedAppointment = null;
        Pago? confirmedPayment = null;

        var clients = await db.Usuarios.AsNoTracking()
            .Where(u => u.Activo && u.Correo.StartsWith("hf-pay-") && u.Correo.EndsWith("-client@example.test") &&
                        db.Citas.Any(c => c.IdUsuario == u.IdUsuario && db.Pagos.Any(p => p.IdCita == c.IdCita && p.Estado == "confirmado")))
            .OrderByDescending(u => u.IdUsuario)
            .Take(100)
            .ToListAsync();

        foreach (var candidate in clients)
        {
            var client = await accounts.PrincipalAsync(candidate, default);
            if (client is null) continue;
            var prefix = candidate.Correo[..candidate.Correo.LastIndexOf("-client@", StringComparison.Ordinal)];
            var users = await db.Usuarios.AsNoTracking()
                .Where(u => u.Correo.StartsWith(prefix + "-"))
                .ToDictionaryAsync(u => u.Correo[(prefix.Length + 1)..u.Correo.IndexOf('@')]);
            var appointments = await db.Citas.AsNoTracking()
                .Where(c => c.IdUsuario == candidate.IdUsuario &&
                            db.Pagos.Any(p => p.IdCita == c.IdCita && p.Estado == "confirmado"))
                .OrderBy(c => c.IdCita)
                .ToListAsync();

            foreach (var appointment in appointments)
            {
                var confirmed = await db.Pagos.AsNoTracking()
                    .Where(p => p.IdCita == appointment.IdCita && p.Estado == "confirmado")
                    .OrderBy(p => p.IdPago)
                    .FirstAsync();
                foreach (var key in new[] { "owner", "manager" })
                {
                    if (!users.TryGetValue(key, out var user)) continue;
                    var operatorUser = await accounts.PrincipalAsync(user, default);
                    if (operatorUser is null ||
                        await paymentService.SummaryAsync(operatorUser, appointment.IdCita, default) is null)
                        continue;

                    sampleClient = candidate;
                    clientPrincipal = client;
                    operatorPrincipal = operatorUser;
                    confirmedAppointment = appointment;
                    confirmedPayment = confirmed;
                    break;
                }
                if (operatorPrincipal is not null) break;
            }
            if (operatorPrincipal is not null) break;
        }

        if (sampleClient is null || clientPrincipal is null || operatorPrincipal is null ||
            confirmedAppointment is null || confirmedPayment is null)
            throw new InvalidOperationException("Falta un pago confirmado sintético con cliente y operador vigentes para validar el correo.");

        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Correo de comprobante: " + name);
            checks++;
        }

        Check(!new SmtpPaymentEmailTransport(Options.Create(new PaymentSmtpOptions())).IsConfigured,
            "SMTP permanece desactivado sin configuración");
        var configuredSmtp = new SmtpPaymentEmailTransport(Options.Create(new PaymentSmtpOptions
        {
            Host = "smtp.example.test",
            UserName = "hairflow-test",
            Password = "test-placeholder",
            FromAddress = "comprobantes@example.test"
        }));
        Check(configuredSmtp.IsConfigured, "opciones SMTP completas se reconocen sin conectar");

        var transport = new FakeTransport();
        var emailService = CreateEmailService(transport);
        var sent = await emailService.SendConfirmedReceiptAsync(
            operatorPrincipal, confirmedAppointment.IdCita, confirmedPayment.IdPago, default);
        Check(sent.Status == PaymentEmailStatus.Sent && transport.Attempts == 1, "envío simulado de pago confirmado");
        var message = transport.Messages.Single();
        Check(message.Recipient == sampleClient.Correo, "destinatario tomado del correo del titular en BD");
        Check(message.AttachmentName == $"HairFlow-comprobante-{confirmedPayment.IdPago}.pdf" &&
              message.Pdf.Length > 0, "adjunto PDF generado por PaymentReceiptService");
        using (var pdf = PdfReader.Open(new MemoryStream(message.Pdf), PdfDocumentOpenMode.Import))
            Check(pdf.PageCount > 0, "adjunto PDF estructuralmente válido");
        Check(message.Subject.Contains($"HF-P-{confirmedPayment.IdPago}", StringComparison.Ordinal) &&
              message.Body.Contains("no es una factura fiscal oficial", StringComparison.Ordinal),
            "contenido identifica comprobante interno, no factura fiscal");

        var clientAttempt = await emailService.SendConfirmedReceiptAsync(
            clientPrincipal, confirmedAppointment.IdCita, confirmedPayment.IdPago, default);
        Check(clientAttempt.Status == PaymentEmailStatus.NotEligible && transport.Attempts == 1,
            "cliente no puede activar el envío");

        var disabledTransport = new FakeTransport { IsConfigured = false };
        var disabled = await CreateEmailService(disabledTransport).SendConfirmedReceiptAsync(
            operatorPrincipal, confirmedAppointment.IdCita, confirmedPayment.IdPago, default);
        Check(disabled.Status == PaymentEmailStatus.NotConfigured && disabledTransport.Attempts == 0,
            "sin configuración no se contacta SMTP");

        foreach (var state in new[] { "pendiente", "anulado", "devuelto" })
        {
            var candidates = await db.Pagos.AsNoTracking()
                .Where(p => p.Estado == state && db.Citas.Any(c => c.IdCita == p.IdCita && c.IdUsuario == sampleClient.IdUsuario))
                .OrderBy(p => p.IdPago)
                .ToListAsync();
            Pago? inaccessibleCandidate = null;
            foreach (var candidate in candidates)
            {
                if (await paymentService.SummaryAsync(operatorPrincipal, candidate.IdCita, default) is not null)
                {
                    inaccessibleCandidate = candidate;
                    break;
                }
            }
            if (inaccessibleCandidate is null)
                throw new InvalidOperationException($"Falta un pago sintético en estado {state} dentro del alcance autorizado.");

            var before = transport.Attempts;
            var result = await emailService.SendConfirmedReceiptAsync(
                operatorPrincipal, inaccessibleCandidate.IdCita, inaccessibleCandidate.IdPago, default);
            Check(result.Status == PaymentEmailStatus.NotEligible && transport.Attempts == before,
                $"estado {state} no genera correo");
        }

        var failingTransport = new FakeTransport { ThrowOnSend = true };
        var failed = await CreateEmailService(failingTransport).SendConfirmedReceiptAsync(
            operatorPrincipal, confirmedAppointment.IdCita, confirmedPayment.IdPago, default);
        Check(failed.Status == PaymentEmailStatus.Failed && failingTransport.Attempts == 1,
            "fallo de transporte se devuelve sin excepción al flujo MVC");
        Check(await db.Pagos.AsNoTracking().AnyAsync(p =>
                  p.IdPago == confirmedPayment.IdPago && p.IdCita == confirmedAppointment.IdCita && p.Estado == "confirmado"),
            "fallo de correo no altera pago confirmado");

        var repeatedTransport = new FakeTransport();
        var repeatedEmail = CreateEmailService(repeatedTransport);
        var controller = new PagosController(paymentService, repeatedEmail)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = operatorPrincipal }
            }
        };
        controller.TempData = new TempDataDictionary(controller.HttpContext, new EmptyTempDataProvider());
        var repeatResult = await controller.Confirmar(
            confirmedAppointment.IdCita, confirmedPayment.IdPago, true, default);
        Check(repeatResult is RedirectToActionResult && repeatedTransport.Attempts == 0,
            "confirmación repetida no reenvía correo");
        Check(await db.Pagos.CountAsync() == initialPaymentCount, "pruebas no escriben pagos");
        Console.WriteLine($"Correo de comprobante: {checks} comprobaciones aprobadas; sin envíos reales ni escrituras.");

        PaymentEmailService CreateEmailService(IPaymentEmailTransport sender)
            => new(db, paymentService, receipts, sender, NullLogger<PaymentEmailService>.Instance);
    }

    private sealed class FakeTransport : IPaymentEmailTransport
    {
        public bool IsConfigured { get; set; } = true;
        public bool ThrowOnSend { get; set; }
        public int Attempts { get; private set; }
        public List<CapturedMessage> Messages { get; } = [];

        public Task SendAsync(string recipient, string subject, string body,
            string attachmentName, byte[] pdf, CancellationToken ct)
        {
            Attempts++;
            if (ThrowOnSend) throw new IOException("simulated SMTP connection failure");
            Messages.Add(new CapturedMessage(recipient, subject, body, attachmentName, pdf.ToArray()));
            return Task.CompletedTask;
        }
    }

    private sealed record CapturedMessage(string Recipient, string Subject, string Body, string AttachmentName, byte[] Pdf);

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
