using System.IO;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Claims;
using HairFlow.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MailKit;
using MailKit.Net.Smtp;

namespace HairFlow.Services;

public enum PaymentEmailStatus
{
    Sent,
    NotConfigured,
    NotEligible,
    Failed
}

public sealed record PaymentEmailResult(PaymentEmailStatus Status);

public interface IPaymentEmailTransport
{
    bool IsConfigured { get; }
    Task SendAsync(string recipient, string subject, string body,
        string attachmentName, byte[] pdf, CancellationToken ct);
}

public sealed class PaymentEmailService(
    HairFlowContext db,
    PaymentService payments,
    PaymentReceiptService receipts,
    IPaymentEmailTransport transport,
    ILogger<PaymentEmailService> logger)
{
    public async Task<PaymentEmailResult> SendConfirmedReceiptAsync(
        ClaimsPrincipal caller, int appointmentId, int paymentId, CancellationToken ct)
    {
        if (!CanManagePayments(caller)) return new(PaymentEmailStatus.NotEligible);
        if (!transport.IsConfigured) return new(PaymentEmailStatus.NotConfigured);

        try
        {
            var summary = await payments.SummaryAsync(caller, appointmentId, ct);
            var payment = summary?.Pagos.SingleOrDefault(p =>
                p.IdPago == paymentId && p.IdCita == appointmentId && p.Estado == "confirmado");
            if (payment is null) return new(PaymentEmailStatus.NotEligible);

            var recipient = await (from cita in db.Citas.AsNoTracking()
                                   join usuario in db.Usuarios.AsNoTracking() on cita.IdUsuario equals usuario.IdUsuario
                                   where cita.IdCita == appointmentId
                                   select usuario.Correo).SingleOrDefaultAsync(ct);
            if (!MailAddress.TryCreate(recipient, out var address))
            {
                logger.LogWarning("Payment receipt email skipped for payment {PaymentId}: invalid registered address.", paymentId);
                return new(PaymentEmailStatus.Failed);
            }

            var pdf = await receipts.GenerateAsync(caller, appointmentId, paymentId, ct);
            if (pdf is null || pdf.Length == 0) return new(PaymentEmailStatus.NotEligible);

            await transport.SendAsync(
                address.Address,
                $"Comprobante interno de pago HF-P-{paymentId}",
                $"Adjuntamos el comprobante interno de pago HF-P-{paymentId}. Este documento no es una factura fiscal oficial.",
                $"HairFlow-comprobante-{paymentId}.pdf",
                pdf,
                ct);
            return new(PaymentEmailStatus.Sent);
        }
        catch (Exception ex) when (IsDeliveryFailure(ex))
        {
            logger.LogError("Payment receipt email failed for payment {PaymentId} ({FailureType}).",
                paymentId, ex.GetType().Name);
            return new(PaymentEmailStatus.Failed);
        }
    }

    private static bool CanManagePayments(ClaimsPrincipal caller)
        => (caller.IsInRole("propietario") || caller.IsInRole("encargado")) &&
           caller.HasClaim("permission", "registrarPagos");

    private static bool IsDeliveryFailure(Exception exception)
        => exception is ProtocolException or ServiceNotAuthenticatedException or ServiceNotConnectedException
            or SmtpCommandException or SmtpProtocolException or SmtpServiceNotAuthenticatedException
            or MailKit.Security.AuthenticationException or IOException or SocketException or System.Security.Authentication.AuthenticationException
            or OperationCanceledException or TimeoutException or InvalidOperationException or ArgumentException
            || DatabaseErrors.IsDataFailure(exception);
}
