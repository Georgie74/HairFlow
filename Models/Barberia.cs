namespace HairFlow.Models;

public sealed class Barberia
{
    public int IdBarberia { get; set; }
    public int IdPropietario { get; set; }
    public string Nombre { get; set; } = null!;
    public string? Descripcion { get; set; }
    public DateTime? FechaRegistro { get; set; }
    public bool Activo { get; set; }
}
