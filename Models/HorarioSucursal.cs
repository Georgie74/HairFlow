namespace HairFlow.Models;

public sealed class HorarioSucursal
{
    public int IdHorario { get; set; }
    public int IdSucursal { get; set; }
    public sbyte DiaSemana { get; set; }
    public TimeSpan HoraApertura { get; set; }
    public TimeSpan HoraCierre { get; set; }
}
