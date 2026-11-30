using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles = "propietario")]
public sealed class BarberiasController(HairFlowContext db, ManagementAccess access) : Controller
{
    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct) => View(await access.Businesses(User).AsNoTracking().OrderBy(b => b.Nombre).ToListAsync(ct));
    [HttpGet] public IActionResult Create() => User.HasClaim("permission", "administrarBarberias") ? View("Edit", new BarberiaForm()) : Forbid();
    [HttpPost] public async Task<IActionResult> Create(BarberiaForm form, CancellationToken ct)
    {
        if (!User.HasClaim("permission", "administrarBarberias")) return Forbid();
        if (!ModelState.IsValid) return View("Edit", form);
        var entity = new Barberia { IdPropietario = AccountService.UserId(User), Nombre = form.Nombre.Trim(), Descripcion = form.Descripcion?.Trim(), Activo = true };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Barberias.Add(entity); await db.SaveChangesAsync(ct);
        access.Audit(User, "barberias", "crear", entity.IdBarberia); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return RedirectToAction(nameof(Details), new { id = entity.IdBarberia });
    }
    [HttpGet] public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var b = await access.Businesses(User).AsNoTracking().SingleOrDefaultAsync(b => b.IdBarberia == id, ct);
        return b is null ? NotFound() : View(new BarberiaForm { Nombre = b.Nombre, Descripcion = b.Descripcion, Activo = b.Activo });
    }
    [HttpPost] public async Task<IActionResult> Edit(int id, BarberiaForm form, CancellationToken ct)
    {
        var b = await access.Businesses(User).SingleOrDefaultAsync(b => b.IdBarberia == id, ct);
        if (b is null) return NotFound();
        if (!ModelState.IsValid) return View(form);
        b.Nombre = form.Nombre.Trim(); b.Descripcion = form.Descripcion?.Trim(); b.Activo = form.Activo;
        access.Audit(User, "barberias", "editar", id); await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Details), new { id });
    }
    [HttpGet] public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var b = await access.Businesses(User).AsNoTracking().SingleOrDefaultAsync(b => b.IdBarberia == id, ct);
        if (b is null) return NotFound();
        return View(new BusinessDetails { Barberia = b, Sucursales = await db.Sucursales.AsNoTracking().Where(s => s.IdBarberia == id).OrderBy(s => s.Nombre).ToListAsync(ct), Servicios = await db.Servicios.AsNoTracking().Where(s => s.IdBarberia == id).OrderBy(s => s.Nombre).ToListAsync(ct) });
    }
}
