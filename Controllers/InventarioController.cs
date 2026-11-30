using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Controllers;

[Authorize(Roles = "propietario,encargado")]
public sealed class InventarioController(
    HairFlowContext db,
    InventoryAccessService inventory,
    InventoryMovementService movements,
    ManagementAccess audit) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? barberiaId, int? sucursalId, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();

        var businesses = await inventory.Businesses(User).OrderBy(b => b.Nombre)
            .Select(b => new InventarioBarberiaOption { Id = b.IdBarberia, Nombre = b.Nombre })
            .ToListAsync(ct);
        var branches = await inventory.Branches(User).OrderBy(s => s.Nombre)
            .Select(s => new { s.IdSucursal, s.IdBarberia, s.Nombre, Operativa = s.Activo && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo) })
            .ToListAsync(ct);

        if (sucursalId is int selectedBranchId)
        {
            var selectedBranch = branches.SingleOrDefault(s => s.IdSucursal == selectedBranchId);
            if (selectedBranch is null || (barberiaId.HasValue && selectedBranch.IdBarberia != barberiaId))
                return NotFound();
            barberiaId = selectedBranch.IdBarberia;
        }
        else if (!barberiaId.HasValue && businesses.Count == 1)
        {
            barberiaId = businesses[0].Id;
        }

        if (barberiaId.HasValue && businesses.All(b => b.Id != barberiaId))
            return NotFound();

        var branchOptions = branches.Where(s => s.IdBarberia == barberiaId)
            .Select(s => new InventarioSucursalOption { Id = s.IdSucursal, Nombre = s.Nombre })
            .ToList();
        var model = new InventarioIndexViewModel
        {
            BarberiaId = barberiaId,
            SucursalId = sucursalId,
            PuedeRegistrarMovimientos = branches.Any(s => s.IdSucursal == sucursalId && s.Operativa),
            Barberias = businesses,
            Sucursales = branchOptions,
            SucursalNombre = branchOptions.SingleOrDefault(s => s.Id == sucursalId)?.Nombre
        };

        if (barberiaId.HasValue)
        {
            model.Productos = await db.Productos.AsNoTracking()
                .Where(p => p.IdBarberia == barberiaId.Value)
                .OrderBy(p => p.Nombre)
                .Select(p => new InventarioProductoRow
                {
                    IdProducto = p.IdProducto,
                    Nombre = p.Nombre,
                    Unidad = p.Unidad,
                    Activo = p.Activo,
                    Stock = sucursalId.HasValue
                        ? db.Inventario.AsNoTracking()
                            .Where(i => i.IdSucursal == sucursalId.Value && i.IdProducto == p.IdProducto)
                            .Select(i => (int?)i.Stock)
                            .FirstOrDefault()
                        : null
                })
                .ToListAsync(ct);
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int barberiaId, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var business = await FindBusiness(barberiaId, ct);
        return business is null ? NotFound() : View("Edit", NewForm(business));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int barberiaId, [Bind("Nombre,Unidad")] ProductoForm form, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var business = await FindBusiness(barberiaId, ct);
        if (business is null) return NotFound();
        SetFormContext(form, business, false);
        if (!ModelState.IsValid) return View("Edit", form);

        var name = form.Nombre.Trim();
        if (await db.Productos.AnyAsync(p => p.IdBarberia == barberiaId && p.Nombre == name, ct))
        {
            ModelState.AddModelError(nameof(form.Nombre), "Ya existe un producto con ese nombre en esta barbería.");
            return View("Edit", form);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var product = new Producto
        {
            IdBarberia = barberiaId,
            Nombre = name,
            Unidad = form.Unidad.Trim(),
            Activo = true
        };
        db.Productos.Add(product);
        try
        {
            await db.SaveChangesAsync(ct);
            audit.Audit(User, "productos", "crear", product.IdProducto);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            ModelState.AddModelError(nameof(form.Nombre), "Ya existe un producto con ese nombre en esta barbería.");
            return View("Edit", form);
        }

        TempData["StatusMessage"] = "Producto creado.";
        return RedirectToAction(nameof(Index), new { barberiaId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var product = await FindProduct(id, ct);
        if (product is null) return NotFound();
        var business = await FindBusiness(product.IdBarberia, ct);
        if (business is null) return NotFound();
        return View(NewForm(business, product));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Nombre,Unidad")] ProductoForm form, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var product = await FindProduct(id, ct);
        if (product is null) return NotFound();
        var business = await FindBusiness(product.IdBarberia, ct);
        if (business is null) return NotFound();
        SetFormContext(form, business, true, id);
        if (!ModelState.IsValid) return View(form);

        var name = form.Nombre.Trim();
        if (await db.Productos.AnyAsync(p => p.IdBarberia == product.IdBarberia &&
                                            p.IdProducto != id && p.Nombre == name, ct))
        {
            ModelState.AddModelError(nameof(form.Nombre), "Ya existe un producto con ese nombre en esta barbería.");
            return View(form);
        }

        product.Nombre = name;
        product.Unidad = form.Unidad.Trim();
        audit.Audit(User, "productos", "editar", id);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            db.ChangeTracker.Clear();
            ModelState.AddModelError(nameof(form.Nombre), "Ya existe un producto con ese nombre en esta barbería.");
            return View(form);
        }

        TempData["StatusMessage"] = "Producto actualizado.";
        return RedirectToAction(nameof(Index), new { barberiaId = product.IdBarberia });
    }

    [HttpGet]
    public async Task<IActionResult> Desactivar(int id, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var product = await FindProduct(id, ct);
        if (product is null) return NotFound();
        var business = await FindBusiness(product.IdBarberia, ct);
        if (business is null) return NotFound();
        return View(new ConfirmarDesactivacionProducto
        {
            IdProducto = product.IdProducto,
            BarberiaId = business.IdBarberia,
            Nombre = product.Nombre,
            BarberiaNombre = business.Nombre
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmarDesactivacion(int id, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var product = await FindProduct(id, ct);
        if (product is null) return NotFound();
        if (!product.Activo)
            return RedirectToAction(nameof(Index), new { barberiaId = product.IdBarberia });

        product.Activo = false;
        audit.Audit(User, "productos", "desactivar", id);
        await db.SaveChangesAsync(ct);

        TempData["StatusMessage"] = "Producto desactivado; sus registros de existencia se conservaron.";
        return RedirectToAction(nameof(Index), new { barberiaId = product.IdBarberia });
    }

    [HttpGet]
    public async Task<IActionResult> Reactivar(int id, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var product = await FindProduct(id, ct);
        if (product is null) return NotFound();
        var business = await FindBusiness(product.IdBarberia, ct);
        if (business is null) return NotFound();
        if (!business.Activo) return Conflict("Reactiva primero la barbería.");
        return View(new ConfirmarDesactivacionProducto
        {
            IdProducto = id, BarberiaId = business.IdBarberia,
            Nombre = product.Nombre, BarberiaNombre = business.Nombre
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmarReactivacion(int id, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var product = await FindProduct(id, ct);
        if (product is null) return NotFound();
        var business = await FindBusiness(product.IdBarberia, ct);
        if (business is null) return NotFound();
        if (!business.Activo) return Conflict("Reactiva primero la barbería.");
        if (!product.Activo)
        {
            product.Activo = true;
            audit.Audit(User, "productos", "reactivar", id);
            await db.SaveChangesAsync(ct);
        }
        TempData["StatusMessage"] = "Producto activo; existencias e historial conservados.";
        return RedirectToAction(nameof(Index), new { barberiaId = product.IdBarberia });
    }

    [HttpGet]
    public async Task<IActionResult> RegistrarMovimiento(int productoId, int sucursalId, CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var form = await LoadMovementForm(productoId, sucursalId, ct);
        return form is null ? NotFound() : View(form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarMovimiento(
        int productoId,
        int sucursalId,
        [Bind("Tipo,Cantidad,Motivo")] InventarioMovimientoForm form,
        CancellationToken ct)
    {
        if (!inventory.CanManage(User)) return Forbid();
        var movementForm = await LoadMovementForm(productoId, sucursalId, ct);
        if (movementForm is null) return NotFound();
        CopyMovementContext(movementForm, form);
        if (!ModelState.IsValid) return View(movementForm);

        var result = await movements.RegisterAsync(
            sucursalId,
            productoId,
            form.Tipo,
            form.Cantidad,
            form.Motivo,
            AccountService.UserId(User),
            ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", result.Error ?? "No se pudo registrar el movimiento.");
            movementForm.StockActual = await CurrentStock(productoId, sucursalId, ct);
            return View(movementForm);
        }

        TempData["StatusMessage"] = "Movimiento registrado y existencias actualizadas.";
        return RedirectToAction(nameof(Movimientos), new { sucursalId, productoId });
    }

    [HttpGet]
    public async Task<IActionResult> Movimientos(int sucursalId, int pagina = 1, int? productoId = null, CancellationToken ct = default)
    {
        if (!inventory.CanManage(User)) return Forbid();
        if (pagina < 1) return BadRequest();

        var branch = await inventory.Branches(User)
            .Where(s => s.IdSucursal == sucursalId)
            .Select(s => new { s.IdSucursal, s.Nombre })
            .SingleOrDefaultAsync(ct);
        if (branch is null) return NotFound();

        string? productName = null;
        if (productoId.HasValue)
        {
            productName = await db.Productos.AsNoTracking()
                .Where(p => p.IdProducto == productoId && db.Inventario.Any(i =>
                    i.IdProducto == p.IdProducto && i.IdSucursal == sucursalId))
                .Select(p => p.Nombre)
                .SingleOrDefaultAsync(ct);
            if (productName is null) return NotFound();
        }

        var query =
            from movement in db.Movimientosinventario.AsNoTracking()
            join stock in db.Inventario.AsNoTracking() on movement.IdInventario equals stock.IdInventario
            join product in db.Productos.AsNoTracking() on stock.IdProducto equals product.IdProducto
            join user in db.Usuarios.AsNoTracking() on movement.IdUsuario equals (int?)user.IdUsuario into users
            from actor in users.DefaultIfEmpty()
            where stock.IdSucursal == sucursalId
            select new InventarioMovimientoRow
            {
                IdMovimiento = movement.IdMovimiento,
                ProductoId = product.IdProducto,
                ProductoNombre = product.Nombre,
                Tipo = movement.Tipo,
                Cantidad = movement.Cantidad,
                Motivo = movement.Motivo,
                Fecha = movement.Fecha,
                Usuario = actor == null ? "Sistema" : actor.Nombre + " " + actor.Apellido
            };
        if (productoId.HasValue) query = query.Where(m => m.ProductoId == productoId.Value);

        const int pageSize = 25;
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        if (pagina > pages) return NotFound();
        var rows = await query.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.IdMovimiento)
            .Skip((pagina - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return View(new InventarioMovimientosViewModel
        {
            SucursalId = branch.IdSucursal,
            SucursalNombre = branch.Nombre,
            ProductoId = productoId,
            ProductoNombre = productName,
            Pagina = pagina,
            Paginas = pages,
            Total = total,
            Movimientos = rows
        });
    }

    private Task<Barberia?> FindBusiness(int id, CancellationToken ct)
        => inventory.Businesses(User).SingleOrDefaultAsync(b => b.IdBarberia == id, ct);

    private async Task<Producto?> FindProduct(int id, CancellationToken ct)
    {
        var product = await db.Productos.AsTracking().SingleOrDefaultAsync(p => p.IdProducto == id, ct);
        if (product is null) return null;
        return await inventory.Businesses(User).AnyAsync(b => b.IdBarberia == product.IdBarberia, ct)
            ? product
            : null;
    }

    private async Task<InventarioMovimientoForm?> LoadMovementForm(int productoId, int sucursalId, CancellationToken ct)
    {
        var branch = await inventory.Branches(User)
            .Where(s => s.IdSucursal == sucursalId && s.Activo && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo))
            .Select(s => new { s.IdSucursal, s.IdBarberia, s.Nombre })
            .SingleOrDefaultAsync(ct);
        if (branch is null) return null;

        var product = await db.Productos.AsNoTracking()
            .Where(p => p.IdProducto == productoId && p.IdBarberia == branch.IdBarberia && p.Activo)
            .Select(p => new { p.IdProducto, p.Nombre })
            .SingleOrDefaultAsync(ct);
        if (product is null) return null;

        return new InventarioMovimientoForm
        {
            ProductoId = product.IdProducto,
            ProductoNombre = product.Nombre,
            SucursalId = branch.IdSucursal,
            SucursalNombre = branch.Nombre,
            StockActual = await CurrentStock(productoId, sucursalId, ct)
        };
    }

    private async Task<int?> CurrentStock(int productoId, int sucursalId, CancellationToken ct)
        => await db.Inventario.AsNoTracking()
            .Where(i => i.IdSucursal == sucursalId && i.IdProducto == productoId)
            .Select(i => (int?)i.Stock)
            .SingleOrDefaultAsync(ct);

    private static void CopyMovementContext(InventarioMovimientoForm destination, InventarioMovimientoForm source)
    {
        destination.Tipo = source.Tipo;
        destination.Cantidad = source.Cantidad;
        destination.Motivo = source.Motivo;
    }

    private static ProductoForm NewForm(Barberia business, Producto? product = null)
        => new()
        {
            BarberiaId = business.IdBarberia,
            BarberiaNombre = business.Nombre,
            IdProducto = product?.IdProducto,
            Nombre = product?.Nombre ?? "",
            Unidad = product?.Unidad ?? "",
            EsEdicion = product is not null
        };

    private static void SetFormContext(ProductoForm form, Barberia business, bool edit, int? id = null)
    {
        form.BarberiaId = business.IdBarberia;
        form.BarberiaNombre = business.Nombre;
        form.EsEdicion = edit;
        form.IdProducto = id;
    }
}
