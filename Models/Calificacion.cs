namespace HairFlow.Models;

public sealed class Calificacion
{
    public int IdCalificacion { get; set; }
    public int IdCita { get; set; }
    public sbyte Puntuacion { get; set; }
    public string? Comentario { get; set; }
    public DateTime? FechaCalificacion { get; set; }
}
