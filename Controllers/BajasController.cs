using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HairFlow.Controllers;

[Authorize]
public sealed class BajasController(LogicalDeletionService service) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string tipo = "favoritos", int pagina = 1, CancellationToken ct = default)
    {
        var model = await service.ListAsync(User,tipo,pagina,ct);
        return model is null ? NotFound() : View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Cambiar(string tipo,int id,CancellationToken ct)
    {
        var row=await service.FindAsync(User,tipo,id,ct);
        return row is null ? NotFound() : View(new LogicalDeletionForm { Tipo=tipo,Id=id,Activo=!row.Active,EstadoAnterior=row.Active,Recurso=row });
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Cambiar([Bind("Tipo,Id,Activo,EstadoAnterior,Motivo")] LogicalDeletionForm form,CancellationToken ct)
    {
        var row=await service.FindAsync(User,form.Tipo,form.Id,ct);
        if(row is null)return NotFound();
        form.Recurso=row;
        if(!ModelState.IsValid)return View(form);
        var result=await service.ChangeAsync(User,form,ct);
        if(result.NotFound)return NotFound();
        if(!result.Success){ModelState.AddModelError("",result.Error!);return View(form);}
        TempData["StatusMessage"]="Estado actualizado; registro e historial conservados.";
        return RedirectToAction(nameof(Index),new{tipo=form.Tipo});
    }
}
