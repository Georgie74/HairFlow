namespace HairFlow.Models;

public sealed class Pago
{
    public int IdPago { get; set; }
    public int IdCita { get; set; }
    public decimal Monto { get; set; }
    public string MetodoPago { get; set; } = null!;
    public string Estado { get; set; } = null!;
    public string? Referencia { get; set; }
    public DateTime FechaPago { get; set; }
}
