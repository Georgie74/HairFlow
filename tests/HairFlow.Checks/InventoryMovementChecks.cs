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

internal static class InventoryMovementChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Pruebas de movimientos detenidas: falta ConnectionStrings:HairFlowTests.");

        var target = new MySqlConnectionStringBuilder(connection);
        var live = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (!string.Equals(target.Database, "bddtproy_test", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(target.Database, live.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pruebas de movimientos rechazadas: el destino no es bddtproy_test separado.");

        await VerifyTestSchema(connection);

        var options = new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)))
            .Options;
        await using var db = new HairFlowContext(options);
        var tag = "hf-movement-" + Guid.NewGuid().ToString("N");
        Console.WriteLine($"Datos sintéticos de movimientos identificados por prefijo {tag}.");

        var owner = NewUser(tag + "-owner");
        var otherOwner = NewUser(tag + "-other");
        var manager = NewUser(tag + "-manager");
        var client = NewUser(tag + "-client");
        db.Usuarios.AddRange(owner, otherOwner, manager, client);
        await db.SaveChangesAsync();

        var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Nombre, r => r.IdRol);
        db.Usuarioroles.AddRange(
            new UsuarioRol { IdUsuario = owner.IdUsuario, IdRol = roles["propietario"] },
            new UsuarioRol { IdUsuario = otherOwner.IdUsuario, IdRol = roles["propietario"] },
            new UsuarioRol { IdUsuario = manager.IdUsuario, IdRol = roles["encargado"] },
            new UsuarioRol { IdUsuario = client.IdUsuario, IdRol = roles["cliente"] });
        await db.SaveChangesAsync();

        var barberia = new Barberia { IdPropietario = owner.IdUsuario, Nombre = tag, Activo = true };
        var otraBarberia = new Barberia { IdPropietario = otherOwner.IdUsuario, Nombre = tag + "-otra", Activo = true };
        db.Barberias.AddRange(barberia, otraBarberia);
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/La_Paz").DateTime);
        var branch = NewBranch(barberia.IdBarberia, tag + "-branch");
        var unassignedBranch = NewBranch(barberia.IdBarberia, tag + "-unassigned");
        var otherBranch = NewBranch(otraBarberia.IdBarberia, tag + "-other-branch");
        db.Sucursales.AddRange(branch, unassignedBranch, otherBranch);
        await db.SaveChangesAsync();
        db.Encargadossucursal.Add(new EncargadoSucursal
        {
            IdUsuario = manager.IdUsuario,
            IdSucursal = branch.IdSucursal,
            FechaInicio = today.AddDays(-1),
            Activo = true
        });

        var product = NewProduct(barberia.IdBarberia, tag + "-stocked");
        var firstEntryProduct = NewProduct(barberia.IdBarberia, tag + "-first-entry");
        var concurrentEntryProduct = NewProduct(barberia.IdBarberia, tag + "-parallel-entry");
        var otherProduct = NewProduct(otraBarberia.IdBarberia, tag + "-other");
        db.Productos.AddRange(product, firstEntryProduct, concurrentEntryProduct, otherProduct);
        await db.SaveChangesAsync();
        db.Inventario.Add(new Inventario
        {
            IdSucursal = branch.IdSucursal,
            IdProducto = product.IdProducto,
            Stock = 3,
            StockMinimo = 0
        });
        await db.SaveChangesAsync();

        var accounts = new AccountService(db, new PasswordVerifier());
        var ownerPrincipal = (await accounts.PrincipalAsync(owner, default))!;
        var managerPrincipal = (await accounts.PrincipalAsync(manager, default))!;
        var otherOwnerPrincipal = (await accounts.PrincipalAsync(otherOwner, default))!;
        var clientPrincipal = (await accounts.PrincipalAsync(client, default))!;
        var management = new ManagementAccess(db, TimeProvider.System);
        var access = new InventoryAccessService(db, management);
        var movementService = new InventoryMovementService(db);
        var checks = 0;

        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Movimientos de inventario: " + name);
            checks++;
        }

        InventarioController Controller(ClaimsPrincipal principal)
        {
            var controller = new InventarioController(db, access, movementService, management)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = principal }
                }
            };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new EmptyTempDataProvider());
            return controller;
        }

        var getForm = await Controller(managerPrincipal).RegistrarMovimiento(product.IdProducto, branch.IdSucursal, default);
        Check(getForm is ViewResult, "encargado vigente abre formulario de movimiento");

        var entryController = Controller(ownerPrincipal);
        var entry = await entryController.RegistrarMovimiento(product.IdProducto, branch.IdSucursal,
            new InventarioMovimientoForm { Tipo = "entrada", Cantidad = 4, Motivo = "Reposición" }, default);
        Check(entry is RedirectToActionResult, "propietario registra entrada");
        Check(await CurrentStock(db, branch.IdSucursal, product.IdProducto) == 7,
            "el trigger aplica la entrada al saldo");
        var entryRow = await db.Movimientosinventario.AsNoTracking()
            .SingleAsync(m => m.IdUsuario == owner.IdUsuario && m.IdInventario == db.Inventario
                .Where(i => i.IdSucursal == branch.IdSucursal && i.IdProducto == product.IdProducto)
                .Select(i => i.IdInventario).Single());
        Check(entryRow.Tipo == "entrada" && entryRow.Cantidad == 4 && entryRow.Motivo == "Reposición",
            "movimiento conserva tipo, cantidad y motivo");
        Check(await db.Auditoria.AsNoTracking().AnyAsync(a =>
            a.Tabla == "movimientosInventario" && a.Accion == "entrada" &&
            a.Detalle == "Movimiento " + entryRow.IdMovimiento && a.IdUsuario == owner.IdUsuario),
            "el trigger registra auditoría del actor");

        var missingStockExit = await Controller(managerPrincipal).RegistrarMovimiento(firstEntryProduct.IdProducto, branch.IdSucursal,
            new InventarioMovimientoForm { Tipo = "salida", Cantidad = 1 }, default);
        Check(missingStockExit is ViewResult && !await db.Inventario.AnyAsync(i =>
            i.IdSucursal == branch.IdSucursal && i.IdProducto == firstEntryProduct.IdProducto),
            "salida sin existencias no deja una fila inicial");

        var initialEntry = await Controller(managerPrincipal).RegistrarMovimiento(firstEntryProduct.IdProducto, branch.IdSucursal,
            new InventarioMovimientoForm { Tipo = "entrada", Cantidad = 6 }, default);
        Check(initialEntry is RedirectToActionResult, "primera entrada crea el registro de inventario");
        var initialStock = await db.Inventario.AsNoTracking().SingleAsync(i =>
            i.IdSucursal == branch.IdSucursal && i.IdProducto == firstEntryProduct.IdProducto);
        Check(initialStock.Stock == 6 && initialStock.StockMinimo == 0,
            "primera entrada inicializa cero y el trigger aplica el saldo");

        var exit = await Controller(managerPrincipal).RegistrarMovimiento(product.IdProducto, branch.IdSucursal,
            new InventarioMovimientoForm { Tipo = "salida", Cantidad = 2 }, default);
        Check(exit is RedirectToActionResult && await CurrentStock(db, branch.IdSucursal, product.IdProducto) == 5,
            "encargado registra salida y el trigger descuenta saldo");

        var countBeforeRejectedExit = await MovementCount(db, branch.IdSucursal, product.IdProducto);
        var rejectedExit = await Controller(ownerPrincipal).RegistrarMovimiento(product.IdProducto, branch.IdSucursal,
            new InventarioMovimientoForm { Tipo = "salida", Cantidad = 6 }, default);
        Check(rejectedExit is ViewResult, "salida superior al stock se rechaza");
        Check(await CurrentStock(db, branch.IdSucursal, product.IdProducto) == 5 &&
              await MovementCount(db, branch.IdSucursal, product.IdProducto) == countBeforeRejectedExit,
            "salida rechazada no altera stock ni historial");

        var invalidController = Controller(ownerPrincipal);
        invalidController.ModelState.AddModelError(nameof(InventarioMovimientoForm.Cantidad), "Cantidad inválida");
        Check(await invalidController.RegistrarMovimiento(product.IdProducto, branch.IdSucursal,
            new InventarioMovimientoForm { Tipo = "entrada", Cantidad = 0 }, default) is ViewResult,
            "validación de servidor impide cantidad inválida");
        Check(await CurrentStock(db, branch.IdSucursal, product.IdProducto) == 5,
            "formulario inválido no escribe");
        var invalidQuantity = await movementService.RegisterAsync(
            branch.IdSucursal, product.IdProducto, "entrada", 0, null, owner.IdUsuario, default);
        var invalidType = await movementService.RegisterAsync(
            branch.IdSucursal, product.IdProducto, "ajuste", 1, null, owner.IdUsuario, default);
        Check(!invalidQuantity.Succeeded && !invalidType.Succeeded &&
              await CurrentStock(db, branch.IdSucursal, product.IdProducto) == 5,
            "el servicio rechaza cantidades no positivas y tipos no permitidos");

        Check(await Controller(managerPrincipal).RegistrarMovimiento(product.IdProducto, unassignedBranch.IdSucursal, default) is NotFoundResult,
            "encargado no abre movimiento de sucursal no asignada");
        Check(await Controller(otherOwnerPrincipal).RegistrarMovimiento(product.IdProducto, branch.IdSucursal, default) is NotFoundResult,
            "otro propietario no abre movimiento ajeno");
        Check(await Controller(clientPrincipal).RegistrarMovimiento(product.IdProducto, branch.IdSucursal, default) is ForbidResult,
            "cliente no registra movimientos");
        Check(await Controller(ownerPrincipal).RegistrarMovimiento(otherProduct.IdProducto, branch.IdSucursal, default) is NotFoundResult,
            "producto de otra barbería no se mueve en esta sucursal");

        var historyResult = await Controller(managerPrincipal).Movimientos(branch.IdSucursal, 1, product.IdProducto, default);
        Check(historyResult is ViewResult, "encargado consulta historial de su sucursal");
        var history = (InventarioMovimientosViewModel)((ViewResult)historyResult).Model!;
        Check(history.Movimientos.Count == 2 &&
              history.Movimientos.Select(m => m.Tipo).SequenceEqual(["salida", "entrada"]),
            "historial real filtra producto y ordena por fecha");
        Check(history.Movimientos.Any(m => m.Usuario == owner.Nombre + " " + owner.Apellido) &&
              history.Movimientos.Any(m => m.Usuario == manager.Nombre + " " + manager.Apellido),
            "historial muestra los actores reales de cada movimiento");

        var parallelEntries = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            RegisterWithNewContext(options, branch.IdSucursal, concurrentEntryProduct.IdProducto, "entrada", 1, manager.IdUsuario)));
        Check(parallelEntries.Count(r => r.Succeeded) == 6, "entradas simultáneas iniciales se serializan");
        Check(await CurrentStock(db, branch.IdSucursal, concurrentEntryProduct.IdProducto) == 6 &&
              await MovementCount(db, branch.IdSucursal, concurrentEntryProduct.IdProducto) == 6,
            "primera fila concurrente queda con saldo y movimientos exactos");

        var parallelExits = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            RegisterWithNewContext(options, branch.IdSucursal, product.IdProducto, "salida", 1, manager.IdUsuario)));
        Check(parallelExits.Count(r => r.Succeeded) == 5,
            "salidas simultáneas solo aceptan el stock disponible");
        Check(await CurrentStock(db, branch.IdSucursal, product.IdProducto) == 0 &&
              await MovementCount(db, branch.IdSucursal, product.IdProducto) == countBeforeRejectedExit + 5,
            "salidas concurrentes no sobregiran ni pierden movimientos");

        Console.WriteLine($"Movimientos, historial, permisos y concurrencia: {checks} comprobaciones aprobadas en bddtproy_test; datos sintéticos conservados con prefijo {tag}.");
    }

    private static async Task VerifyTestSchema(string connection)
    {
        await using var probe = new MySqlConnection(connection);
        await probe.OpenAsync();
        await using var command = probe.CreateCommand();
        command.CommandText = "SELECT DATABASE()";
        var database = Convert.ToString(await command.ExecuteScalarAsync()) ?? "";
        if (!string.Equals(database, "bddtproy_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pruebas de movimientos detenidas: DATABASE() no coincide exactamente con bddtproy_test.");

        command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE'";
        if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 32)
            throw new InvalidOperationException("Pruebas de movimientos detenidas: el esquema de prueba no contiene exactamente 32 tablas.");

        command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name IN ('inventario','movimientosinventario') AND engine='InnoDB'";
        if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 2)
            throw new InvalidOperationException("Pruebas de movimientos detenidas: las tablas de inventario no usan InnoDB.");

        command.CommandText = "SELECT trigger_name, action_statement FROM information_schema.triggers WHERE trigger_schema=DATABASE() AND event_object_table='movimientosinventario'";
        var definitions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                definitions[reader.GetString(0)] = reader.GetString(1);
        }

        var before = Normalize(definitions.GetValueOrDefault("movimientoAntesInsertar"));
        var after = Normalize(definitions.GetValueOrDefault("movimientoDespuesInsertar"));
        if (!before.Contains("unidades<new.cantidad", StringComparison.Ordinal) ||
            !before.Contains("stockinsuficiente", StringComparison.Ordinal) ||
            !after.Contains("stock=stock+new.cantidad", StringComparison.Ordinal) ||
            !after.Contains("stock=stock-new.cantidad", StringComparison.Ordinal) ||
            !after.Contains("insertintoauditoria", StringComparison.Ordinal))
            throw new InvalidOperationException("Pruebas de movimientos detenidas: los triggers existentes no cumplen el contrato esperado.");

        command.CommandText = "SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'";
        if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0)
            throw new InvalidOperationException("Pruebas de movimientos detenidas: la base contiene usuarios fuera del dominio sintético.");

        Console.WriteLine($"Conexión de prueba verificada por DATABASE(): {database}; 32 tablas InnoDB y triggers de inventario confirmados.");
    }

    private static string Normalize(string? value)
        => new string((value ?? "").Where(c => !char.IsWhiteSpace(c) && c != '`').Select(char.ToLowerInvariant).ToArray());

    private static async Task<InventoryMovementResult> RegisterWithNewContext(
        DbContextOptions<HairFlowContext> options,
        int branchId,
        int productId,
        string type,
        int quantity,
        int userId)
    {
        await using var context = new HairFlowContext(options);
        return await new InventoryMovementService(context)
            .RegisterAsync(branchId, productId, type, quantity, null, userId, default);
    }

    private static async Task<int> CurrentStock(HairFlowContext db, int branchId, int productId)
        => await db.Inventario.AsNoTracking()
            .Where(i => i.IdSucursal == branchId && i.IdProducto == productId)
            .Select(i => i.Stock)
            .SingleAsync();

    private static Task<int> MovementCount(HairFlowContext db, int branchId, int productId)
        => db.Movimientosinventario.AsNoTracking().CountAsync(m =>
            db.Inventario.Any(i => i.IdInventario == m.IdInventario &&
                                   i.IdSucursal == branchId && i.IdProducto == productId));

    private static Usuario NewUser(string emailPrefix)
    {
        var password = Guid.NewGuid().ToString("N") + "Aa1!";
        return new Usuario
        {
            Nombre = "Prueba",
            Apellido = emailPrefix,
            Correo = emailPrefix + "@example.test",
            Contrasena = BCrypt.Net.BCrypt.HashPassword(password, 4),
            Rol = "cliente",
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

    private static Producto NewProduct(int businessId, string name)
        => new() { IdBarberia = businessId, Nombre = name, Unidad = "unidad", Activo = true };

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
