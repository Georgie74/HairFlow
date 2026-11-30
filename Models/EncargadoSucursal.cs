namespace HairFlow.Models;

public sealed class EncargadoSucursal
{
    public int IdEncargadoSucursal { get; set; }
    public int IdUsuario { get; set; }
    public int IdSucursal { get; set; }
    public DateOnly FechaInicio { get; set; }
    public DateOnly? FechaFin { get; set; }
    public bool Activo { get; set; }
}
