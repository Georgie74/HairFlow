namespace HairFlow.Models;

public sealed class Servicio
{
    public int IdServicio { get; set; }
    public int IdBarberia { get; set; }
    public string Nombre { get; set; } = null!;
    public string? Descripcion { get; set; }
    public bool Activo { get; set; }
}
