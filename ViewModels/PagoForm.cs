using System.ComponentModel.DataAnnotations;

namespace HairFlow.ViewModels;

// Deliberately excludes estado, actor, branch and reserved price.
public sealed class PagoForm : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int IdCita { get; set; }

    [Range(typeof(decimal), "0.01", "99999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal Monto { get; set; }

    [Required, RegularExpression("^(efectivo|qr|transferencia)$")]
    public string MetodoPago { get; set; } = "";

    [Required, StringLength(100), RegularExpression("^[A-Za-z0-9._:-]+$")]
    public string Referencia { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (decimal.Round(Monto, 2) != Monto)
            yield return new("El importe admite hasta dos decimales.", [nameof(Monto)]);
    }
}
