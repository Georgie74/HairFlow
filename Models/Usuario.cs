namespace HairFlow.Models;

public sealed class Usuario
{
    public int IdUsuario { get; set; }
    public string Nombre { get; set; } = null!;
    public string Apellido { get; set; } = null!;
    public string Correo { get; set; } = null!;
    public string? Telefono { get; set; }
    public string Contrasena { get; set; } = null!;
    public string Rol { get; set; } = null!;
    public DateTime? FechaRegistro { get; set; }
    public bool Activo { get; set; }
}
