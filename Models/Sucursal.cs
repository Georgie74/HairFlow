namespace HairFlow.Models;

public sealed class Sucursal
{
    public int IdSucursal { get; set; }
    public int IdBarberia { get; set; }
    public string Nombre { get; set; } = null!;
    public string Direccion { get; set; } = null!;
    public string? Zona { get; set; }
    public string Ciudad { get; set; } = null!;
    public decimal? Latitud { get; set; }
    public decimal? Longitud { get; set; }
    public string? Telefono { get; set; }
    public bool Activo { get; set; }
}
