namespace HairFlow.Models;

public sealed class Auditoria
{
    public int IdAuditoria { get; set; }
    public int? IdUsuario { get; set; }
    public string Tabla { get; set; } = null!;
    public string Accion { get; set; } = null!;
    public string? Detalle { get; set; }
    public DateTime Fecha { get; set; }
}
