using System.ComponentModel.DataAnnotations;
using HairFlow.Models;
namespace HairFlow.ViewModels;
public sealed class HabilidadesForm
{
    public int? IdHabilidad {get;set;}
    [StringLength(80)] public string? Nombre {get;set;}
    public List<Habilidad> Catalogo {get;set;}=[];
    public List<Habilidad> Asignadas {get;set;}=[];
}
