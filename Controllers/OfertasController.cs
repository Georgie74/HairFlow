using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles = "propietario,encargado")]
public sealed class OfertasController(HairFlowContext db, ManagementAccess access) : Controller
{
    [HttpGet] public async Task<IActionResult> Edit(int sucursalId, int? id, CancellationToken ct)
    {
        var branch = await access.Branches(User).SingleOrDefaultAsync(s => s.IdSucursal == sucursalId, ct);
        if (branch is null) return NotFound();
        var offer = id.HasValue ? await db.Sucursalservicios.SingleOrDefaultAsync(s => s.IdSucursalServicio == id && s.IdSucursal == sucursalId, ct) : null;
        if (id.HasValue && offer is null) return NotFound();
        await Options(branch.IdBarberia, offer?.IdServicio, ct);
        return View(offer is null ? new OfertaForm() : new OfertaForm { IdServicio = offer.IdServicio, Precio = offer.Precio, DuracionMinutos = offer.DuracionMinutos, Activo = offer.Activo });
    }
    [HttpPost] public async Task<IActionResult> Edit(int sucursalId, int? id, OfertaForm form, CancellationToken ct)
    {
        var branch = await access.Branches(User).SingleOrDefaultAsync(s => s.IdSucursal == sucursalId, ct);
        if (branch is null) return NotFound();
        var offer = id.HasValue ? await db.Sucursalservicios.SingleOrDefaultAsync(s => s.IdSucursalServicio == id && s.IdSucursal == sucursalId, ct) : null;
        if (id.HasValue && offer is null) return NotFound();
        if (offer is not null && offer.IdServicio != form.IdServicio) ModelState.AddModelError("IdServicio", "No se puede reemplazar el servicio de una oferta existente.");
        // Serializa la validación con cambios concurrentes del servicio principal.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var services = await db.Servicios.FromSqlInterpolated($"SELECT * FROM servicios WHERE idServicio={form.IdServicio} AND idBarberia={branch.IdBarberia} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var parent = services.SingleOrDefault(s => s.IdBarberia == branch.IdBarberia);
        if (form.Activo && (parent?.Activo != true || !branch.Activo ||
            !await db.Barberias.AnyAsync(b => b.IdBarberia == branch.IdBarberia && b.Activo, ct)))
            ModelState.AddModelError(nameof(form.Activo), "No se puede activar una oferta si su servicio, sucursal o barbería están inactivos.");
        int existingServiceId = offer?.IdServicio ?? 0;
        if (!await db.Servicios.AnyAsync(s => s.IdServicio == form.IdServicio && s.IdBarberia == branch.IdBarberia && (s.Activo || s.IdServicio == existingServiceId), ct)) ModelState.AddModelError("IdServicio", "El servicio no pertenece al catálogo autorizado.");
        if (offer is null && await db.Sucursalservicios.AnyAsync(s => s.IdSucursal == sucursalId && s.IdServicio == form.IdServicio, ct)) ModelState.AddModelError("IdServicio", "Esta oferta ya existe; edítala desde la sucursal.");
        if (ModelState.IsValid)
        {
            if (offer is null) { offer = new SucursalServicio { IdSucursal = sucursalId, IdServicio = form.IdServicio }; db.Sucursalservicios.Add(offer); }
            offer.Precio = form.Precio; offer.DuracionMinutos = form.DuracionMinutos; offer.Activo = form.Activo;
            access.Audit(User, "sucursalservicios", "guardarOferta", sucursalId);
            try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return RedirectToAction("Details", "Sucursales", new { id = sucursalId }); }
            catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 }) { db.ChangeTracker.Clear(); ModelState.AddModelError("", "La oferta ya fue creada por otra solicitud. Revisa el listado."); }
        }
        await Options(branch.IdBarberia, offer?.IdServicio, ct); return View(form);
    }
    private async Task Options(int businessId, int? currentServiceId, CancellationToken ct) => ViewBag.Servicios = new SelectList(await db.Servicios.AsNoTracking().Where(s => s.IdBarberia == businessId && (s.Activo || s.IdServicio == currentServiceId)).OrderBy(s => s.Nombre).ToListAsync(ct), "IdServicio", "Nombre");
}
