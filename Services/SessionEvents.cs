using HairFlow.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Services;

public sealed class SessionEvents : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<HairFlowContext>();
        var accounts = context.HttpContext.RequestServices.GetRequiredService<AccountService>();
        var user = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(x => x.IdUsuario == AccountService.UserId(context.Principal!), context.HttpContext.RequestAborted);
        if (user?.Activo != true || context.Principal!.FindFirst("credential-version")?.Value != AccountService.CredentialVersion(user.Contrasena))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
            return;
        }
        var principal = await accounts.PrincipalAsync(user, context.HttpContext.RequestAborted);
        if (principal is null) { context.RejectPrincipal(); await context.HttpContext.SignOutAsync(); return; }
        // Refrescar roles y permisos en cada solicitud; las asignaciones se consultan por recurso.
        context.ReplacePrincipal(principal);
    }
}
