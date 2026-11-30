namespace HairFlow.Models;

public sealed class Prediccion
{
    public int IdPrediccion { get; set; }
    public int IdSucursal { get; set; }
    public string Metodo { get; set; } = null!;
    public string Indicador { get; set; } = null!;
    public DateTime FechaCalculo { get; set; }
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFin { get; set; }
    public decimal ValorEstimado { get; set; }
    public decimal? ValorReal { get; set; }
    public string? Parametros { get; set; }
    public string? Interpretacion { get; set; }
}
