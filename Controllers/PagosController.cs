using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HairFlow.Controllers;

[Authorize(Roles = "cliente,propietario,encargado")]
public sealed class PagosController(PaymentService payments, PaymentEmailService paymentEmail) : Controller
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Comprobante(int idCita, int idPago,
        [FromServices] PaymentReceiptService receipts, CancellationToken ct)
    {
        if (!CanReadPayments(User)) return Forbid();
        var bytes = await receipts.GenerateAsync(User, idCita, idPago, ct);
        if (bytes is null) return NotFound();
        return File(bytes, "application/pdf", $"HairFlow-comprobante-{idPago}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Index(int idCita, CancellationToken ct)
    {
        if (!CanReadPayments(User)) return Forbid();
        var summary = await payments.SummaryAsync(User, idCita, ct);
        if (summary is null) return NotFound();

        return View(new PagoIndexViewModel
        {
            IdCita = idCita,
            Resumen = summary,
            PuedeOperar = CanOperatePayments(User)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int idCita, int idPago, CancellationToken ct)
    {
        if (!CanReadPayments(User)) return Forbid();
        var summary = await payments.SummaryAsync(User, idCita, ct);
        if (summary is null) return NotFound();
        var payment = summary.Pagos.SingleOrDefault(p => p.IdPago == idPago && p.IdCita == idCita);
        if (payment is null) return NotFound();

        return View(new PagoDetailsViewModel
        {
            IdCita = idCita,
            Pago = payment,
            Resumen = summary,
            PuedeOperar = CanOperatePayments(User)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int idCita, CancellationToken ct)
    {
        if (!CanOperatePayments(User)) return Forbid();
        var summary = await payments.SummaryAsync(User, idCita, ct);
        if (summary is null) return NotFound();

        return View(new PagoCreateViewModel
        {
            Form = new PagoForm { IdCita = idCita },
            Resumen = summary
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        PagoCreateInput input,
        CancellationToken ct)
    {
        if (!CanOperatePayments(User)) return Forbid();
        if (input.Form is null) return BadRequest();
        var form = input.Form;
        var summary = await payments.SummaryAsync(User, form.IdCita, ct);
        if (summary is null) return NotFound();

        var model = new PagoCreateViewModel { Form = form, Resumen = summary };
        if (!ModelState.IsValid) return View(model);

        var result = await payments.RegisterAsync(User, form, ct);
        if (!result.Success)
        {
            ModelState.AddModelError("", result.Error ?? "No se pudo registrar el pago.");
            model.Resumen = await payments.SummaryAsync(User, form.IdCita, ct) ?? summary;
            return View(model);
        }

        TempData["SuccessMessage"] = result.Repeated
            ? "La referencia ya estaba registrada; no se creó un cobro duplicado."
            : "Pago registrado en estado pendiente.";
        return RedirectToAction(nameof(Details), new { idCita = form.IdCita, idPago = result.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirmar(
        int idCita,
        int idPago,
        bool verificacionManual = false,
        CancellationToken ct = default)
    {
        if (!CanOperatePayments(User)) return Forbid();
        var summary = await payments.SummaryAsync(User, idCita, ct);
        if (summary is null || summary.Pagos.All(p => p.IdPago != idPago || p.IdCita != idCita))
            return NotFound();

        var result = await payments.ConfirmAsync(User, idPago, verificacionManual, ct);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.Error ?? "No se pudo confirmar el pago.";
        }
        else
        {
            if (result.Repeated)
            {
                TempData["SuccessMessage"] = "El pago ya estaba confirmado.";
            }
            else
            {
                var emailResult = await paymentEmail.SendConfirmedReceiptAsync(User, idCita, idPago, ct);
                TempData["SuccessMessage"] = "Pago confirmado por el operador autorizado.";
                if (emailResult.Status == PaymentEmailStatus.Sent)
                    TempData["SuccessMessage"] = "Pago confirmado y comprobante interno enviado al correo registrado del cliente.";
                else
                    TempData["WarningMessage"] = emailResult.Status == PaymentEmailStatus.NotConfigured
                        ? "El pago quedó confirmado, pero el correo no está configurado. No se envió el comprobante."
                        : "El pago quedó confirmado, pero no se pudo verificar el envío del comprobante. El cobro no se revirtió ni se repitió.";
            }
        }

        return RedirectToAction(nameof(Details), new { idCita, idPago });
    }

    private static bool CanReadPayments(System.Security.Claims.ClaimsPrincipal user)
        => user.IsInRole("cliente") || user.IsInRole("propietario") || user.IsInRole("encargado");

    private static bool CanOperatePayments(System.Security.Claims.ClaimsPrincipal user)
        => (user.IsInRole("propietario") || user.IsInRole("encargado")) &&
           user.HasClaim("permission", "registrarPagos");
}
