using System.ComponentModel.DataAnnotations;
using HairFlow.Models;
namespace HairFlow.ViewModels;
public sealed class AgendaForm : IValidatableObject
{
    [Required,RegularExpression("^(horario|descanso|ausencia|especial)$")] public string Tipo {get;set;}="horario";
    public int? Id {get;set;}
    [Range(1,7)] public sbyte DiaSemana {get;set;}=1;
    public DateOnly Fecha {get;set;}=DateOnly.FromDateTime(DateTime.Today);
    public DateOnly FechaFin {get;set;}=DateOnly.FromDateTime(DateTime.Today);
    public TimeSpan Inicio {get;set;}=TimeSpan.FromHours(9);
    public TimeSpan Fin {get;set;}=TimeSpan.FromHours(18);
    [StringLength(150)] public string? Motivo {get;set;}
    [Required,RegularExpression("^(pendiente|aprobada|rechazada)$")] public string Estado {get;set;}="pendiente";
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if(Tipo=="ausencia") {if(FechaFin<Fecha || string.IsNullOrWhiteSpace(Motivo))yield return new("Indica motivo y un período válido.");}
        else if(Inicio<TimeSpan.Zero || Fin>TimeSpan.FromDays(1)-TimeSpan.FromSeconds(1) || Inicio>=Fin)yield return new("El inicio debe preceder al fin dentro del mismo día.");
        if(Tipo!="horario" && Fecha.Year<1000)yield return new("Indica una fecha válida.");
    }
}
public sealed class AgendaView
{
    public Empleado Empleado {get;set;}=null!;
    public bool PuedeEditar {get;set;}
    public List<HorarioEmpleado> Horarios {get;set;}=[];
    public List<DescansoEmpleado> Descansos {get;set;}=[];
    public List<AusenciaEmpleado> Ausencias {get;set;}=[];
    public List<TurnoEspecial> Especiales {get;set;}=[];
}
