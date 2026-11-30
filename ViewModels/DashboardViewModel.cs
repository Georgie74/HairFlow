using HairFlow.Models;
namespace HairFlow.ViewModels;

public sealed class DashboardViewModel
{
    public string Role { get; set; } = "";
    public List<string> Roles { get; set; } = [];
    public List<Sucursal> Branches { get; set; } = [];
    public List<Cita> Appointments { get; set; } = [];
    public int Page { get; set; } = 1;
    public bool HasNext { get; set; }
}
