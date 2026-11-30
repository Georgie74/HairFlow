using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Controllers;

[Authorize]
public sealed class ProfileController(HairFlowContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var user = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.IdUsuario == AccountService.UserId(User) && u.Activo, ct);
        return user is null ? Forbid() : View(new ProfileViewModel { Nombre = user.Nombre, Apellido = user.Apellido, Telefono = user.Telefono });
    }

    [HttpPost]
    public async Task<IActionResult> Index(ProfileViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await db.Usuarios.SingleOrDefaultAsync(u => u.IdUsuario == AccountService.UserId(User) && u.Activo, ct);
        if (user is null) return Forbid();
        // Lista explícita: nunca bindear entidades, roles, activo, correo ni contrasena.
        user.Nombre = model.Nombre.Trim();
        user.Apellido = model.Apellido.Trim();
        user.Telefono = string.IsNullOrWhiteSpace(model.Telefono) ? null : model.Telefono.Trim();
        db.Auditoria.Add(new Auditoria { IdUsuario = user.IdUsuario, Tabla = "usuarios", Accion = "actualizarPerfil", Detalle = "Actualización del perfil propio" });
        await db.SaveChangesAsync(ct); // Perfil y auditoría en la transacción de SaveChanges.
        TempData["Success"] = "Tu perfil se actualizó correctamente.";
        return RedirectToAction(nameof(Index));
    }
}
