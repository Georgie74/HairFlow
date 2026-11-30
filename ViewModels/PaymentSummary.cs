using HairFlow.Models;

namespace HairFlow.ViewModels;

public sealed record PaymentSummary(decimal PrecioReservado, decimal TotalConfirmado,
    decimal SaldoPendiente, IReadOnlyList<Pago> Pagos);
