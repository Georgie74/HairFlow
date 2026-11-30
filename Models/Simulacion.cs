namespace HairFlow.Models;

public sealed class Simulacion
{
    public int IdSimulacion { get; set; }
    public int IdUsuario { get; set; }
    public int IdSucursal { get; set; }
    public string Metodo { get; set; } = null!;
    public string Parametros { get; set; } = null!;
    public decimal Resultado { get; set; }
    public DateTime FechaSimulacion { get; set; }
}
