using System.ComponentModel.DataAnnotations;
using HairFlow.Models;
namespace HairFlow.ViewModels;
public sealed class ReservationForm : IValidatableObject
{
    [Range(1,int.MaxValue)] public int SucursalId { get; set; }
    [Range(1,int.MaxValue)] public int EmpleadoId { get; set; }
    [Range(1,int.MaxValue)] public int OfertaId { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeSpan Hora { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if(Fecha.Year<1000)yield return new("Selecciona una fecha válida.");
        if(Hora<TimeSpan.Zero||Hora>=TimeSpan.FromDays(1)||Hora.Ticks%TimeSpan.TicksPerMinute!=0)yield return new("Selecciona una hora válida, con precisión de minutos.");
    }
}
public sealed class ReservationAction
{
    [Required,RegularExpression("^(confirmar|rechazar|cancelar|iniciar|finalizar)$")] public string Accion { get; set; }="";
    [StringLength(200)] public string? Motivo { get; set; }
}
public sealed class ReservationDetail
{
    public Cita Cita { get; set; }=null!;
    public string Servicio { get; set; }="";
    public string Sucursal { get; set; }="";
    public string Empleado { get; set; }="";
    public List<HistorialEstadoCita> Historial { get; set; }=[];
    public List<AtencionCita> Atenciones { get; set; }=[];
    public List<SolicitudReserva> Solicitudes { get; set; }=[];
    public bool Cliente { get; set; }
    public bool Gestion { get; set; }
    public bool Trabajador { get; set; }
}
public sealed class ReservationList
{
    public DateOnly? Fecha {get;set;}
    public int? EmpleadoId {get;set;}
    public string? Estado {get;set;}
    public int Page {get;set;}=1;
    public bool HasNext {get;set;}
    public List<Cita> Citas {get;set;}=[];
    public string Role {get;set;}="";
    public List<string> Roles {get;set;}=[];
    public List<Empleado> EmpleadosFiltro {get;set;}=[];
    public Dictionary<int, string> ServiciosNombres {get;set;}=[];
    public Dictionary<int, string> SucursalesNombres {get;set;}=[];
    public Dictionary<int, string> EmpleadosNombres {get;set;}=[];
}
public sealed class ReservationCreateView
{
    public ReservationForm Form { get; set; } = new();
    public List<Sucursal> Sucursales { get; set; } = [];
    public List<Empleado> Empleados { get; set; } = [];
    public List<OfertaOpcion> Ofertas { get; set; } = [];
    public List<TimeSpan>? HorasDisponibles { get; set; }
    public string? SucursalNombre { get; set; }
    public string? EmpleadoNombre { get; set; }
    public string? ServicioNombre { get; set; }
    public decimal? Precio { get; set; }
    public int? Duracion { get; set; }
}
public sealed record ReservationResult(int? Id,string? Error)
{
    public bool Success=>Error is null;
}
