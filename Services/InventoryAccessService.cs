using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Services;

public sealed class InventoryAccessService(HairFlowContext db, ManagementAccess management)
{
    public bool CanManage(ClaimsPrincipal user)
        => user.HasClaim("permission", "gestionarInventario") &&
           ((user.IsInRole("propietario") && user.HasClaim("permission", "administrarBarberias")) ||
            (user.IsInRole("encargado") && user.HasClaim("permission", "administrarSucursal")));

    public IQueryable<Barberia> Businesses(ClaimsPrincipal user)
    {
        var owned = management.Businesses(user).Select(b => b.IdBarberia);
        var assigned = management.Branches(user).Select(s => s.IdBarberia);
        return db.Barberias.AsNoTracking()
            .Where(b => owned.Contains(b.IdBarberia) || assigned.Contains(b.IdBarberia));
    }

    public IQueryable<Sucursal> Branches(ClaimsPrincipal user)
        => management.Branches(user).AsNoTracking();

}
