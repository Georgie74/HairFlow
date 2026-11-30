namespace HairFlow.Models;

public sealed class AtencionCita
{
    public int IdAtencion { get; set; }
    public int IdCita { get; set; }
    public DateTime InicioReal { get; set; }
    public DateTime? FinReal { get; set; }
    public string? Observacion { get; set; }
}
