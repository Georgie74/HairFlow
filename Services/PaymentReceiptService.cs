using System.Security.Claims;
using System.Globalization;
using HairFlow.Data;
using Microsoft.EntityFrameworkCore;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace HairFlow.Services;

public sealed class PaymentReceiptService(HairFlowContext db, PaymentService payments)
{
    private static readonly object FontLock = new();
    public async Task<byte[]?> GenerateAsync(ClaimsPrincipal caller, int appointmentId, int paymentId, CancellationToken ct)
    {
        // A consistent read snapshot covers authorization, state and document metadata. No writes.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var summary = await payments.SummaryAsync(caller, appointmentId, ct);
        var payment = summary?.Pagos.SingleOrDefault(p => p.IdPago == paymentId && p.Estado == "confirmado");
        if (payment is null) return null;
        var info = await (from c in db.Citas.AsNoTracking()
                          join offer in db.Sucursalservicios on c.IdSucursalServicio equals offer.IdSucursalServicio
                          join service in db.Servicios on offer.IdServicio equals service.IdServicio
                          join branch in db.Sucursales on offer.IdSucursal equals branch.IdSucursal
                          join business in db.Barberias on branch.IdBarberia equals business.IdBarberia
                          where c.IdCita == appointmentId
                          select new { Business = business.Nombre, Branch = branch.Nombre, Service = service.Nombre }).SingleAsync(ct);
        await tx.CommitAsync(ct);
        lock (FontLock)
        {
            if (GlobalFontSettings.FontResolver is null) GlobalFontSettings.FontResolver = new ReceiptFontResolver();
        }
        var doc = new Document();
        doc.Info.Title = $"HairFlow - Comprobante interno HF-P-{payment.IdPago}";
        doc.Info.Author = "HairFlow";
        doc.Styles["Normal"]!.Font.Name = "HairFlow Receipt";
        doc.Styles["Normal"]!.Font.Size = 11;
        doc.Styles["Normal"]!.ParagraphFormat.SpaceAfter = Unit.FromPoint(10);
        var section = doc.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromCentimeter(2);
        var title = section.AddParagraph("HairFlow");
        title.Format.Font.Size = 28;
        title.Format.Font.Color = Color.FromRgb(198,166,103);
        section.AddParagraph("Comprobante interno de pago").Format.Font.Size = 19;
        section.AddParagraph("No es una factura fiscal oficial.");
        section.AddParagraph($"Identificador: HF-P-{payment.IdPago}");
        section.AddParagraph($"Fecha de registro del pago: {payment.FechaPago:dd/MM/yyyy HH:mm} (Bolivia)");
        section.AddParagraph($"Cita: {appointmentId}");
        section.AddParagraph("Barbería: " + Wrap(info.Business));
        section.AddParagraph("Sucursal: " + Wrap(info.Branch));
        section.AddParagraph("Servicio: " + Wrap(info.Service));
        section.AddParagraph("Importe de este pago: Bs. " + payment.Monto.ToString("0.00", CultureInfo.InvariantCulture)).Format.Font.Size = 16;
        section.AddParagraph("Método de pago: " + payment.MetodoPago);
        if (!string.IsNullOrWhiteSpace(payment.Referencia)) section.AddParagraph("Referencia: " + Wrap(payment.Referencia));
        section.AddParagraph("Estado: confirmado");
        section.AddParagraph("Este documento acredita únicamente el pago indicado, que puede ser parcial. No implica que la cita esté pagada en su totalidad.");
        section.Footers.Primary.AddParagraph("HairFlow | Comprobante interno de pago");
        var renderer = new PdfDocumentRenderer { Document = doc };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    // Soft wrapping for long references/names without spaces; input is text, never HTML.
    private static string Wrap(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\S{28}", "$0​");

    private sealed class ReceiptFontResolver : IFontResolver
    {
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new("NotoSans");
        public byte[] GetFont(string faceName)
        {
            using var stream = typeof(PaymentReceiptService).Assembly.GetManifestResourceStream("HairFlow.Assets.Fonts.NotoSans-Regular.ttf")
                ?? throw new InvalidOperationException("Falta la fuente del comprobante.");
            using var buffer = new MemoryStream(); stream.CopyTo(buffer); return buffer.ToArray();
        }
    }
}
