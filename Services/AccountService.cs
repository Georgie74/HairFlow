using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HairFlow.Data;
using HairFlow.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Services;

public sealed class AccountService(HairFlowContext db, PasswordVerifier passwords, TimeProvider? clock = null)
{
    public static readonly string[] Roles = ["cliente", "propietario", "encargado", "empleado"];
    public async Task<Usuario?> AuthenticateAsync(string email, string password, CancellationToken ct)
    {
        var user = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(x => x.Correo == email.Trim(), ct);
        bool valid = passwords.Verify(password, user?.Contrasena);
        return valid && user?.Activo == true ? user : null;
    }

    public async Task<ClaimsPrincipal?> PrincipalAsync(Usuario user, CancellationToken ct)
    {
        var roles = await (from ur in db.Usuarioroles
                           join r in db.Roles on ur.IdRol equals r.IdRol
                           where ur.IdUsuario == user.IdUsuario && Enumerable.Contains(Roles, r.Nombre)
                           select r.Nombre).Distinct().ToListAsync(ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
            (clock ?? TimeProvider.System).GetUtcNow(), "America/La_Paz").DateTime);
        var operationalBranches = db.Sucursales.Where(s => s.Activo &&
            db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo)).Select(s => s.IdSucursal);
        if (roles.Contains("encargado") && !await db.Encargadossucursal.AnyAsync(e =>
            e.IdUsuario == user.IdUsuario && e.Activo && e.FechaInicio <= today &&
            (e.FechaFin == null || e.FechaFin >= today) && operationalBranches.Contains(e.IdSucursal), ct))
            roles.Remove("encargado");
        if (roles.Contains("empleado") && !await db.Empleados.AnyAsync(e =>
            e.IdUsuario == user.IdUsuario && e.Activo && operationalBranches.Contains(e.IdSucursal), ct))
            roles.Remove("empleado");
        if (roles.Count == 0) return null;
        var permissions = await (from ur in db.Usuarioroles
                                 join r in db.Roles on ur.IdRol equals r.IdRol
                                 join rp in db.Rolpermisos on r.IdRol equals rp.IdRol
                                 join p in db.Permisos on rp.IdPermiso equals p.IdPermiso
                                 where ur.IdUsuario == user.IdUsuario && roles.Contains(r.Nombre)
                                 select p.Nombre).Distinct().ToListAsync(ct);
        var claims = new List<Claim> {
            new(ClaimTypes.NameIdentifier, user.IdUsuario.ToString()),
            new(ClaimTypes.Name, user.Nombre + " " + user.Apellido),
            new("credential-version", CredentialVersion(user.Contrasena))
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        claims.AddRange(permissions.Select(p => new Claim("permission", p)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static string CredentialVersion(string hash) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash)));
    public static int UserId(ClaimsPrincipal user) => int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ? id : 0;
}
