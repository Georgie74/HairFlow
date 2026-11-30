using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles = "propietario,encargado")]
public sealed class SucursalesController(HairFlowContext db, ManagementAccess access) : Controller
{
    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct) => View(await access.Branches(User).AsNoTracking().OrderBy(s => s.Nombre).ToListAsync(ct));
    [HttpGet] public async Task<IActionResult> Create(int barberiaId, CancellationToken ct)
        => await access.Businesses(User).AnyAsync(b => b.IdBarberia == barberiaId && b.Activo, ct) ? View("Edit", new SucursalForm()) : NotFound();
    [HttpPost] public async Task<IActionResult> Create(int barberiaId, SucursalForm form, CancellationToken ct)
    {
        if (!await access.Businesses(User).AnyAsync(b => b.IdBarberia == barberiaId && b.Activo, ct)) return NotFound();
        if (!ModelState.IsValid) return View("Edit", form);
        var branch = new Sucursal { IdBarberia = barberiaId };
        Apply(branch, form); branch.Activo = true;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Sucursales.Add(branch); await db.SaveChangesAsync(ct);
        access.Audit(User, "sucursales", "crear", branch.IdSucursal); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return RedirectToAction(nameof(Details), new { id = branch.IdSucursal });
    }
    [HttpGet] public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var b = await access.Branches(User).AsNoTracking().SingleOrDefaultAsync(s => s.IdSucursal == id, ct);
        if (b is null) return NotFound();
        return View(new SucursalForm { Nombre = b.Nombre, Direccion = b.Direccion, Zona = b.Zona, Ciudad = b.Ciudad, Telefono = b.Telefono, Latitud = b.Latitud, Longitud = b.Longitud, Activo = b.Activo });
    }
    [HttpPost] public async Task<IActionResult> Edit(int id, SucursalForm form, CancellationToken ct)
    {
        var b = await access.Branches(User).SingleOrDefaultAsync(s => s.IdSucursal == id, ct);
        if (b is null) return NotFound();
        if (!ModelState.IsValid) return View(form);
        Apply(b, form); access.Audit(User, "sucursales", "editar", id); await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }
    [HttpGet] public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var branch = await access.Branches(User).AsNoTracking().SingleOrDefaultAsync(s => s.IdSucursal == id, ct);
        if (branch is null) return NotFound();
        var offers = await (from ss in db.Sucursalservicios join s in db.Servicios on ss.IdServicio equals s.IdServicio where ss.IdSucursal == id && s.IdBarberia == branch.IdBarberia select new OfferRow { Id = ss.IdSucursalServicio, Nombre = s.Nombre, Precio = ss.Precio, Duracion = ss.DuracionMinutos, Activo = ss.Activo }).ToListAsync(ct);
        return View(new BranchManagement { Sucursal = branch, Ofertas = offers, Owner = await access.Businesses(User).AnyAsync(b => b.IdBarberia == branch.IdBarberia, ct) });
    }
    private static void Apply(Sucursal b, SucursalForm f)
    { b.Nombre = f.Nombre.Trim(); b.Direccion = f.Direccion.Trim(); b.Zona = f.Zona?.Trim(); b.Ciudad = f.Ciudad.Trim(); b.Telefono = f.Telefono?.Trim(); b.Latitud = f.Latitud; b.Longitud = f.Longitud; b.Activo = f.Activo; }
}
