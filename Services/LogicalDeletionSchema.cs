using HairFlow.Data;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Services;

public sealed class LogicalDeletionSchema(HairFlowContext db)
{
    private bool? ready;
    private IQueryable<int> Count() => db.Database.SqlQueryRaw<int>("""
        SELECT COUNT(*) AS Value FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND
        ((TABLE_NAME IN ('empleadohabilidades','favoritos','horarioempleado','horariossucursal','descansosempleado','turnosespeciales') AND COLUMN_NAME='activo')
        OR (TABLE_NAME IN ('calificaciones','calificacionesempleado') AND COLUMN_NAME='visible'))
        """);
    private bool Validate(int count)
    {
        if (count is not 0 and not 8) throw new InvalidOperationException("El esquema de bajas está incompleto; operación bloqueada.");
        ready = count == 8; return ready.Value;
    }
    public IQueryable<HairFlow.Models.Calificacion> VisibleRatings() => Ready()
        ? db.Calificaciones.FromSqlRaw("SELECT * FROM calificaciones WHERE visible=1") : db.Calificaciones;
    public IQueryable<HairFlow.Models.CalificacionEmpleado> VisibleEmployeeRatings() => Ready()
        ? db.Calificacionesempleado.FromSqlRaw("SELECT * FROM calificacionesempleado WHERE visible=1") : db.Calificacionesempleado;
    public bool Ready() => ready ?? Validate(Count().Single());
    public async Task<bool> ReadyAsync(CancellationToken ct) => ready ?? Validate(await Count().SingleAsync(ct));
}
