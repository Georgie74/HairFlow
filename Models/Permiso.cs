namespace HairFlow.Models;

public sealed class Permiso
{
    public int IdPermiso { get; set; }
    public string Nombre { get; set; } = null!;
    public string? Descripcion { get; set; }
}
