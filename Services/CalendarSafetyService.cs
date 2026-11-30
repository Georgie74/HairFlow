using HairFlow.Data;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Services;

// Protocolo compartido con ReservationService. El llamador debe abrir transacción.
public sealed class CalendarSafetyService(HairFlowContext db, TimeProvider clock)
{
    public async Task LockAsync(int branchId, int? employeeId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Falta transacción de agenda.");
        await db.Sucursales.FromSqlInterpolated($"SELECT * FROM sucursales WHERE idSucursal={branchId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if (employeeId.HasValue)
            await db.Empleados.FromSqlInterpolated($"SELECT * FROM empleados WHERE idEmpleado={employeeId.Value} AND idSucursal={branchId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        else
            await db.Empleados.FromSqlInterpolated($"SELECT * FROM empleados WHERE idSucursal={branchId} ORDER BY idEmpleado FOR UPDATE").AsNoTracking().ToListAsync(ct);
    }
    public async Task<bool> PreservesAppointmentsAsync(int branchId, int? employeeId, CancellationToken ct)
    {
        var now = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "America/La_Paz").DateTime;
        var today = DateOnly.FromDateTime(now); var time = now.TimeOfDay;
        var appointments = await db.Citas.AsNoTracking().Where(c =>
            (c.Estado == "pendiente" || c.Estado == "confirmada") &&
            (c.Fecha > today || (c.Fecha == today && c.HoraFin > time)) &&
            (!employeeId.HasValue || c.IdEmpleado == employeeId) &&
            db.Sucursalservicios.Any(o => o.IdSucursalServicio == c.IdSucursalServicio && o.IdSucursal == branchId)).ToListAsync(ct);
        var availability = new AvailabilityService(db, clock);
        foreach (var appointment in appointments)
            if (!await availability.CalendarCoversAsync(appointment, branchId, ct)) return false;
        return true;
    }
}
