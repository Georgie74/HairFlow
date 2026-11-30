using System.Net.Mail;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace HairFlow.Services;

public sealed class PaymentSmtpOptions
{
    public const string SectionName = "PaymentEmail:Smtp";

    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "HairFlow";
    public string SecurityMode { get; set; } = "StartTls";
    public int TimeoutSeconds { get; set; } = 15;
}

public sealed class SmtpPaymentEmailTransport(IOptions<PaymentSmtpOptions> options) : IPaymentEmailTransport
{
    private readonly PaymentSmtpOptions settings = options.Value;

    public bool IsConfigured
        => !string.IsNullOrWhiteSpace(settings.Host)
           && settings.Port is > 0 and <= 65535
           && !string.IsNullOrWhiteSpace(settings.UserName)
           && !string.IsNullOrWhiteSpace(settings.Password)
           && MailAddress.TryCreate(settings.FromAddress, out _)
           && !string.IsNullOrWhiteSpace(settings.FromName)
           && !settings.FromName.Contains('\r') && !settings.FromName.Contains('\n')
           && settings.TimeoutSeconds is > 0 and <= 120
           && TryGetSecurityOptions(settings.SecurityMode, out _);

    public async Task SendAsync(string recipient, string subject, string body,
        string attachmentName, byte[] pdf, CancellationToken ct)
    {
        if (!IsConfigured || !TryGetSecurityOptions(settings.SecurityMode, out var security))
            throw new InvalidOperationException("El transporte SMTP de pagos no está configurado.");

        if (!MailAddress.TryCreate(recipient, out var recipientAddress))
            throw new ArgumentException("La dirección registrada no es válida.", nameof(recipient));

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(new MailboxAddress("", recipientAddress.Address));
        message.Subject = subject;
        var content = new BodyBuilder { TextBody = body };
        content.Attachments.Add(attachmentName, pdf, new ContentType("application", "pdf"));
        message.Body = content.ToMessageBody();

        using var client = new MailKit.Net.Smtp.SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };
        await client.ConnectAsync(settings.Host, settings.Port, security, ct);
        await client.AuthenticateAsync(settings.UserName, settings.Password, ct);
        var result = await client.SendAsync(new FormatOptions(), new SmtpSendRequest(message), ct);
        if (result.RejectedRecipients.Count != 0 ||
            !result.AcceptedRecipients.Any(address => string.Equals(address.Address, recipientAddress.Address, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("El servidor SMTP no aceptó el destinatario.");
        await client.DisconnectAsync(true, CancellationToken.None);
    }

    private static bool TryGetSecurityOptions(string? mode, out SecureSocketOptions security)
    {
        if (string.Equals(mode, "SslOnConnect", StringComparison.OrdinalIgnoreCase))
        {
            security = SecureSocketOptions.SslOnConnect;
            return true;
        }
        if (string.Equals(mode, "StartTls", StringComparison.OrdinalIgnoreCase))
        {
            security = SecureSocketOptions.StartTls;
            return true;
        }
        security = default;
        return false;
    }
}
