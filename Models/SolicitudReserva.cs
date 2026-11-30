namespace HairFlow.Models;

public sealed class SolicitudReserva
{
    public int IdSolicitud { get; set; }
    public int? IdUsuario { get; set; }
    public int IdSucursal { get; set; }
    public DateTime FechaSolicitud { get; set; }
    public string Resultado { get; set; } = null!;
    public int? IdCita { get; set; }
}
