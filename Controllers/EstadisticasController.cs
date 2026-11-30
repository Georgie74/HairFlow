using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace HairFlow.Controllers;
[Authorize(Roles="propietario")]
public sealed class EstadisticasController(StatisticsService statistics):Controller
{
    [HttpGet, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(StatisticsFilter filter,int? n,int? k,CancellationToken ct)
    {
        bool IsBinomialKey(string key)=>key.Equals("n",StringComparison.OrdinalIgnoreCase)||key.Equals("k",StringComparison.OrdinalIgnoreCase);
        var bindingErrors=ModelState.Where(entry=>entry.Value?.Errors.Count>0).ToArray();
        if(bindingErrors.Any(entry=>!IsBinomialKey(entry.Key)))return BadRequest("Filtros inválidos.");
        var model=await statistics.QueryAsync(User,filter,ct,n,k);
        if(model is null)return NotFound();
        if(bindingErrors.Length>0)
        {
            model.Binomial=null;
            model.ErrorBinomial="n y k deben ser números enteros.";
        }
        return View(model);
    }
}
