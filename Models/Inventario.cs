namespace HairFlow.Models;

public sealed class Inventario
{
    public int IdInventario { get; set; }
    public int IdSucursal { get; set; }
    public int IdProducto { get; set; }
    public int Stock { get; set; }
    public int StockMinimo { get; set; }
}
