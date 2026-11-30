using System.Data;
using HairFlow.Data;
using HairFlow.Models;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace HairFlow.Services;

public sealed class InventoryMovementService(HairFlowContext db)
{
    public async Task<InventoryMovementResult> RegisterAsync(
        int branchId,
        int productId,
        string type,
        int quantity,
        string? reason,
        int userId,
        CancellationToken ct)
    {
        if (branchId <= 0 || productId <= 0 || userId <= 0 ||
            type is not ("entrada" or "salida") || quantity <= 0 ||
            reason?.Trim().Length > 150)
            return new(null, "Los datos del movimiento no son válidos.");

        const int maxAttempts = 5;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                // Lock availability with the operation, so a concurrent deactivation cannot be bypassed.
                var available = await db.Productos.FromSqlInterpolated($"SELECT p.* FROM productos p JOIN sucursales s ON s.idBarberia=p.idBarberia JOIN barberias b ON b.idBarberia=s.idBarberia WHERE p.idProducto={productId} AND s.idSucursal={branchId} AND p.activo=1 AND s.activo=1 AND b.activo=1 FOR UPDATE")
                    .AsNoTracking().ToListAsync(ct);
                if (available.Count != 1)
                    return new(null, "El producto, la sucursal o la barbería están inactivos o no corresponden entre sí.");
                var stock = await LockStockAsync(branchId, productId, ct);
                if (stock is null)
                {
                    await db.Database.ExecuteSqlInterpolatedAsync(
                        $"INSERT IGNORE INTO inventario (idSucursal, idProducto, stock, stockMinimo) VALUES ({branchId}, {productId}, 0, 0)",
                        ct);
                    stock = await LockStockAsync(branchId, productId, ct);
                }

                if (stock is null)
                {
                    await transaction.RollbackAsync(ct);
                    return new(null, "No se pudo preparar el registro de existencias para esta sucursal.");
                }

                if (type == "salida" && stock.Stock < quantity)
                {
                    await transaction.RollbackAsync(ct);
                    return new(null, "La cantidad supera las existencias disponibles.");
                }

                if (type == "entrada" && stock.Stock > int.MaxValue - quantity)
                {
                    await transaction.RollbackAsync(ct);
                    return new(null, "La cantidad supera el límite de existencias permitido.");
                }

                var movement = new MovimientoInventario
                {
                    IdInventario = stock.IdInventario,
                    Tipo = type,
                    Cantidad = quantity,
                    Motivo = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
                    IdUsuario = userId
                };
                db.Movimientosinventario.Add(movement);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return new(movement.IdMovimiento, null);
            }
            catch (Exception ex) when (FindMySqlException(ex) is { Number: 1213 or 1205 })
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                if (attempt + 1 == maxAttempts)
                    return new(null, "Otra operación de inventario se está completando. Actualiza la pantalla e inténtalo de nuevo.");

                await Task.Delay(TimeSpan.FromMilliseconds(25 * (attempt + 1)), ct);
            }
            catch (Exception ex) when (FindMySqlException(ex) is { Number: 1644 })
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                var mysql = FindMySqlException(ex)!;
                if (!mysql.Message.Contains("Stock insuficiente", StringComparison.OrdinalIgnoreCase))
                    throw;
                return new(null, "Las existencias cambiaron durante la operación. Actualiza la pantalla e inténtalo de nuevo.");
            }
        }

        return new(null, "No se pudo completar el movimiento.");
    }

    private Task<Inventario?> LockStockAsync(int branchId, int productId, CancellationToken ct)
        => db.Inventario
            .FromSqlInterpolated($"SELECT * FROM inventario WHERE idSucursal={branchId} AND idProducto={productId} FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(ct);

    private static MySqlException? FindMySqlException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is MySqlException mysql) return mysql;
        }

        return null;
    }
}

public sealed record InventoryMovementResult(int? MovementId, string? Error)
{
    public bool Succeeded => MovementId.HasValue;
}
