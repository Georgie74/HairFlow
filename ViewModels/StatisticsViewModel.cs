using System.ComponentModel.DataAnnotations;
namespace HairFlow.ViewModels;
public sealed class StatisticsFilter
{
    [Range(1,int.MaxValue)] public int? BarberiaId { get; set; }
    [Range(1,int.MaxValue)] public int? SucursalId { get; set; }
    [DataType(DataType.Date)] public DateOnly? Desde { get; set; }
    [DataType(DataType.Date)] public DateOnly? Hasta { get; set; }
}
public sealed record StatisticsChoice(int Id, string Nombre);
public sealed record FrequencyRow(string Etiqueta, int Frecuencia, decimal Porcentaje);
public sealed record Procedure(string Nombre, string Formula, string Sustitucion, string Resultado, string Interpretacion);
public sealed record DescriptiveStats(int N, decimal? Media, decimal? Mediana, IReadOnlyList<decimal> Modas,
    decimal? Varianza, double? Desviacion, IReadOnlyList<Procedure> Procedimientos);
public sealed record AppointmentFact(int ServicioId, string Servicio, int Hora, string Estado, decimal Precio);
public sealed record ServiceCancellationProbability(
    int ServicioId, string Servicio, int Resueltas, int Canceladas,
    decimal? CancelacionCondicional, decimal? ProbabilidadServicio, decimal? ServicioDadoCancelacion,
    Procedure ProcedimientoCondicional, Procedure ProcedimientoBayes);
public sealed record BinomialResult(
    int N, int K, int Resueltas, int Canceladas, decimal? ProbabilidadEmpirica,
    double? Probabilidad, Procedure Procedimiento);
public sealed record StatisticsReport(int Total, int Resueltas, int Canceladas, int NoResueltas,
    int PreciosInvalidos, decimal? Cancelacion, DescriptiveStats Precios,
    IReadOnlyList<FrequencyRow> Servicios, IReadOnlyList<FrequencyRow> Horarios,
    IReadOnlyList<Procedure> Procedimientos,
    IReadOnlyList<ServiceCancellationProbability> ProbabilidadesPorServicio);
public sealed class StatisticsViewModel
{
    public StatisticsFilter Filtro { get; set; } = new();
    public IReadOnlyList<StatisticsChoice> Barberias { get; set; } = [];
    public IReadOnlyList<StatisticsChoice> Sucursales { get; set; } = [];
    public StatisticsReport? Reporte { get; set; }
    public string? Error { get; set; }
    public int? N { get; set; }
    public int? K { get; set; }
    public string? ErrorBinomial { get; set; }
    public BinomialResult? Binomial { get; set; }
}
