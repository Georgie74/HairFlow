using HairFlow.Data;
using HairFlow.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class DefensePreparation
{
    public static void Hash()
    {
        // Credencial PUBLICA exclusivamente para el conjunto ficticio de defensa.
        var hash = BCrypt.Net.BCrypt.HashPassword("HairFlow-Demo-2026!", 12);
        if (!BCrypt.Net.BCrypt.Verify("HairFlow-Demo-2026!", hash)) throw new Exception("Hash inválido");
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "hairflow-defense-synthetic-hash.txt"), hash);
        Console.WriteLine("bcrypt sintético generado y verificado offline; ninguna conexión.");
    }
    public static async Task ReadOnlyAsync(IConfiguration config)
    {
        var cs = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new Exception("Sin conexión"));
        if (cs.Database != "bddtproy") throw new Exception("Destino normal inesperado");
        await using var db = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(cs.ConnectionString, new MariaDbServerVersion(new Version(10,4,32))).Options);
        if (await db.Database.SqlQueryRaw<string>("SELECT DATABASE() AS Value").SingleAsync() != "bddtproy") throw new Exception("Destino incorrecto");
        var schema = new LogicalDeletionSchema(db);
        if (await schema.ReadyAsync(default)) throw new Exception("Esquema inesperadamente migrado");
        _ = await schema.VisibleRatings().AsNoTracking().CountAsync();
        _ = await schema.VisibleEmployeeRatings().AsNoTracking().CountAsync();
        var availability = new AvailabilityService(db, TimeProvider.System);
        var checkedRows = 0;
        foreach (var c in await db.Citas.AsNoTracking().ToListAsync())
        {
            var branch = await db.Sucursalservicios.Where(x=>x.IdSucursalServicio==c.IdSucursalServicio).Select(x=>x.IdSucursal).SingleAsync();
            _ = await availability.CalendarCoversAsync(c, branch, default);
            checkedRows++;
        }
        Console.WriteLine($"Solo lectura DATABASE()=bddtproy; esquema sin ocho columnas nuevas; lecturas de calificaciones y disponibilidad para {checkedRows} citas correctas. Sin SaveChanges ni SQL de escritura.");
    }
}
