using System.ComponentModel.DataAnnotations;
using System.Data;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Services;
public sealed class RegistrationService(HairFlowContext db)
{
    public async Task<bool> RegisterAsync(RegisterViewModel form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        var email = form.Correo.Trim();
        if (await db.Usuarios.AnyAsync(u => u.Correo == email, ct)) return false;
        var role = await db.Roles.SingleAsync(r => r.Nombre == "cliente", ct);
        var user = new Usuario { Nombre = form.Nombre.Trim(), Apellido = form.Apellido.Trim(), Correo = email,
            Telefono = string.IsNullOrWhiteSpace(form.Telefono) ? null : form.Telefono.Trim(),
            Contrasena = BCrypt.Net.BCrypt.HashPassword(form.Contrasena, 12), Rol = "cliente", Activo = true };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync(ct);
            db.Usuarioroles.Add(new UsuarioRol { IdUsuario = user.IdUsuario, IdRol = role.IdRol });
            db.Auditoria.Add(new Auditoria { IdUsuario = user.IdUsuario, Tabla = "usuarios", Accion = "registro", Detalle = "Registro de cuenta cliente" });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); return false; }
    }
    public async Task PromoteAsync(int userId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Usuarios.SingleAsync(u => u.IdUsuario == userId && u.Activo, ct);
        var role = await db.Roles.SingleAsync(r => r.Nombre == "propietario", ct);
        if (!await db.Usuarioroles.AnyAsync(ur => ur.IdUsuario == userId && ur.IdRol == role.IdRol, ct))
            db.Usuarioroles.Add(new UsuarioRol { IdUsuario = userId, IdRol = role.IdRol });
        user.Rol = "propietario";
        db.Auditoria.Add(new Auditoria { IdUsuario = userId, Tabla = "usuarioroles", Accion = "activarPropietario", Detalle = "Activación del perfil de propietario por el titular" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
