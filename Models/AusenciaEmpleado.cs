namespace HairFlow.Models;

public sealed class AusenciaEmpleado
{
    public int IdAusencia { get; set; }
    public int IdEmpleado { get; set; }
    public DateOnly FechaInicio { get; set; }
    public DateOnly FechaFin { get; set; }
    public string Motivo { get; set; } = null!;
    public string Estado { get; set; } = null!;
}
