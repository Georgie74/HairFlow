namespace HairFlow.Models;

public sealed class HistorialEstadoCita
{
    public int IdHistorial { get; set; }
    public int IdCita { get; set; }
    public string? EstadoAnterior { get; set; }
    public string EstadoNuevo { get; set; } = null!;
    public int? IdUsuarioCambio { get; set; }
    public DateTime FechaCambio { get; set; }
    public string? Motivo { get; set; }
}
