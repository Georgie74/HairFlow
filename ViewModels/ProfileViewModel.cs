using System.ComponentModel.DataAnnotations;
namespace HairFlow.ViewModels;

public sealed class ProfileViewModel
{
    [Required(ErrorMessage = "Introduce tu nombre."), StringLength(80), RegularExpression(@".*\S.*", ErrorMessage = "Introduce tu nombre.")]
    public string Nombre { get; set; } = "";
    [Required(ErrorMessage = "Introduce tu apellido."), StringLength(80), RegularExpression(@".*\S.*", ErrorMessage = "Introduce tu apellido.")]
    public string Apellido { get; set; } = "";
    [StringLength(20), Phone(ErrorMessage = "Teléfono no válido."), Display(Name = "Teléfono")]
    public string? Telefono { get; set; }
}
