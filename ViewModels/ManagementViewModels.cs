using System.ComponentModel.DataAnnotations;
using HairFlow.Models;
namespace HairFlow.ViewModels;
public sealed class BarberiaForm
{
    [Required, StringLength(100)] public string Nombre { get; set; } = "";
    [StringLength(255)] public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
}
public sealed class SucursalForm : IValidatableObject
{
    [Required, StringLength(100)] public string Nombre { get; set; } = "";
    [Required, StringLength(200)] public string Direccion { get; set; } = "";
    [StringLength(100)] public string? Zona { get; set; }
    [Required, StringLength(80)] public string Ciudad { get; set; } = "La Paz";
    [Phone, StringLength(20)] public string? Telefono { get; set; }
    [Range(typeof(decimal), "-90", "90", ParseLimitsInInvariantCulture = true)] public decimal? Latitud { get; set; }
    [Range(typeof(decimal), "-180", "180", ParseLimitsInInvariantCulture = true)] public decimal? Longitud { get; set; }
    public bool Activo { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if ((Latitud.HasValue && !Longitud.HasValue) || (!Latitud.HasValue && Longitud.HasValue))
        {
            yield return new ValidationResult("Debes ingresar ambas coordenadas (latitud y longitud) o dejar ambas vacías.", [nameof(Latitud), nameof(Longitud)]);
        }
    }
}
public sealed class ServicioForm
{
    [Required, StringLength(100)] public string Nombre { get; set; } = "";
    [StringLength(255)] public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
}
public sealed class OfertaForm : IValidatableObject
{
    [Range(1, int.MaxValue)] public int IdServicio { get; set; }
    [Range(typeof(decimal), "0", "99999999.99", ParseLimitsInInvariantCulture = true)] public decimal Precio { get; set; }
    [Range(1, int.MaxValue)] public int DuracionMinutos { get; set; }
    public bool Activo { get; set; } = true;
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (decimal.Round(Precio, 2) != Precio) yield return new("El precio admite hasta dos decimales.", [nameof(Precio)]);
    }
}
public sealed class AssignmentForm : IValidatableObject
{
    [Required, EmailAddress, StringLength(120)] public string Correo { get; set; } = "";
    [Required, RegularExpression("^(encargado|empleado)$")] public string Rol { get; set; } = "encargado";
    [Required] public DateOnly FechaInicio { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? FechaFin { get; set; }
    public bool Activo { get; set; } = true;
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FechaFin < FechaInicio) yield return new("La fecha final debe ser posterior al inicio.", [nameof(FechaFin)]);
    }
}
public sealed class BusinessDetails
{
    public Barberia Barberia { get; set; } = null!;
    public List<Sucursal> Sucursales { get; set; } = [];
    public List<Servicio> Servicios { get; set; } = [];
}
public sealed class BranchManagement
{
    public Sucursal Sucursal { get; set; } = null!;
    public List<OfferRow> Ofertas { get; set; } = [];
    public bool Owner { get; set; }
}
public sealed class OfferRow
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public decimal Precio { get; set; }
    public int Duracion { get; set; }
    public bool Activo { get; set; }
}
public sealed class AssignmentRow
{
    public string Correo { get; set; } = "";
    public string Rol { get; set; } = "";
    public bool Activo { get; set; }
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
}
public sealed class SearchForm
{
    [StringLength(100)] public string? Texto { get; set; }
    [StringLength(100)] public string? Ubicacion { get; set; }
    [StringLength(100)] public string? Servicio { get; set; }
    [Range(1, int.MaxValue)] public int? ServicioId { get; set; }
    [Range(1, 5)] public double? Minima { get; set; }
    [Range(1, 10000)] public int Page { get; set; } = 1;
    public List<CutServiceOption> CortesDisponibles { get; set; } = [];
    public List<SearchRow> Results { get; set; } = [];
    public bool HasNext { get; set; }
}
public sealed class CutServiceOption
{
    public int ServicioId { get; set; }
    public string Nombre { get; set; } = "";
    public string BarberiaNombre { get; set; } = "";
    public string? Descripcion { get; set; }
}
public sealed class SearchRow
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public double? Calificacion { get; set; }
    public int Opiniones { get; set; }
    public List<SearchBranchRow> Sucursales { get; set; } = [];
}
public sealed class SearchBranchRow
{
    public int Id { get; set; }
    public int IdBarberia { get; set; }
    public int? IdSucursalServicio { get; set; }
    public string Nombre { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string? Zona { get; set; }
    public string Ciudad { get; set; } = "";
}
public sealed class PublicBusiness
{
    public SearchRow Business { get; set; } = null!;
    public List<PublicBranch> Sucursales { get; set; } = [];
}
public sealed class PublicBranch
{
    public Sucursal Sucursal { get; set; } = null!;
    public List<OfferRow> Ofertas { get; set; } = [];
}
