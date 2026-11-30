using System.ComponentModel.DataAnnotations;

namespace HairFlow.ViewModels;

public sealed class MapFilterForm : IValidatableObject
{
    [StringLength(100)] public string? Texto { get; set; }
    [StringLength(100)] public string? Servicio { get; set; }
    [Range(-90, 90)]
    public double? Lat { get; set; }
    [Range(-180, 180)]
    public double? Lon { get; set; }
    [Range(1, 500)] public double? RadioKm { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Lat.HasValue != Lon.HasValue)
        {
            yield return new ValidationResult(
                "La latitud y la longitud deben proporcionarse juntas.",
                [nameof(Lat), nameof(Lon)]);
        }
    }
}

public sealed class MapBranchDto
{
    public int IdSucursal { get; set; }
    public int IdBarberia { get; set; }
    public string BarberiaNombre { get; set; } = "";
    public string SucursalNombre { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string? Zona { get; set; }
    public string Ciudad { get; set; } = "";
    public string? Telefono { get; set; }
    public decimal? Latitud { get; set; }
    public decimal? Longitud { get; set; }
    public bool TieneCoordenadas =>
        Latitud is >= -90m and <= 90m &&
        Longitud is >= -180m and <= 180m;
    public double? Calificacion { get; set; }
    public int Opiniones { get; set; }
    public List<string> Servicios { get; set; } = [];
    public double? DistanciaKm { get; set; }
}

public sealed class MapViewModel
{
    public MapFilterForm Filter { get; set; } = new();
    public List<MapBranchDto> SucursalesConUbicacion { get; set; } = [];
    public List<MapBranchDto> SucursalesSinUbicacion { get; set; } = [];
    public List<string> ServiciosDisponibles { get; set; } = [];
}
