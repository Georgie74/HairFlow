using System.ComponentModel.DataAnnotations;
namespace HairFlow.ViewModels;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Introduce tu correo."), EmailAddress(ErrorMessage = "Correo no válido."), StringLength(120)]
    [Display(Name = "Correo electrónico")]
    public string Correo { get; set; } = "";
    [Required(ErrorMessage = "Introduce tu contraseña."), StringLength(72), DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Contrasena { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
