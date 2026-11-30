namespace HairFlow.Models;

public sealed class Cita
{
    public int IdCita { get; set; }
    public int IdUsuario { get; set; }
    public int IdSucursalServicio { get; set; }
    public int IdEmpleado { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeSpan HoraInicio { get; set; }
    public TimeSpan HoraFin { get; set; }
    public decimal PrecioReservado { get; set; }
    public string Estado { get; set; } = null!;
    public DateTime? FechaCreacion { get; set; }
    public DateTime? FechaCancelacion { get; set; }
    public string? MotivoCancelacion { get; set; }
}
