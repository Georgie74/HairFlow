using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Controllers;

[Authorize]
public sealed class DashboardController(ResourceAccessService access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? role, int page = 1, CancellationToken ct = default)
    {
        var roles = AccountService.Roles.Where(User.IsInRole).ToList();
        role ??= roles.FirstOrDefault();
        if (role is null || !roles.Contains(role)) return Forbid();
        if (page < 1 || page > 10000) return BadRequest();
        var rows = await access.HistoricalAppointments(User, role).OrderByDescending(c => c.Fecha).ThenByDescending(c => c.HoraInicio).ThenByDescending(c => c.IdCita).Skip((page - 1) * 20).Take(21).ToListAsync(ct);
        return View(new DashboardViewModel { Role = role, Roles = roles, Page = page, HasNext = rows.Count > 20, Appointments = rows.Take(20).ToList(), Branches = await access.Branches(User, role).OrderBy(s => s.Nombre).ToListAsync(ct) });
    }

    [HttpGet]
    public async Task<IActionResult> Branch(int id, string role, CancellationToken ct)
    {
        var branch = await access.Branches(User, role).SingleOrDefaultAsync(s => s.IdSucursal == id, ct);
        return branch is null ? NotFound() : View(branch);
    }

    [HttpGet]
    public async Task<IActionResult> Appointment(int id, string role, CancellationToken ct)
    {
        var appointment = await access.HistoricalAppointments(User, role).SingleOrDefaultAsync(c => c.IdCita == id, ct);
        return appointment is null ? NotFound() : View(appointment);
    }
}
