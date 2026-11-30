using System.Data;
using System.Security.Claims;
using HairFlow.Data;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace HairFlow.Services;

public sealed class LogicalDeletionService(HairFlowContext db, AccountService accounts, ManagementAccess access, TimeProvider clock)
{
    public static readonly string[] Kinds = ["habilidades", "favoritos", "horarios", "apertura", "descansos", "turnos", "calificaciones", "calificacionesempleado"];
    private readonly LogicalDeletionSchema schema = new(db);
    public Task<bool> ReadyAsync(CancellationToken ct) => schema.ReadyAsync(ct);
    private static (string Table, string Key, string Field) Definition(string kind) => kind switch
    {
        "habilidades" => ("empleadohabilidades", "idEmpleadoHabilidad", "activo"),
        "favoritos" => ("favoritos", "idFavorito", "activo"),
        "horarios" => ("horarioempleado", "idHorarioEmpleado", "activo"),
        "apertura" => ("horariossucursal", "idHorario", "activo"),
        "descansos" => ("descansosempleado", "idDescanso", "activo"),
        "turnos" => ("turnosespeciales", "idTurnoEspecial", "activo"),
        "calificaciones" => ("calificaciones", "idCalificacion", "visible"),
        "calificacionesempleado" => ("calificacionesempleado", "idCalificacionEmpleado", "visible"),
        _ => throw new ArgumentException("Tipo inválido.")
    };
    private async Task<ClaimsPrincipal?> CurrentAsync(ClaimsPrincipal caller, CancellationToken ct)
    {
        if (caller.Identity?.IsAuthenticated != true) return null;
        var id = AccountService.UserId(caller);
        var user = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.IdUsuario == id && u.Activo, ct);
        return user is null ? null : await accounts.PrincipalAsync(user, ct);
    }
    private IQueryable<LogicalResourceRow> Rows(string kind)
    {
        var (table, key, field) = Definition(kind);
        // Identificadores exclusivamente de la lista cerrada; nunca del formulario.
        string sql = kind switch
        {
            "favoritos" => $"SELECT r.{key} Id,0 BranchId,0 EmployeeId,r.idUsuario UserId,r.{field} Active,b.nombre Description,'Favorito personal' ScopeName FROM {table} r JOIN barberias b ON b.idBarberia=r.idBarberia",
            "apertura" => $"SELECT r.{key} Id,r.idSucursal BranchId,0 EmployeeId,0 UserId,r.{field} Active,CONCAT('Día ',r.diaSemana,' · ',r.horaApertura,' - ',r.horaCierre) Description,s.nombre ScopeName FROM {table} r JOIN sucursales s ON s.idSucursal=r.idSucursal",
            "calificaciones" or "calificacionesempleado" => $"SELECT r.{key} Id,o.idSucursal BranchId,0 EmployeeId,c.idUsuario UserId,r.{field} Active,CONCAT('Cita ',c.idCita,' · ',r.puntuacion,'/5 · ',COALESCE(r.comentario,'')) Description,CONCAT(s.nombre,' · ',e.nombre,' ',e.apellido) ScopeName FROM {table} r JOIN citas c ON c.idCita=r.idCita JOIN sucursalservicios o ON o.idSucursalServicio=c.idSucursalServicio JOIN sucursales s ON s.idSucursal=o.idSucursal JOIN empleados e ON e.idEmpleado=c.idEmpleado",
            "habilidades" => $"SELECT r.{key} Id,e.idSucursal BranchId,r.idEmpleado EmployeeId,0 UserId,r.{field} Active,h.nombre Description,CONCAT(s.nombre,' · ',e.nombre,' ',e.apellido) ScopeName FROM {table} r JOIN empleados e ON e.idEmpleado=r.idEmpleado JOIN sucursales s ON s.idSucursal=e.idSucursal JOIN habilidades h ON h.idHabilidad=r.idHabilidad",
            "horarios" => $"SELECT r.{key} Id,e.idSucursal BranchId,r.idEmpleado EmployeeId,0 UserId,r.{field} Active,CONCAT('Día ',r.diaSemana,' · ',r.horaInicio,' - ',r.horaFin) Description,CONCAT(s.nombre,' · ',e.nombre,' ',e.apellido) ScopeName FROM {table} r JOIN empleados e ON e.idEmpleado=r.idEmpleado JOIN sucursales s ON s.idSucursal=e.idSucursal",
            _ => $"SELECT r.{key} Id,e.idSucursal BranchId,r.idEmpleado EmployeeId,0 UserId,r.{field} Active,CONCAT(r.fecha,' · ',r.horaInicio,' - ',r.horaFin) Description,CONCAT(s.nombre,' · ',e.nombre,' ',e.apellido) ScopeName FROM {table} r JOIN empleados e ON e.idEmpleado=r.idEmpleado JOIN sucursales s ON s.idSucursal=e.idSucursal"
        };
        return db.Database.SqlQueryRaw<LogicalResourceRow>(sql);
    }
    private IQueryable<LogicalResourceRow> Authorized(ClaimsPrincipal user, string kind)
    {
        int id = AccountService.UserId(user);
        bool client = user.IsInRole("cliente");
        var branches = access.Branches(user).Select(b => b.IdSucursal);
        var rows = Rows(kind);
        if (kind == "favoritos") return rows.Where(r => client && r.UserId == id);
        if (kind is "calificaciones" or "calificacionesempleado")
            return rows.Where(r => (client && r.UserId == id) || branches.Contains(r.BranchId));
        return rows.Where(r => branches.Contains(r.BranchId));
    }
    public async Task<LogicalDeletionIndex?> ListAsync(ClaimsPrincipal caller, string kind, int page, CancellationToken ct)
    {
        if (!Kinds.Contains(kind) || page < 1 || page > 100000) return null;
        var user = await CurrentAsync(caller, ct); if (user is null) return null;
        if (!await schema.ReadyAsync(ct)) return new() { Tipo = kind, Pagina = page };
        var rows = await Authorized(user, kind).OrderBy(r => r.Id).Skip((page-1)*30).Take(31).ToListAsync(ct);
        return new() { Tipo = kind, Pagina = page, Disponible = true, HayMas = rows.Count > 30, Filas = rows.Take(30).ToList() };
    }
    public async Task<LogicalResourceRow?> FindAsync(ClaimsPrincipal caller, string kind, int id, CancellationToken ct)
    {
        if (!Kinds.Contains(kind) || !await schema.ReadyAsync(ct)) return null;
        var user = await CurrentAsync(caller, ct);
        return user is null ? null : await Authorized(user,kind).SingleOrDefaultAsync(r => r.Id == id, ct);
    }
    public async Task<LogicalChangeResult> ChangeAsync(ClaimsPrincipal caller, LogicalDeletionForm form, CancellationToken ct)
    {
        if (!Kinds.Contains(form.Tipo) || form.Id <= 0 || (form.Motivo?.Length ?? 0) > 140) return new(false,"Datos inválidos.");
        if (form.Tipo is "calificaciones" or "calificacionesempleado" && string.IsNullOrWhiteSpace(form.Motivo)) return new(false,"Es obligatorio indicar el motivo de visibilidad.");
        if (!await schema.ReadyAsync(ct)) return new(false,"Las bajas requieren el esquema aprobado; no se ha aplicado a esta base.");
        var user = await CurrentAsync(caller, ct); if (user is null) return new(false,"Acceso denegado.",true);
        var row = await Authorized(user,form.Tipo).SingleOrDefaultAsync(r => r.Id == form.Id, ct);
        if (row is null) return new(false,"Recurso no autorizado.",true);
        var (table,key,field) = Definition(form.Tipo);
        bool calendar = form.Tipo is "horarios" or "apertura" or "descansos" or "turnos";
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var safety = new CalendarSafetyService(db,clock);
            if (row.BranchId > 0) await safety.LockAsync(row.BranchId,row.EmployeeId > 0 ? row.EmployeeId : null,ct);
            string lockSql=$"SELECT {key} AS Value FROM {table} WHERE {key}=@id FOR UPDATE"; // Solo identificadores de Definition.
            await db.Database.SqlQueryRaw<int>(lockSql,new MySqlParameter("@id",form.Id)).ToListAsync(ct);
            user = await CurrentAsync(caller,ct);
            row = user is null ? null : await Authorized(user,form.Tipo).SingleOrDefaultAsync(r=>r.Id==form.Id,ct);
            if (row is null) return new(false,"El acceso cambió.",true);
            if (row.Active == form.Activo) return new(true); // Reintento: no duplica auditoría.
            if (row.Active != form.EstadoAnterior) return new(false,"El estado cambió. Recarga antes de confirmar.");
            if (form.Activo && form.Tipo is not ("calificaciones" or "calificacionesempleado"))
            {
                bool available = form.Tipo == "favoritos"
                    ? await db.Favoritos.AnyAsync(f=>f.IdFavorito==form.Id && db.Barberias.Any(b=>b.IdBarberia==f.IdBarberia && b.Activo),ct)
                    : await db.Sucursales.AnyAsync(s=>s.IdSucursal==row.BranchId && s.Activo && db.Barberias.Any(b=>b.IdBarberia==s.IdBarberia && b.Activo),ct)
                      && (row.EmployeeId==0 || await db.Empleados.AnyAsync(e=>e.IdEmpleado==row.EmployeeId && e.Activo,ct));
                if (!available) return new(false,"Reactiva primero los recursos principales autorizados.");
            }
            string updateSql=$"UPDATE {table} SET {field}=@state WHERE {key}=@id"; // Valores parametrizados.
            await db.Database.ExecuteSqlRawAsync(updateSql,[new MySqlParameter("@state",form.Activo),new MySqlParameter("@id",form.Id)],ct);
            if (calendar && !await safety.PreservesAppointmentsAsync(row.BranchId,row.EmployeeId>0?row.EmployeeId:null,ct))
            { await tx.RollbackAsync(ct); return new(false,"El cambio dejaría citas pendientes o confirmadas sin cobertura. Resuélvelas antes de cambiar la agenda."); }
            string reason = string.IsNullOrWhiteSpace(form.Motivo) ? "Cambio autorizado" : form.Motivo.Trim();
            access.Audit(user!,table,form.Activo?"reactivar":"bajaLogica",form.Id,$"ID={form.Id}; sucursal={row.BranchId}; empleado={row.EmployeeId}; {field}:{row.Active}->{form.Activo}; {reason}");
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(true);
        }
        catch (Exception ex) when (ex is MySqlException {Number:1205 or 1213} || ex.InnerException is MySqlException {Number:1205 or 1213})
        { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); return new(false,"Otro proceso cambió el recurso. Recarga antes de reintentar."); }
    }
}
