using System.Security.Claims;
using HairFlow.Controllers;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class InventoryChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Pruebas de inventario detenidas: falta ConnectionStrings:HairFlowTests.");

        var target = new MySqlConnectionStringBuilder(connection);
        var live = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (!target.Database.Equals("bddtproy_test", StringComparison.OrdinalIgnoreCase) ||
            target.Database.Equals(live.Database, StringComparison.OrdinalIgnoreCase) ||
            !(target.Database.EndsWith("_test", StringComparison.OrdinalIgnoreCase) ||
              target.Database.EndsWith("_tests", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Pruebas de inventario rechazadas: el destino no es bddtproy_test separado.");

        var actualDatabase = "";
        await using (var probe = new MySqlConnection(connection))
        {
            await probe.OpenAsync();
            await using var command = probe.CreateCommand();
            command.CommandText = "SELECT DATABASE()";
            actualDatabase = Convert.ToString(await command.ExecuteScalarAsync()) ?? "";
            if (!string.Equals(actualDatabase, "bddtproy_test", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Pruebas de inventario detenidas: DATABASE() no coincide con bddtproy_test.");

            command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_type = 'BASE TABLE'";
            var tableCount = Convert.ToInt32(await command.ExecuteScalarAsync());
            command.CommandText = "SELECT COUNT(*) FROM roles";
            var roleCount = Convert.ToInt32(await command.ExecuteScalarAsync());
            command.CommandText = "SELECT COUNT(*) FROM permisos";
            var permissionCount = Convert.ToInt32(await command.ExecuteScalarAsync());
            command.CommandText = "SELECT COUNT(*) FROM rolpermisos";
            var rolePermissionCount = Convert.ToInt32(await command.ExecuteScalarAsync());
            command.CommandText = "SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'";
            var nonSyntheticUsers = Convert.ToInt32(await command.ExecuteScalarAsync());

            if (tableCount != 32 || roleCount != 4 || permissionCount != 8 ||
                rolePermissionCount != 12 || nonSyntheticUsers != 0)
                throw new InvalidOperationException("Pruebas de inventario detenidas: el esquema o sus datos no cumplen las comprobaciones sintéticas.");

            Console.WriteLine($"Conexión de prueba verificada por DATABASE(): {actualDatabase}; {tableCount} tablas; sin cuentas fuera de example.test.");
        }

        var options = new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)))
            .Options;
        await using var db = new HairFlowContext(options);
        var tag = "hf-inventory-" + Guid.NewGuid().ToString("N");
        Console.WriteLine($"Datos sintéticos de inventario identificados por prefijo {tag}.");

        var owner = NewUser(tag + "-owner", "propietario");
        var otherOwner = NewUser(tag + "-other", "propietario");
        var manager = NewUser(tag + "-manager", "cliente");
        var client = NewUser(tag + "-client", "cliente");
        db.Usuarios.AddRange(owner, otherOwner, manager, client);
        await db.SaveChangesAsync();

        var roleIds = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Nombre, r => r.IdRol);
        db.Usuarioroles.AddRange(
            new UsuarioRol { IdUsuario = owner.IdUsuario, IdRol = roleIds["propietario"] },
            new UsuarioRol { IdUsuario = otherOwner.IdUsuario, IdRol = roleIds["propietario"] },
            new UsuarioRol { IdUsuario = manager.IdUsuario, IdRol = roleIds["encargado"] },
            new UsuarioRol { IdUsuario = client.IdUsuario, IdRol = roleIds["cliente"] });
        await db.SaveChangesAsync();

        var business = new Barberia { IdPropietario = owner.IdUsuario, Nombre = tag, Activo = true };
        var otherBusiness = new Barberia { IdPropietario = otherOwner.IdUsuario, Nombre = tag + "-other", Activo = true };
        db.Barberias.AddRange(business, otherBusiness);
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/La_Paz").DateTime);
        var branch = NewBranch(business.IdBarberia, tag + "-branch");
        var unassignedBranch = NewBranch(business.IdBarberia, tag + "-unassigned");
        var otherBranch = NewBranch(otherBusiness.IdBarberia, tag + "-other-branch");
        db.Sucursales.AddRange(branch, unassignedBranch, otherBranch);
        await db.SaveChangesAsync();
        db.Encargadossucursal.Add(new EncargadoSucursal
        {
            IdUsuario = manager.IdUsuario,
            IdSucursal = branch.IdSucursal,
            FechaInicio = today.AddDays(-1),
            Activo = true
        });

        var stockedProduct = new Producto
        {
            IdBarberia = business.IdBarberia,
            Nombre = tag + "-stocked",
            Unidad = "unidad",
            Activo = true
        };
        db.Productos.Add(stockedProduct);
        await db.SaveChangesAsync();
        db.Inventario.Add(new Inventario
        {
            IdSucursal = branch.IdSucursal,
            IdProducto = stockedProduct.IdProducto,
            Stock = 7,
            StockMinimo = 2
        });
        await db.SaveChangesAsync();

        var accounts = new AccountService(db, new PasswordVerifier());
        var ownerPrincipal = (await accounts.PrincipalAsync(owner, default))!;
        var managerPrincipal = (await accounts.PrincipalAsync(manager, default))!;
        var otherOwnerPrincipal = (await accounts.PrincipalAsync(otherOwner, default))!;
        var clientPrincipal = (await accounts.PrincipalAsync(client, default))!;
        var management = new ManagementAccess(db, TimeProvider.System);
        var access = new InventoryAccessService(db, management);
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Inventario: " + name);
            checks++;
        }

        T As<T>(T controller, ClaimsPrincipal principal) where T : Controller
        {
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal }
            };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new EmptyTempDataProvider());
            return controller;
        }

        InventarioController Controller(ClaimsPrincipal principal)
            => As(new InventarioController(db, access, new InventoryMovementService(db), management), principal);

        var ownerIndex = await Controller(ownerPrincipal).Index(business.IdBarberia, branch.IdSucursal, default);
        Check(ownerIndex is ViewResult, "propietario consulta sucursal propia");
        var ownerModel = (InventarioIndexViewModel)((ViewResult)ownerIndex).Model!;
        Check(ownerModel.Productos.Single(p => p.IdProducto == stockedProduct.IdProducto).Stock == 7,
            "stock leído desde inventario existente");

        var managerIndex = await Controller(managerPrincipal).Index(business.IdBarberia, branch.IdSucursal, default);
        Check(managerIndex is ViewResult, "encargado vigente consulta su sucursal");
        var managerModel = (InventarioIndexViewModel)((ViewResult)managerIndex).Model!;
        Check(managerModel.Productos.Single(p => p.IdProducto == stockedProduct.IdProducto).Stock == 7,
            "encargado consulta stock real de su sucursal");
        Check(managerModel.Productos.Single(p => p.IdProducto == stockedProduct.IdProducto).Activo,
            "estado de producto se conserva en consulta");
        Check(await Controller(managerPrincipal).Index(business.IdBarberia, unassignedBranch.IdSucursal, default) is NotFoundResult,
            "encargado no consulta sucursal no asignada");
        Check(await Controller(managerPrincipal).Index(otherBusiness.IdBarberia, otherBranch.IdSucursal, default) is NotFoundResult,
            "encargado no consulta otra barbería");
        Check(await Controller(clientPrincipal).Index(business.IdBarberia, branch.IdSucursal, default) is ForbidResult,
            "cliente no accede al inventario");

        var createForm = new ProductoForm { Nombre = tag + "-created", Unidad = "frasco" };
        Check(await Controller(ownerPrincipal).Create(business.IdBarberia, createForm, default) is RedirectToActionResult,
            "propietario crea producto");
        var createdProduct = await db.Productos.AsNoTracking().SingleAsync(p =>
            p.IdBarberia == business.IdBarberia && p.Nombre == tag + "-created");
        Check(createdProduct.Activo && createdProduct.Unidad == "frasco", "creación conserva campos permitidos");

        var duplicateController = Controller(ownerPrincipal);
        var duplicateResult = await duplicateController.Create(business.IdBarberia,
            new ProductoForm { Nombre = stockedProduct.Nombre, Unidad = "unidad" }, default);
        Check(duplicateResult is ViewResult && duplicateController.ModelState.ErrorCount > 0,
            "nombre duplicado por barbería rechazado");

        var invalidController = Controller(ownerPrincipal);
        invalidController.ModelState.AddModelError(nameof(ProductoForm.Nombre), "Nombre inválido");
        Check(await invalidController.Create(business.IdBarberia,
            new ProductoForm { Nombre = tag + "-invalid", Unidad = "unidad" }, default) is ViewResult,
            "formulario inválido no se guarda");
        Check(!await db.Productos.AnyAsync(p => p.IdBarberia == business.IdBarberia && p.Nombre == tag + "-invalid"),
            "validación servidor evita persistencia inválida");

        var editedName = tag + "-edited";
        var editController = Controller(ownerPrincipal);
        var editResult = await editController.Edit(createdProduct.IdProducto,
            new ProductoForm { Nombre = editedName, Unidad = "tubo" }, default);
        Check(editResult is RedirectToActionResult, "propietario edita producto propio");
        var editedProduct = await db.Productos.AsNoTracking().SingleAsync(p => p.IdProducto == createdProduct.IdProducto);
        Check(editedProduct.Nombre == editedName && editedProduct.Unidad == "tubo", "edición guarda nombre y unidad");
        Check(editedProduct.Activo, "edición conserva estado activo");
        Check(await db.Inventario.AsNoTracking().AnyAsync(i =>
            i.IdSucursal == branch.IdSucursal && i.IdProducto == stockedProduct.IdProducto && i.Stock == 7),
            "edición de producto no altera existencia registrada");
        Check(await Controller(otherOwnerPrincipal).Edit(createdProduct.IdProducto,
            new ProductoForm { Nombre = tag + "-unauthorized", Unidad = "unidad" }, default) is NotFoundResult,
            "otro propietario no edita producto ajeno");

        var managerCreate = await Controller(managerPrincipal).Create(business.IdBarberia,
            new ProductoForm { Nombre = tag + "-manager-created", Unidad = "unidad" }, default);
        Check(managerCreate is RedirectToActionResult, "encargado con permiso crea producto de su barbería asignada");
        var managerProduct = await db.Productos.AsNoTracking().SingleAsync(p =>
            p.IdBarberia == business.IdBarberia && p.Nombre == tag + "-manager-created");
        Check(await Controller(managerPrincipal).Desactivar(managerProduct.IdProducto, default) is ViewResult,
            "desactivación requiere página de confirmación");
        Check(await Controller(managerPrincipal).ConfirmarDesactivacion(managerProduct.IdProducto, default) is RedirectToActionResult,
            "encargado confirma desactivación autorizada");
        var deactivated = await db.Productos.AsNoTracking().SingleAsync(p => p.IdProducto == managerProduct.IdProducto);
        Check(!deactivated.Activo, "desactivación es lógica y conserva el producto");

        var finalIndex = await Controller(ownerPrincipal).Index(business.IdBarberia, branch.IdSucursal, default);
        var finalModel = (InventarioIndexViewModel)((ViewResult)finalIndex).Model!;
        Check(finalModel.Productos.Single(p => p.IdProducto == managerProduct.IdProducto).Stock is null,
            "producto sin fila de inventario se muestra sin inventar cero");
        Check(finalModel.Productos.Single(p => p.IdProducto == stockedProduct.IdProducto).Stock == 7,
            "baja de otro producto no altera stock existente");
        Console.WriteLine($"CRUD de productos y permisos: {checks} comprobaciones aprobadas en {actualDatabase}; datos sintéticos conservados con prefijo {tag}.");
    }

    private static Usuario NewUser(string emailPrefix, string role)
    {
        var password = Guid.NewGuid().ToString("N") + "Aa1!";
        return new Usuario
        {
            Nombre = "Prueba",
            Apellido = emailPrefix,
            Correo = emailPrefix + "@example.test",
            Contrasena = BCrypt.Net.BCrypt.HashPassword(password, 4),
            Rol = role,
            Activo = true
        };
    }

    private static Sucursal NewBranch(int businessId, string name)
        => new()
        {
            IdBarberia = businessId,
            Nombre = name,
            Direccion = "Sucursal sintética",
            Ciudad = "La Paz",
            Activo = true
        };

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
