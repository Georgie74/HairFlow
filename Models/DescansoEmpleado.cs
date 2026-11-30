namespace HairFlow.Models;

public sealed class DescansoEmpleado
{
    public int IdDescanso { get; set; }
    public int IdEmpleado { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeSpan HoraInicio { get; set; }
    public TimeSpan HoraFin { get; set; }
}
