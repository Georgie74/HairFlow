namespace HairFlow.Models;

public sealed class Empleado
{
    public int IdEmpleado { get; set; }
    public int IdSucursal { get; set; }
    public string Nombre { get; set; } = null!;
    public string Apellido { get; set; } = null!;
    public string? Especialidad { get; set; }
    public string? Telefono { get; set; }
    public bool Activo { get; set; }
    public int? IdUsuario { get; set; }
}
