using HairFlow.Models;

namespace HairFlow.ViewModels;

public sealed class PagoIndexViewModel
{
    public int IdCita { get; set; }
    public PaymentSummary Resumen { get; set; } = null!;
    public bool PuedeOperar { get; set; }
}

public sealed class PagoDetailsViewModel
{
    public int IdCita { get; set; }
    public Pago Pago { get; set; } = null!;
    public PaymentSummary Resumen { get; set; } = null!;
    public bool PuedeOperar { get; set; }
}

public sealed class PagoCreateViewModel
{
    public PagoForm Form { get; set; } = new();
    public PaymentSummary Resumen { get; set; } = null!;
}

public sealed class PagoCreateInput
{
    public PagoForm Form { get; set; } = new();
}
