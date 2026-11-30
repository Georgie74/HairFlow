namespace HairFlow.Models;

public sealed class SucursalServicio
{
    public int IdSucursalServicio { get; set; }
    public int IdSucursal { get; set; }
    public int IdServicio { get; set; }
    public decimal Precio { get; set; }
    public int DuracionMinutos { get; set; }
    public bool Activo { get; set; }
}
