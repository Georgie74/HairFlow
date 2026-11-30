using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace HairFlow.Services;

public sealed class PaymentService(HairFlowContext db, AccountService accounts,
    ResourceAccessService access, ManagementAccess audit, TimeProvider clock)
{
    private const string Denied = "No se encontró el recurso autorizado para pagos.";

    // Identity comes from server authentication, roles/permissions are refreshed from DB.
    private async Task<ClaimsPrincipal?> CurrentAsync(ClaimsPrincipal caller, CancellationToken ct)
    {
        if (caller.Identity?.IsAuthenticated != true) return null;
        var id = AccountService.UserId(caller);
        var user = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.IdUsuario == id && u.Activo, ct);
        return user is null ? null : await accounts.PrincipalAsync(user, ct);
    }

    private IQueryable<Cita> Managed(ClaimsPrincipal user)
    {
        var allowed = user.HasClaim("permission", "registrarPagos");
        var owners = access.Appointments(user, "propietario").Select(c => c.IdCita);
        var managers = access.Appointments(user, "encargado").Select(c => c.IdCita);
        return db.Citas.AsNoTracking().Where(c => allowed && (owners.Contains(c.IdCita) || managers.Contains(c.IdCita)));
    }

    private IQueryable<Cita> ReadableManaged(ClaimsPrincipal user)
    {
        var active = Managed(user).Select(c => c.IdCita);
        var history = access.HistoricalAppointments(user, "propietario").Select(c => c.IdCita);
        var allowed = user.HasClaim("permission", "registrarPagos");
        return db.Citas.AsNoTracking().Where(c => active.Contains(c.IdCita) || (allowed && history.Contains(c.IdCita)));
    }

    public async Task<IReadOnlyList<Pago>> ListAsync(ClaimsPrincipal caller, int appointmentId, CancellationToken ct)
    {
        var user = await CurrentAsync(caller, ct);
        if (user is null) return [];
        var own = user.IsInRole("cliente") && await db.Citas.AnyAsync(c => c.IdCita == appointmentId && c.IdUsuario == AccountService.UserId(user), ct);
        if (!own && !await ReadableManaged(user).AnyAsync(c => c.IdCita == appointmentId, ct)) return [];
        return await db.Pagos.AsNoTracking().Where(p => p.IdCita == appointmentId).OrderBy(p => p.IdPago).ToListAsync(ct);
    }

    public async Task<PaymentSummary?> SummaryAsync(ClaimsPrincipal caller, int appointmentId, CancellationToken ct)
    {
        var user = await CurrentAsync(caller, ct);
        if (user is null) return null;
        var managed = ReadableManaged(user).Select(c => c.IdCita);
        var client = user.IsInRole("cliente");
        var userId = AccountService.UserId(user);
        // One SQL statement gives the price and payment rows a consistent read snapshot.
        var rows = await (from c in db.Citas.AsNoTracking()
                          where c.IdCita == appointmentId &&
                              (managed.Contains(c.IdCita) || (client && c.IdUsuario == userId))
                          join p in db.Pagos.AsNoTracking() on c.IdCita equals p.IdCita into payments
                          from p in payments.DefaultIfEmpty()
                          orderby p.IdPago
                          select new { c.PrecioReservado, Payment = p }).ToListAsync(ct);
        if (rows.Count == 0) return null;
        var list = rows.Where(r => r.Payment is not null).Select(r => r.Payment!).ToArray();
        var total = list.Where(p => p.Estado == "confirmado").Sum(p => p.Monto);
        var price = rows[0].PrecioReservado;
        return new(price, total, price - total, list);
    }

    private Task<Cita?> LockAppointmentAsync(int id, CancellationToken ct)
        => db.Citas.FromSqlInterpolated($"SELECT * FROM citas WHERE idCita={id} FOR UPDATE")
            .AsNoTracking().SingleOrDefaultAsync(ct);

    private async Task<bool> AuthorizedAsync(ClaimsPrincipal caller, int id, CancellationToken ct)
    {
        var user = await CurrentAsync(caller, ct);
        return user is not null && await Managed(user).AnyAsync(c => c.IdCita == id, ct);
    }

    private static bool Collectible(Cita appointment) => appointment.Estado is "pendiente" or "confirmada" or "completada";
    private Task<decimal> ConfirmedAsync(int id, CancellationToken ct)
        => db.Pagos.Where(p => p.IdCita == id && p.Estado == "confirmado").SumAsync(p => p.Monto, ct);

    public Task<PaymentResult> RegisterAsync(ClaimsPrincipal caller, PagoForm form, CancellationToken ct)
    {
        if (!Validator.TryValidateObject(form, new(form), [], true))
            return Task.FromResult(new PaymentResult(null, "Importe, método o referencia inválidos."));
        var reference = form.Referencia.ToUpperInvariant();
        return TransactAsync(async () =>
        {
            if (!await AuthorizedAsync(caller, form.IdCita, ct)) return new(null, Denied);
            var appointment = await LockAppointmentAsync(form.IdCita, ct);
            if (appointment is null || !await AuthorizedAsync(caller, form.IdCita, ct)) return new(null, Denied);
            var existing = await db.Pagos.AsNoTracking().SingleOrDefaultAsync(p => p.Referencia == reference, ct);
            if (existing is not null)
                return existing.IdCita == form.IdCita && existing.Monto == form.Monto && existing.MetodoPago == form.MetodoPago
                    ? new(existing.IdPago, null, true)
                    : new(null, "La referencia ya está utilizada por otra operación.");
            if (!Collectible(appointment)) return new(null, "El estado de la cita no permite cobros.");
            if (form.Monto > appointment.PrecioReservado - await ConfirmedAsync(form.IdCita, ct))
                return new(null, "El importe supera el saldo pendiente de la cita.");
            var payment = new Pago
            {
                IdCita = form.IdCita, Monto = form.Monto, MetodoPago = form.MetodoPago,
                Referencia = reference, Estado = "pendiente",
                FechaPago = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "America/La_Paz").DateTime
            };
            db.Pagos.Add(payment);
            await db.SaveChangesAsync(ct);
            audit.Audit(caller, "pagos", "registrar", payment.IdPago, $"Pago {payment.IdPago}; cita {payment.IdCita}; pendiente");
            await db.SaveChangesAsync(ct);
            return new(payment.IdPago, null);
        }, ct);
    }

    // Manual verification is an explicit assertion by the authorized operator, never a gateway response.
    public Task<PaymentResult> ConfirmAsync(ClaimsPrincipal caller, int paymentId, bool manuallyVerified, CancellationToken ct)
        => TransactAsync(async () =>
        {
            var appointmentId = await db.Pagos.AsNoTracking().Where(p => p.IdPago == paymentId).Select(p => (int?)p.IdCita).SingleOrDefaultAsync(ct);
            if (appointmentId is null || !await AuthorizedAsync(caller, appointmentId.Value, ct)) return new(null, Denied);
            var appointment = await LockAppointmentAsync(appointmentId.Value, ct);
            if (appointment is null || !await AuthorizedAsync(caller, appointment.IdCita, ct)) return new(null, Denied);
            var payment = await db.Pagos.FromSqlInterpolated($"SELECT * FROM pagos WHERE idPago={paymentId} FOR UPDATE")
                .AsNoTracking().SingleOrDefaultAsync(ct);
            if (payment is null || payment.IdCita != appointment.IdCita) return new(null, Denied);
            if (payment.Estado == "confirmado") return new(payment.IdPago, null, true);
            if (payment.Estado != "pendiente") return new(null, "El estado del pago no permite confirmación.");
            if (!Collectible(appointment)) return new(null, "El estado de la cita no permite cobros.");
            // Also validate legacy/pending records inserted by other software.
            if (payment.Monto <= 0 || decimal.Round(payment.Monto, 2) != payment.Monto ||
                payment.MetodoPago is not ("efectivo" or "qr" or "transferencia")) return new(null, "El pago almacenado no es válido.");
            if (payment.MetodoPago is "qr" or "transferencia" && !manuallyVerified)
                return new(null, "Verifica manualmente la recepción del pago antes de confirmarlo.");
            if (payment.Monto > appointment.PrecioReservado - await ConfirmedAsync(appointment.IdCita, ct))
                return new(null, "El importe supera el saldo pendiente de la cita.");
            var changed = await db.Pagos.Where(p => p.IdPago == paymentId && p.Estado == "pendiente")
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Estado, "confirmado"), ct);
            if (changed != 1) return new(null, "El estado del pago cambió. Consulta el pago antes de reintentar.");
            audit.Audit(caller, "pagos", "confirmar", paymentId,
                $"Pago {paymentId}; cita {appointment.IdCita}; pendiente -> confirmado; verificación {(payment.MetodoPago == "efectivo" ? "efectivo" : "manual")}");
            await db.SaveChangesAsync(ct);
            return new(paymentId, null);
        }, ct);

    private async Task<PaymentResult> TransactAsync(Func<Task<PaymentResult>> action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var result = await action();
            if (result.Success) await tx.CommitAsync(ct);
            else await tx.RollbackAsync(ct);
            return result;
        }
        catch (Exception ex)
        {
            // A failed audit must not remain tracked and be saved by a later operation.
            db.ChangeTracker.Clear();
            await tx.RollbackAsync(CancellationToken.None);
            if (MySqlError(ex) is 1062 or 1205 or 1213 or 1644)
                return new(null, "Conflicto al guardar el pago. Consulta su estado y reintenta con la misma referencia.");
            throw;
        }
    }

    private static int? MySqlError(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
            if (current is MySqlException mysql) return mysql.Number;
        return null;
    }
}

public sealed record PaymentResult(int? Id, string? Error, bool Repeated = false)
{
    public bool Success => Id.HasValue && Error is null;
}
