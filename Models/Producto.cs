namespace HairFlow.Models;

public sealed class Producto
{
    public int IdProducto { get; set; }
    public int IdBarberia { get; set; }
    public string Nombre { get; set; } = null!;
    public string Unidad { get; set; } = null!;
    public bool Activo { get; set; }
}
