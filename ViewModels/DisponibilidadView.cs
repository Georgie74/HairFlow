using HairFlow.Models;
namespace HairFlow.ViewModels;
public sealed class DisponibilidadView
{
    public int SucursalId {get;set;}
    public int EmpleadoId {get;set;}
    public int OfertaId {get;set;}
    public DateOnly Fecha {get;set;}=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"America/La_Paz").DateTime);
    public List<Empleado> Empleados {get;set;}=[];
    public List<OfertaOpcion> Ofertas {get;set;}=[];
    public List<TimeSpan>? Horas {get;set;}
}
public sealed record OfertaOpcion(int Id,string Nombre,int Duracion);
