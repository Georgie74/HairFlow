using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Controllers;
[Authorize(Roles = "propietario")]
public sealed class AssignmentsController(HairFlowContext db, ManagementAccess access) : Controller
{
    private Task<Sucursal?> Owned(int sucursalId, CancellationToken ct)
    {
        var ids = access.Businesses(User).Select(b => b.IdBarberia);
        return db.Sucursales.SingleOrDefaultAsync(s => s.IdSucursal == sucursalId && ids.Contains(s.IdBarberia), ct);
    }
    [HttpGet] public async Task<IActionResult> Index(int sucursalId, CancellationToken ct)
    {
        if (await Owned(sucursalId, ct) is null) return NotFound();
        var rows = await (from e in db.Encargadossucursal join u in db.Usuarios on e.IdUsuario equals u.IdUsuario where e.IdSucursal == sucursalId select new AssignmentRow { Correo = u.Correo, Rol = "encargado", Activo = e.Activo, Desde = e.FechaInicio, Hasta = e.FechaFin }).ToListAsync(ct);
        rows.AddRange(await (from e in db.Empleados join u in db.Usuarios on e.IdUsuario equals u.IdUsuario where e.IdSucursal == sucursalId select new AssignmentRow { Correo = u.Correo, Rol = "empleado", Activo = e.Activo }).ToListAsync(ct));
        return View(rows);
    }
    [HttpGet] public async Task<IActionResult> Edit(int sucursalId, CancellationToken ct, int? empleadoId=null)
        => await Owned(sucursalId, ct) is null ? NotFound() : View(new AssignmentForm { Rol = empleadoId.HasValue ? "empleado" : "encargado" });
    [HttpPost] public async Task<IActionResult> Edit(int sucursalId, AssignmentForm form, CancellationToken ct, int? empleadoId=null)
    {
        if (await Owned(sucursalId, ct) is null) return NotFound();
        if (form.Rol == "encargado" && !User.HasClaim("permission", "asignarEncargado")) return Forbid();
        if (empleadoId.HasValue && (form.Rol!="empleado" || !await db.Empleados.AnyAsync(e=>e.IdEmpleado==empleadoId && e.IdSucursal==sucursalId,ct)))return NotFound();
        if (!ModelState.IsValid) return View(form);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var user = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == form.Correo.Trim() && u.Activo, ct);
        if (user is null) { ModelState.AddModelError("", "No se puede asignar esta cuenta. Comprueba sus datos y estado."); return View(form); }
        if (form.Rol == "encargado")
        {
            var assignment = await db.Encargadossucursal.SingleOrDefaultAsync(e => e.IdUsuario == user.IdUsuario && e.IdSucursal == sucursalId, ct);
            if (assignment is null)
            {
                if (!form.Activo) { ModelState.AddModelError("", "No existe una asignación para desactivar."); return View(form); }
                assignment = new EncargadoSucursal { IdUsuario = user.IdUsuario, IdSucursal = sucursalId }; db.Encargadossucursal.Add(assignment);
            }
            assignment.FechaInicio = form.FechaInicio; assignment.FechaFin = form.FechaFin; assignment.Activo = form.Activo;
        }
        else
        {
            var employee = await db.Empleados.SingleOrDefaultAsync(e => e.IdUsuario == user.IdUsuario, ct);
            if(empleadoId.HasValue)
            {
                var selected=await db.Empleados.SingleAsync(e=>e.IdEmpleado==empleadoId && e.IdSucursal==sucursalId,ct);
                if((selected.IdUsuario.HasValue && selected.IdUsuario!=user.IdUsuario)||(employee is not null && employee.IdEmpleado!=selected.IdEmpleado))
                {ModelState.AddModelError("", "La cuenta o ficha ya está vinculada. No se reemplazó el vínculo.");return View(form);}
                selected.IdUsuario=user.IdUsuario;employee=selected;
            }
            if (employee is not null && employee.IdSucursal != sucursalId)
            { ModelState.AddModelError("", "La cuenta ya está vinculada a otra sucursal. No se trasladó el vínculo."); return View(form); }
            if (employee is null)
            {
                if (!form.Activo) { ModelState.AddModelError("", "No existe un vínculo para desactivar."); return View(form); }
                employee = new Empleado { IdUsuario = user.IdUsuario, IdSucursal = sucursalId, Nombre = user.Nombre, Apellido = user.Apellido, Telefono = user.Telefono }; db.Empleados.Add(employee);
            }
            employee.Activo = form.Activo;
        }
        var role = await db.Roles.SingleAsync(r => r.Nombre == form.Rol, ct);
        if (form.Activo && !await db.Usuarioroles.AnyAsync(r => r.IdUsuario == user.IdUsuario && r.IdRol == role.IdRol, ct))
            db.Usuarioroles.Add(new UsuarioRol { IdUsuario = user.IdUsuario, IdRol = role.IdRol });
        access.Audit(User, form.Rol == "encargado" ? "encargadossucursal" : "empleados", form.Activo ? "asignar" : "revocarAsignacion", sucursalId, $"Sucursal {sucursalId}; usuario {user.IdUsuario}; rol {form.Rol}");
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return RedirectToAction(nameof(Index), new { sucursalId }); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); ModelState.AddModelError("", "La asignación cambió en otra solicitud. Revisa el listado antes de reintentar."); return View(form); }
    }
}
