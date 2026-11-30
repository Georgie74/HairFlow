namespace HairFlow.Models;

public sealed class HorarioEmpleado
{
    public int IdHorarioEmpleado { get; set; }
    public int IdEmpleado { get; set; }
    public sbyte DiaSemana { get; set; }
    public TimeSpan HoraInicio { get; set; }
    public TimeSpan HoraFin { get; set; }
}
