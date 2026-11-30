using System.ComponentModel.DataAnnotations;
using System.Text;
namespace HairFlow.ViewModels;
public sealed class RegisterViewModel : IValidatableObject
{
    [Required, StringLength(80)] public string Nombre { get; set; } = "";
    [Required, StringLength(80)] public string Apellido { get; set; } = "";
    [Required, EmailAddress, StringLength(120)] public string Correo { get; set; } = "";
    [Phone, StringLength(20)] public string? Telefono { get; set; }
    [Required, DataType(DataType.Password), StringLength(72, MinimumLength = 12)] public string Contrasena { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(Contrasena), ErrorMessage = "Las contraseñas no coinciden.")]
    public string Confirmacion { get; set; } = "";
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Encoding.UTF8.GetByteCount(Contrasena ?? "") > 72) yield return new("La contraseña supera 72 bytes UTF-8.", [nameof(Contrasena)]);
    }
}
