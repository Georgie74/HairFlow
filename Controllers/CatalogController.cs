using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[AllowAnonymous]
public sealed class CatalogController(CatalogService catalog) : Controller
{
    [HttpGet] public async Task<IActionResult> Index([Bind("Texto,Ubicacion,Servicio,ServicioId,Minima,Page")] SearchForm form, CancellationToken ct)
    {
        form.CortesDisponibles = await catalog.GetAvailableCutServicesAsync(ct);
        ViewData["CatalogSearchForm"] = form;
        ViewData["CatalogSearchHasErrors"] = !ModelState.IsValid;
        if (!ModelState.IsValid) return View(form);
        var query = catalog.Query(form);
        var ordered = form.ServicioId.HasValue
            ? query.OrderByDescending(b => b.Calificacion.HasValue)
                .ThenByDescending(b => b.Calificacion)
                .ThenBy(b => b.Nombre)
                .ThenBy(b => b.Id)
            : query.OrderBy(b => b.Nombre).ThenBy(b => b.Id);
        var rows = await ordered.Skip((form.Page - 1) * 12).Take(13).ToListAsync(ct);
        form.HasNext = rows.Count > 12;
        form.Results = rows.Take(12).ToList();

        var branches = await catalog.GetActiveBranchesAsync(
            form.Results.Select(b => b.Id).ToArray(), form.ServicioId, ct);
        var branchesByBusiness = branches.ToLookup(branch => branch.IdBarberia);
        foreach (var business in form.Results)
            business.Sucursales = branchesByBusiness[business.Id].ToList();

        return View(form);
    }
    [HttpGet] public async Task<IActionResult> Details(int id, CancellationToken ct)
    { var details = await catalog.DetailsAsync(id, ct); return details is null ? NotFound() : View(details); }

    [HttpGet] public async Task<IActionResult> Mapa([Bind("Texto,Servicio,Lat,Lon,RadioKm")] MapFilterForm filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(new MapViewModel { Filter = filter });
        var branches = await catalog.GetMapBranchesAsync(filter, ct);
        var vm = new MapViewModel
        {
            Filter = filter,
            SucursalesConUbicacion = branches.Where(b => b.TieneCoordenadas).OrderBy(b => b.DistanciaKm.HasValue ? b.DistanciaKm.Value : double.MaxValue).ThenBy(b => b.BarberiaNombre).ToList(),
            SucursalesSinUbicacion = branches.Where(b => !b.TieneCoordenadas).OrderBy(b => b.BarberiaNombre).ToList(),
            ServiciosDisponibles = await catalog.GetActiveServiceNamesAsync(ct)
        };
        return View(vm);
    }

    [HttpGet] public async Task<IActionResult> MapData([Bind("Texto,Servicio,Lat,Lon,RadioKm")] MapFilterForm filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var branches = await catalog.GetMapBranchesAsync(filter, ct);
        return Json(branches);
    }
}
