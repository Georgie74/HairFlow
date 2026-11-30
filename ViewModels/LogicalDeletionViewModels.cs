using System.ComponentModel.DataAnnotations;

namespace HairFlow.ViewModels;

public sealed class LogicalResourceRow
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public int EmployeeId { get; set; }
    public int UserId { get; set; }
    public bool Active { get; set; }
    public string Description { get; set; } = "";
    public string ScopeName { get; set; } = "";
}
public sealed class LogicalDeletionForm
{
    public string Tipo { get; set; } = "";
    public int Id { get; set; }
    public bool Activo { get; set; }
    public bool EstadoAnterior { get; set; }
    [StringLength(140)] public string? Motivo { get; set; }
    public LogicalResourceRow? Recurso { get; set; }
}
public sealed class LogicalDeletionIndex
{
    public string Tipo { get; set; } = "";
    public bool Disponible { get; set; }
    public int Pagina { get; set; }
    public bool HayMas { get; set; }
    public IReadOnlyList<LogicalResourceRow> Filas { get; set; } = [];
}
public sealed record LogicalChangeResult(bool Success, string? Error = null, bool NotFound = false);
