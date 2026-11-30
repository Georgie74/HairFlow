using HairFlow.Data;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Services;
public sealed class AvailabilityService(HairFlowContext db, TimeProvider clock)
{
    public Task<List<TimeSpan>> FindAsync(int branchId, int employeeId, int offerId, DateOnly date, CancellationToken ct)
        => FindCoreAsync(branchId, employeeId, offerId, date, ct, null, null);

    // Called only with a database-loaded, authorized appointment inside its booking transaction.
    public async Task<bool> CanConfirmAsync(HairFlow.Models.Cita appointment, CancellationToken ct)
    {
        var branchId=await db.Sucursalservicios.Where(o=>o.IdSucursalServicio==appointment.IdSucursalServicio)
            .Select(o=>(int?)o.IdSucursal).SingleOrDefaultAsync(ct);
        if(branchId is null) return false;
        var slots=await FindCoreAsync(branchId.Value,appointment.IdEmpleado,appointment.IdSucursalServicio,
            appointment.Fecha,ct,appointment.IdCita,appointment.HoraFin-appointment.HoraInicio);
        return slots.Contains(appointment.HoraInicio);
    }

    private async Task<List<TimeSpan>> FindCoreAsync(int branchId, int employeeId, int offerId, DateOnly date,
        CancellationToken ct, int? excludedAppointment, TimeSpan? reservedDuration)
    {
        var now=TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "America/La_Paz");
        if(date<DateOnly.FromDateTime(now.DateTime))return [];
        bool logical = await LogicalCalendarAsync(ct);
        var offer = await (from o in db.Sucursalservicios join s in db.Servicios on o.IdServicio equals s.IdServicio join b in db.Sucursales on o.IdSucursal equals b.IdSucursal join shop in db.Barberias on b.IdBarberia equals shop.IdBarberia where o.IdSucursalServicio == offerId && b.IdSucursal == branchId && o.Activo && s.Activo && b.Activo && shop.Activo && s.IdBarberia == b.IdBarberia select o).SingleOrDefaultAsync(ct);
        if (offer is null || !await db.Empleados.AnyAsync(e => e.IdEmpleado == employeeId && e.IdSucursal == branchId && e.Activo, ct)) return [];
        if (await db.Ausenciasempleado.AnyAsync(a => a.IdEmpleado == employeeId && a.Estado == "aprobada" && a.FechaInicio <= date && a.FechaFin >= date, ct)) return [];
        sbyte day = (sbyte)(((int)date.DayOfWeek + 6) % 7 + 1);
        var branch = await (logical ? db.Horariossucursal.FromSqlRaw("SELECT * FROM horariossucursal WHERE activo=1") : db.Horariossucursal).AsNoTracking().SingleOrDefaultAsync(h => h.IdSucursal == branchId && h.DiaSemana == day, ct);
        if (branch is null) return [];
        var regular = await (logical ? db.Horarioempleado.FromSqlRaw("SELECT * FROM horarioempleado WHERE activo=1") : db.Horarioempleado).AsNoTracking().Where(h => h.IdEmpleado == employeeId && h.DiaSemana == day).Select(h => new { Start = h.HoraInicio, End = h.HoraFin }).ToListAsync(ct);
        regular.AddRange(await (logical ? db.Turnosespeciales.FromSqlRaw("SELECT * FROM turnosespeciales WHERE activo=1") : db.Turnosespeciales).AsNoTracking().Where(h => h.IdEmpleado == employeeId && h.Fecha == date).Select(h => new { Start = h.HoraInicio, End = h.HoraFin }).ToListAsync(ct));
        var blocked = await (logical ? db.Descansosempleado.FromSqlRaw("SELECT * FROM descansosempleado WHERE activo=1") : db.Descansosempleado).AsNoTracking().Where(h => h.IdEmpleado == employeeId && h.Fecha == date).Select(h => new { Start = h.HoraInicio, End = h.HoraFin }).ToListAsync(ct);
        blocked.AddRange(await db.Citas.AsNoTracking().Where(c => c.IdEmpleado == employeeId && c.Fecha == date && c.Estado != "cancelada" && (!excludedAppointment.HasValue || c.IdCita != excludedAppointment.Value)).Select(c => new { Start = c.HoraInicio, End = c.HoraFin }).ToListAsync(ct));
        var slots = new SortedSet<TimeSpan>(); var duration = reservedDuration ?? TimeSpan.FromMinutes(offer.DuracionMinutos);
        if(duration <= TimeSpan.Zero || duration >= TimeSpan.FromDays(1)) return [];
        foreach (var window in regular)
        {
            var start = window.Start > branch.HoraApertura ? window.Start : branch.HoraApertura;
            var end = window.End < branch.HoraCierre ? window.End : branch.HoraCierre;
            // Precisión de un minuto; no inventar un intervalo de reservas fijo.
            for (var t = start; t + duration <= end && t < TimeSpan.FromDays(1); t += TimeSpan.FromMinutes(1))
                if (t >= TimeSpan.Zero && (date>DateOnly.FromDateTime(now.DateTime) || t>now.TimeOfDay) && !blocked.Any(b => Overlaps(t, t + duration, b.Start, b.End))) slots.Add(t);
        }
        return slots.ToList();
    }
    private readonly LogicalDeletionSchema schema = new(db);
    private Task<bool> LogicalCalendarAsync(CancellationToken ct) => schema.ReadyAsync(ct);

    // Cobertura física: no depende de precio actual, reloj de inicio ni estado del catálogo.
    // Sirve para preservar citas ya comprometidas al editar o retirar agenda.
    public async Task<bool> CalendarCoversAsync(HairFlow.Models.Cita c, int branchId, CancellationToken ct)
    {
        bool logical = await LogicalCalendarAsync(ct);
        sbyte day = (sbyte)(((int)c.Fecha.DayOfWeek + 6) % 7 + 1);
        var opening = logical ? db.Horariossucursal.FromSqlRaw("SELECT * FROM horariossucursal WHERE activo=1") : db.Horariossucursal;
        if (!await opening.AnyAsync(h=>h.IdSucursal==branchId && h.DiaSemana==day && h.HoraApertura<=c.HoraInicio && h.HoraCierre>=c.HoraFin,ct)) return false;
        var regular = logical ? db.Horarioempleado.FromSqlRaw("SELECT * FROM horarioempleado WHERE activo=1") : db.Horarioempleado;
        var special = logical ? db.Turnosespeciales.FromSqlRaw("SELECT * FROM turnosespeciales WHERE activo=1") : db.Turnosespeciales;
        if (!await regular.AnyAsync(h=>h.IdEmpleado==c.IdEmpleado && h.DiaSemana==day && h.HoraInicio<=c.HoraInicio && h.HoraFin>=c.HoraFin,ct) &&
            !await special.AnyAsync(h=>h.IdEmpleado==c.IdEmpleado && h.Fecha==c.Fecha && h.HoraInicio<=c.HoraInicio && h.HoraFin>=c.HoraFin,ct)) return false;
        var rests = logical ? db.Descansosempleado.FromSqlRaw("SELECT * FROM descansosempleado WHERE activo=1") : db.Descansosempleado;
        return !await rests.AnyAsync(h=>h.IdEmpleado==c.IdEmpleado && h.Fecha==c.Fecha && h.HoraInicio<c.HoraFin && h.HoraFin>c.HoraInicio,ct) &&
            !await db.Ausenciasempleado.AnyAsync(a=>a.IdEmpleado==c.IdEmpleado && a.Estado=="aprobada" && a.FechaInicio<=c.Fecha && a.FechaFin>=c.Fecha,ct);
    }
    public static bool Overlaps(TimeSpan start, TimeSpan end, TimeSpan otherStart, TimeSpan otherEnd) => start < otherEnd && end > otherStart;
}
