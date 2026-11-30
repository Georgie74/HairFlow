using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles = "propietario")]
public sealed class ServiciosController(HairFlowContext db, ManagementAccess access) : Controller
{
    [HttpGet] public async Task<IActionResult> Create(int barberiaId, CancellationToken ct)
        => await access.Businesses(User).AnyAsync(b => b.IdBarberia == barberiaId && b.Activo, ct) ? View("Edit", new ServicioForm()) : NotFound();
    [HttpPost] public async Task<IActionResult> Create(int barberiaId, ServicioForm form, CancellationToken ct)
    {
        if (!await access.Businesses(User).AnyAsync(b => b.IdBarberia == barberiaId && b.Activo, ct)) return NotFound();
        if (!ModelState.IsValid) return View("Edit", form);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var service = new Servicio { IdBarberia = barberiaId, Nombre = form.Nombre.Trim(), Descripcion = form.Descripcion?.Trim(), Activo = true };
        db.Servicios.Add(service); await db.SaveChangesAsync(ct);
        access.Audit(User, "servicios", "crear", service.IdServicio); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return RedirectToAction("Details", "Barberias", new { id = barberiaId });
    }
    [HttpGet] public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var s = await Find(id, ct); return s is null ? NotFound() : View(new ServicioForm { Nombre = s.Nombre, Descripcion = s.Descripcion, Activo = s.Activo });
    }
    [HttpPost] public async Task<IActionResult> Edit(int id, ServicioForm form, CancellationToken ct)
    {
        var s = await Find(id, ct); if (s is null) return NotFound();
        if (!ModelState.IsValid) return View(form);
        s.Nombre = form.Nombre.Trim(); s.Descripcion = form.Descripcion?.Trim(); s.Activo = form.Activo;
        access.Audit(User, "servicios", "editar", id); await db.SaveChangesAsync(ct);
        return RedirectToAction("Details", "Barberias", new { id = s.IdBarberia });
    }
    private Task<Servicio?> Find(int id, CancellationToken ct)
    { var ids = access.Businesses(User).Select(b => b.IdBarberia); return db.Servicios.SingleOrDefaultAsync(s => s.IdServicio == id && ids.Contains(s.IdBarberia), ct); }
}
