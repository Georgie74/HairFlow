using System.ComponentModel.DataAnnotations;
namespace HairFlow.ViewModels;
public sealed class EmpleadoForm
{
    [Required, StringLength(80)] public string Nombre { get; set; } = "";
    [Required, StringLength(80)] public string Apellido { get; set; } = "";
    [StringLength(100)] public string? Especialidad { get; set; }
    [Phone, StringLength(20)] public string? Telefono { get; set; }
    public bool Activo { get; set; } = true;
}
