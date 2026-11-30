using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HairFlow.Data;
using HairFlow.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

// Operador explícito de ensayo. Nunca llamado por la aplicación ni por las suites generales.
internal static class BajasMigrationChecks
{
    const string Target = "hairflow_bajas_test_20261123", Restore = "hairflow_bajas_restore_20261123";
    static readonly string[] TablesWithState = ["empleadohabilidades", "favoritos", "horarioempleado", "horariossucursal", "descansosempleado", "turnosespeciales", "calificaciones", "calificacionesempleado"];
    static string Field(string table) => table.StartsWith("calificaciones") ? "visible" : "activo";
    static readonly List<string> Passed = [];
    static void Check(bool condition, string name) { if (!condition) throw new InvalidOperationException(name); Passed.Add(name); Console.WriteLine("OK: " + name); }
    static async Task<int> Execute(MySqlConnection db, string sql, MySqlTransaction? tx = null)
    { await using var cmd = new MySqlCommand(sql, db, tx); return await cmd.ExecuteNonQueryAsync(); }
    static async Task<string> Scalar(MySqlConnection db, string sql, MySqlTransaction? tx = null)
    { await using var cmd = new MySqlCommand(sql, db, tx); return Convert.ToString(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture) ?? ""; }
    static async Task<string> Rows(MySqlConnection db, string sql, MySqlTransaction? tx = null)
    {
        await using var cmd = new MySqlCommand(sql, db, tx); await using var r = await cmd.ExecuteReaderAsync();
        var result = new List<string>();
        while (await r.ReadAsync()) result.Add(JsonSerializer.Serialize(Enumerable.Range(0, r.FieldCount)
            .Select(i => r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture)).ToArray()));
        return string.Join('\n', result);
    }
    static async Task Guard(MySqlConnection db, string expected)
    {
        if (expected is not Target and not Restore || await Scalar(db, "SELECT DATABASE()") != expected)
            throw new InvalidOperationException("Destino aislado rechazado.");
    }
    // Los archivos revisados usan una instrucción por delimitador al final de línea.
    internal static IEnumerable<string> Statements(string script)
    {
        string delimiter = ";"; var buffer = new StringBuilder();
        foreach (var raw in script.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("--")) continue;
            if (line.Length == 0) { if (buffer.Length != 0) buffer.AppendLine(); continue; }
            if (line.StartsWith("DELIMITER ", StringComparison.OrdinalIgnoreCase))
            {
                if (buffer.Length != 0) throw new InvalidOperationException("Delimitador inesperado.");
                delimiter = line[10..].Trim(); continue;
            }
            buffer.AppendLine(raw);
            if (!line.EndsWith(delimiter, StringComparison.Ordinal)) continue;
            var command = buffer.ToString().Trim();
            yield return command[..^delimiter.Length]; buffer.Clear();
        }
        if (buffer.ToString().Trim().Length != 0) throw new InvalidOperationException("SQL incompleto.");
    }
    static async Task Script(MySqlConnection db, string path)
    {
        await Guard(db, Target);
        foreach (var sql in Statements(await File.ReadAllTextAsync(path))) await Execute(db, sql);
    }
    static string MetaSql(string kind) => kind switch
    {
        "columns" => "SELECT TABLE_NAME,COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE,COLUMN_DEFAULT,EXTRA,CHARACTER_SET_NAME,COLLATION_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME,ORDINAL_POSITION",
        "indexes" => "SELECT TABLE_NAME,INDEX_NAME,NON_UNIQUE,SEQ_IN_INDEX,COLUMN_NAME,SUB_PART FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME,INDEX_NAME,SEQ_IN_INDEX",
        "fk" => "SELECT TABLE_NAME,CONSTRAINT_NAME,REFERENCED_TABLE_NAME,UPDATE_RULE,DELETE_RULE FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() ORDER BY TABLE_NAME,CONSTRAINT_NAME",
        "triggers" => "SELECT TRIGGER_NAME,EVENT_MANIPULATION,EVENT_OBJECT_TABLE,ACTION_TIMING,ACTION_STATEMENT,SQL_MODE,CHARACTER_SET_CLIENT,COLLATION_CONNECTION FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME",
        _ => throw new InvalidOperationException()
    };
    static string NormalizeBodyRows(string value) => Regex.Replace(value, @"(\\n)(?:[ \t]*\\n)+", "$1");
    static async Task Reject(MySqlConnection db, string sql, int number, string name, MySqlTransaction? tx = null)
    {
        try { await Execute(db, sql, tx); }
        catch (MySqlException e) when (e.Number == number) { Passed.Add(name); return; }
        throw new InvalidOperationException("No se rechazó: " + name);
    }
    public static async Task InspectAsync(IConfiguration config)
    {
        var cs = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new InvalidOperationException());
        if(cs.Database != "bddtproy") throw new InvalidOperationException();
        await using var real = new MySqlConnection(cs.ConnectionString); await real.OpenAsync();
        cs.Database=Target;
        await using var test = new MySqlConnection(cs.ConnectionString); await test.OpenAsync(); await Guard(test,Target);
        var names = (await Scalar(real,"SELECT GROUP_CONCAT(TRIGGER_NAME ORDER BY TRIGGER_NAME) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE()")).Split(',');
        foreach(var name in names)
        {
            var query=$"SELECT REPLACE(ACTION_STATEMENT,CHAR(13),'') FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() AND TRIGGER_NAME='{name}'";
            var a=await Scalar(real,query); var b=await Scalar(test,query);
            if(a==b) continue;
            int index=Enumerable.Range(0,Math.Min(a.Length,b.Length)).FirstOrDefault(i=>a[i]!=b[i],Math.Min(a.Length,b.Length));
            Console.WriteLine(name+" lengths="+a.Length+"/"+b.Length+" at="+index);
            Console.WriteLine(JsonSerializer.Serialize(a.Substring(Math.Max(0,index-30),Math.Min(150,a.Length-Math.Max(0,index-30)))));
            Console.WriteLine(JsonSerializer.Serialize(b.Substring(Math.Max(0,index-30),Math.Min(150,b.Length-Math.Max(0,index-30)))));
        }
    }
    public static async Task RunAsync(IConfiguration config, string[] args)
    {
        if (!args.Contains("--authorized-isolated")) throw new InvalidOperationException("Falta autorización explícita del ensayo.");
        var root = Directory.GetCurrentDirectory();
        var source = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new InvalidOperationException("Sin conexión normal."));
        if (source.Database != "bddtproy") throw new InvalidOperationException("Conexión normal inesperada.");
        await using var real = new MySqlConnection(source.ConnectionString); await real.OpenAsync();
        Check(await Scalar(real, "SELECT DATABASE()") == "bddtproy", "Conexión real solo para metadatos");
        bool resume = args.Contains("--continue-verified-import");
        bool seeded = args.Contains("--continue-seeded-fixture");
        if(seeded && !resume) throw new InvalidOperationException("Continuación de fixture requiere etapa de importación verificada.");
        var existing = await Scalar(real, $"SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME IN ('{Target}','{Restore}')");
        Check(existing == (resume ? "2" : "0"), resume ? "Continuación explícita del ensayo creado en esta sesión" : "Ambos destinos inexistentes");
        Check((await Scalar(real, "SELECT VERSION()")).StartsWith("10.4.32"), "MariaDB 10.4.32");
        var baselineColumns = await Rows(real, MetaSql("columns"));
        var baselineIndexes = await Rows(real, MetaSql("indexes"));
        var baselineFk = await Rows(real, MetaSql("fk"));
        var baselineBodies = NormalizeBodyRows(await Rows(real, "SELECT TRIGGER_NAME,REPLACE(ACTION_STATEMENT,CHAR(13),'') FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME"));
        var sanitized = Path.Combine(root, "docs/hairflow-tests-estructura.sql");
        var import = Statements(await File.ReadAllTextAsync(sanitized)).ToArray();
        Check(import.All(s => Regex.IsMatch(s, @"\A(?:CREATE TABLE |ALTER TABLE |CREATE TRIGGER |SET NAMES |INSERT INTO `(roles|permisos|rolpermisos)`)", RegexOptions.IgnoreCase)), "Importación permite solo esquema y catálogos técnicos");
        Check(!Regex.IsMatch(string.Join('\n', import), @"\b(USE|DROP|TRUNCATE|DELETE|DEFINER)\b|`bddtproy`", RegexOptions.IgnoreCase), "Importación sin selección de base, borrados ni definer externo");
        // La conexión administrativa sin base solo crea los DOS nombres autorizados, tras el preflight.
        source.Database = ""; source.AllowUserVariables = true;
        if (!resume) await using (var admin = new MySqlConnection(source.ConnectionString))
        {
            await admin.OpenAsync();
            await Execute(admin, $"CREATE DATABASE `{Target}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
            await Execute(admin, $"CREATE DATABASE `{Restore}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }
        source.Database = Target; source.AllowUserVariables = true; source.UseAffectedRows = false;
        await using var db = new MySqlConnection(source.ConnectionString); await db.OpenAsync(); await Guard(db, Target);
        await Execute(db, "SET default_storage_engine=InnoDB");
        if (!resume) foreach (var sql in import) await Execute(db, sql);
        else
        {
            // Nunca retomar datos ajenos: solo el esquema sin fixtures del intento interrumpido.
            var names=(await Scalar(db,"SELECT GROUP_CONCAT(TABLE_NAME ORDER BY TABLE_NAME) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE'")).Split(',');
            string[] seededOne = ["usuarios","barberias","sucursales","empleados","servicios","sucursalservicios","habilidades","empleadohabilidades","favoritos","horariossucursal","horarioempleado","descansosempleado","turnosespeciales","calificaciones","calificacionesempleado"];
            foreach(var table in names.Where(t=>t is not "roles" and not "permisos" and not "rolpermisos"))
            {
                int expected=seeded ? (seededOne.Contains(table) ? 1 : table is "citas" or "historialestadoscita" ? 2 : 0) : 0;
                Check(await Scalar(db,$"SELECT COUNT(*) FROM `{table}`")==expected.ToString(),"Continuación con conteo controlado: "+table);
            }
            if(seeded) Check(await Scalar(db,"SELECT COUNT(*) FROM usuarios WHERE idUsuario=1 AND correo='bajas-sintetico@example.invalid' AND nombre='Ensayo' AND apellido='Bajas'")=="1","Cuenta sintética propia del ensayo");
            Check(await Scalar(real,$"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='{Restore}'")=="0","Restauración aún vacía");
        }
        Check(await Rows(db, MetaSql("columns")) == baselineColumns, "Columnas importadas iguales a producción");
        Check(await Rows(db, MetaSql("indexes")) == baselineIndexes, "Índices importados iguales a producción");
        Check(await Rows(db, MetaSql("fk")) == baselineFk, "43 FKs importadas iguales a producción");
        Check(NormalizeBodyRows(await Rows(db, "SELECT TRIGGER_NAME,REPLACE(ACTION_STATEMENT,CHAR(13),'') FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME")) == baselineBodies, "10 cuerpos de triggers iguales a producción");
        var originalTriggers = await Rows(db, MetaSql("triggers"));
        var originalDefiners = await Rows(db, "SELECT TRIGGER_NAME,DEFINER FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME");
        if(!seeded) await Seed(db);
        var originalRows = await AllData(db);
        var up = Path.Combine(root, "docs/migraciones/2026-11-23-bajas-propuesta.sql");
        var down = Path.Combine(root, "docs/migraciones/2026-11-23-bajas-reversion-propuesta.sql");
        await Reject(db, Statements(await File.ReadAllTextAsync(up)).First(), 1644, "Sin autorización no cambia esquema");
        await Execute(db, $"SET @HairFlowDestino='{Target}', @HairFlowAutorizarBajas=1");
        await Script(db, up);
        Check(await Rows(db, MetaSql("indexes")) == baselineIndexes && await Rows(db, MetaSql("fk")) == baselineFk, "Migración conserva índices únicos y FKs");
        Check(await Rows(db, "SELECT TRIGGER_NAME,DEFINER FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME") == originalDefiners, "Definers preservados en ensayo");
        foreach (var t in TablesWithState)
            Check(await Scalar(db, $"SELECT COUNT(*) FROM `{t}` WHERE `{Field(t)}`<>1") == "0", "Valor inicial 1: " + t);
        Check(await AllData(db, excludeStates: true) == originalRows, "Datos y precios previos intactos tras migración");
        await Reject(db, Statements(await File.ReadAllTextAsync(up)).First(), 1644, "Repetición de migración rechazada");
        await Reject(db, Statements(await File.ReadAllTextAsync(down)).First(), 1644, "Reversión sin declaración de no uso rechazada");
        // Reversión antes de todo uso de bajas, con filas sintéticas preexistentes preservadas.
        await Execute(db, "SET @HairFlowSinUsoConfirmado=1"); await Script(db, down);
        Check(await Rows(db, MetaSql("columns")) == baselineColumns, "Reversión restaura columnas originales");
        Check(await Rows(db, MetaSql("triggers")) == originalTriggers, "Reversión restaura cuerpos y contexto de triggers");
        Check(await AllData(db) == originalRows, "Reversión preserva todas las filas sintéticas");
        await Script(db, up);
        foreach (var t in TablesWithState)
            await Reject(db, $"UPDATE `{t}` SET `{Field(t)}`=2", 4025, "CHECK 0/1: " + t);
        await TriggerCases(db);
        // Estado persistido de prueba para comprobar que restaurar NO reactiva registros.
        await Execute(db, "UPDATE favoritos SET activo=0 WHERE idFavorito=1");
        await Execute(db, "UPDATE calificaciones SET visible=0 WHERE idCalificacion=1");
        await Reject(db, Statements(await File.ReadAllTextAsync(down)).First(), 1644, "Reversión con bajas bloqueada");
        await Reject(db, "INSERT INTO favoritos(idUsuario,idBarberia) VALUES(1,1)", 1062, "Favorito inactivo mantiene unicidad");
        await Reject(db, "INSERT INTO empleadohabilidades(idEmpleado,idHabilidad) VALUES(1,1)", 1062, "Habilidad mantiene unicidad");
        await Reject(db, "INSERT INTO horariossucursal(idSucursal,diaSemana,horaApertura,horaCierre) VALUES(1,1,'08:00','21:00')", 1062, "Horario de sucursal mantiene unicidad");
        await CheckMigratedAvailability(db);
        await RestoreDump(source, db, root);
        Check(await Rows(real, MetaSql("columns")) == baselineColumns && await Rows(real, MetaSql("indexes")) == baselineIndexes && await Rows(real, MetaSql("fk")) == baselineFk, "Metadatos reales intactos al finalizar");
        await File.WriteAllTextAsync(Path.Combine(root, "docs/resultado-ensayo-bajas-2026-11-23.json"), JsonSerializer.Serialize(new
        {
            Database = Target, RestoredDatabase = Restore, Checks = Passed.Count, Passed,
            ProductionWrites = false, PersonalDataCopied = false, PhysicalDeletes = false,
            FullProductionBackupRestoreTested = false,
            Pending = new[] { "Integrar estados con EF/AvailabilityService/controladores", "Bloqueos de bajas de agenda y concurrencia", "Restauración completa de respaldo real no ensayada: prohibido copiar datos personales a pruebas" }
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Ensayo de bajas: {Passed.Count} comprobaciones aprobadas; migración, reversión previa al uso y restauración sintética verificadas. Producción sin escrituras. Integración funcional pendiente.");
    }
    static async Task Seed(MySqlConnection db)
    {
        await Guard(db, Target);
        // Hash sintético irreversible sin contraseña reutilizada ni entregada.
        string hash = BCrypt.Net.BCrypt.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        await using (var cmd = new MySqlCommand("INSERT INTO usuarios(idUsuario,nombre,apellido,correo,contrasena,rol,activo) VALUES(1,'Ensayo','Bajas','bajas-sintetico@example.invalid',@hash,'cliente',1)", db))
        { cmd.Parameters.AddWithValue("@hash", hash); await cmd.ExecuteNonQueryAsync(); }
        string[] inserts = [
            "INSERT INTO barberias(idBarberia,idPropietario,nombre,activo) VALUES(1,1,'Ensayo de bajas',1)",
            "INSERT INTO sucursales(idSucursal,idBarberia,nombre,direccion,ciudad,activo) VALUES(1,1,'Sucursal sintética','Dirección sintética','Pruebas',1)",
            "INSERT INTO empleados(idEmpleado,idSucursal,nombre,apellido,activo,idUsuario) VALUES(1,1,'Empleado','Sintético',1,1)",
            "INSERT INTO servicios(idServicio,idBarberia,nombre,activo) VALUES(1,1,'Servicio sintético',1)",
            "INSERT INTO sucursalservicios(idSucursalServicio,idSucursal,idServicio,precio,duracionMinutos,activo) VALUES(1,1,1,50,30,1)",
            "INSERT INTO habilidades(idHabilidad,nombre) VALUES(1,'Habilidad sintética')",
            "INSERT INTO empleadohabilidades(idEmpleadoHabilidad,idEmpleado,idHabilidad) VALUES(1,1,1)",
            "INSERT INTO favoritos(idFavorito,idUsuario,idBarberia) VALUES(1,1,1)",
            "INSERT INTO horariossucursal(idHorario,idSucursal,diaSemana,horaApertura,horaCierre) VALUES(1,1,1,'08:00','21:00')",
            "INSERT INTO horarioempleado(idHorarioEmpleado,idEmpleado,diaSemana,horaInicio,horaFin) VALUES(1,1,1,'08:00','18:00')",
            "INSERT INTO descansosempleado(idDescanso,idEmpleado,fecha,horaInicio,horaFin) VALUES(1,1,'2030-01-07','12:00','13:00')",
            "INSERT INTO turnosespeciales(idTurnoEspecial,idEmpleado,fecha,horaInicio,horaFin) VALUES(1,1,'2030-01-07','19:00','20:00')",
            "INSERT INTO citas(idCita,idUsuario,idSucursalServicio,idEmpleado,fecha,horaInicio,horaFin,precioReservado,estado) VALUES(1,1,1,1,'2020-01-06','08:00','08:30',37.50,'completada')",
            "INSERT INTO citas(idCita,idUsuario,idSucursalServicio,idEmpleado,fecha,horaInicio,horaFin,precioReservado,estado) VALUES(2,1,1,1,'2030-01-07','10:00','10:30',50,'pendiente')",
            "INSERT INTO calificaciones(idCalificacion,idCita,puntuacion,comentario) VALUES(1,1,5,'Comentario sintético')",
            "INSERT INTO calificacionesempleado(idCalificacionEmpleado,idCita,puntuacion,comentario) VALUES(1,1,5,'Comentario sintético')"
        ];
        foreach (var sql in inserts) await Execute(db, sql);
    }
    static string Booking(string time) => $"INSERT INTO citas(idUsuario,idSucursalServicio,idEmpleado,fecha,horaInicio,horaFin,precioReservado,estado) VALUES(1,1,1,'2030-01-07','{time}',ADDTIME('{time}','00:30:00'),50,'pendiente')";
    static async Task TriggerCases(MySqlConnection db)
    {
        foreach (var table in new[] { "horariossucursal", "horarioempleado" })
        {
            await using var tx = await db.BeginTransactionAsync();
            await Execute(db, $"UPDATE `{table}` SET activo=0", tx);
            await Reject(db, Booking("09:00"), 1644, "INSERT rechaza calendario inactivo: " + table, tx);
            await Reject(db, "UPDATE citas SET estado='confirmada' WHERE idCita=2", 1644, "Confirmación revalida calendario: " + table, tx);
            await Execute(db, $"UPDATE `{table}` SET activo=1", tx);
            Check(await Execute(db, Booking("09:00"), tx) == 1, "Reactivación calendario válida: " + table);
            await tx.RollbackAsync();
        }
        foreach (var table in new[] { "barberias", "sucursales", "servicios", "sucursalservicios", "empleados" })
        {
            await using var tx = await db.BeginTransactionAsync();
            await Execute(db, $"UPDATE `{table}` SET activo=0", tx);
            await Reject(db, Booking("09:00"), 1644, "INSERT rechaza recurso inactivo: " + table, tx);
            await Reject(db, "UPDATE citas SET estado='confirmada' WHERE idCita=2", 1644, "Confirmación rechaza recurso inactivo: " + table, tx);
            await tx.RollbackAsync();
        }
        await using (var tx = await db.BeginTransactionAsync())
        {
            await Reject(db, Booking("12:00"), 1644, "Descanso activo bloquea", tx);
            await Execute(db, "UPDATE descansosempleado SET activo=0", tx);
            Check(await Execute(db, Booking("12:00"), tx) == 1, "Descanso inactivo no bloquea");
            await Execute(db, "UPDATE turnosespeciales SET activo=0", tx);
            await Reject(db, Booking("19:00"), 1644, "Turno especial inactivo no habilita", tx);
            await Execute(db, "UPDATE turnosespeciales SET activo=1", tx);
            Check(await Execute(db, Booking("19:00"), tx) == 1, "Turno especial reactivado habilita");
            await Reject(db, Booking("10:00"), 1644, "Solapamiento sigue rechazado", tx);
            await Execute(db, "UPDATE citas SET estado='cancelada',motivoCancelacion='Ensayo' WHERE idCita=2", tx);
            await Execute(db, "UPDATE horarioempleado SET activo=0", tx);
            await Reject(db, "UPDATE citas SET estado='pendiente' WHERE idCita=2", 1644, "Cita cancelada no revive sin horario", tx);
            Check(await Scalar(db, "SELECT precioReservado FROM citas WHERE idCita=1", tx) == "37.50", "Precio histórico conservado");
            await tx.RollbackAsync();
        }
    }
    static async Task CheckMigratedAvailability(MySqlConnection db)
    {
        await using var tx = await db.BeginTransactionAsync();
        await Execute(db, "UPDATE horarioempleado SET activo=0", tx);
        await using var context = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(db, new MariaDbServerVersion(new Version(10,4,32))).Options);
        await context.Database.UseTransactionAsync(tx);
        var slots = await new AvailabilityService(context, TimeProvider.System).FindAsync(1,1,1,new DateOnly(2030,1,7),default);
        Check(!slots.Contains(TimeSpan.FromHours(9)), "Disponibilidad corregida excluye horario inactivo");
        await Reject(db, Booking("09:00"), 1644, "Trigger y disponibilidad rechazan horario inactivo", tx);
        await tx.RollbackAsync();
        Console.WriteLine("Disponibilidad adaptada comprobada con esquema migrado.");
    }
    // Verificación del resultado ya creado: no reimporta, no repite DDL, no siembra filas.
    public static async Task VerifyCompletedAsync(IConfiguration config)
    {
        var source = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new InvalidOperationException());
        if (source.Database != "bddtproy") throw new InvalidOperationException("Destino real inesperado.");
        await using var real = new MySqlConnection(source.ConnectionString); await real.OpenAsync();
        Check(await Scalar(real, "SELECT DATABASE()") == "bddtproy", "Conexión real solo lectura");
        source.Database = Target; source.AllowUserVariables = true; source.UseAffectedRows = false;
        await using var db = new MySqlConnection(source.ConnectionString); await db.OpenAsync(); await Guard(db, Target);
        source.Database = Restore;
        await using var restored = new MySqlConnection(source.ConnectionString); await restored.OpenAsync(); await Guard(restored, Restore);
        foreach (var candidate in new[] { db, restored })
        {
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE'") == "32", "32 tablas: " + candidate.Database);
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND DELETE_RULE='RESTRICT' AND UPDATE_RULE='RESTRICT'") == "43", "43 FKs RESTRICT: " + candidate.Database);
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE()") == "10", "10 triggers: " + candidate.Database);
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND CONSTRAINT_TYPE='CHECK' AND CONSTRAINT_NAME LIKE 'ck_bajas_%'") == "8", "Ocho CHECK de bajas: " + candidate.Database);
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM usuarios") == "1" && await Scalar(candidate, "SELECT COUNT(*) FROM usuarios WHERE correo='bajas-sintetico@example.invalid'") == "1", "Solo cuenta sintética esperada: " + candidate.Database);
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM favoritos WHERE idFavorito=1 AND activo=0") == "1", "Favorito sigue inactivo: " + candidate.Database);
            Check(await Scalar(candidate, "SELECT COUNT(*) FROM calificaciones WHERE idCalificacion=1 AND visible=0") == "1", "Calificación sigue oculta: " + candidate.Database);
            Check(await Rows(candidate, MetaSql("indexes")) == await Rows(real, MetaSql("indexes")), "Índices iguales a producción: " + candidate.Database);
            Check(await Rows(candidate, MetaSql("fk")) == await Rows(real, MetaSql("fk")), "Relaciones iguales a producción: " + candidate.Database);
        }
        foreach (var kind in new[] { "columns", "indexes", "fk", "triggers" })
            Check(await Rows(restored, MetaSql(kind)) == await Rows(db, MetaSql(kind)), "Restauración idéntica: " + kind);
        var data = await AllData(db);
        Check(data == await AllData(restored), "Todas las filas restauradas coinciden");
        await CheckMigratedAvailability(db);
        foreach (var table in new[] { "horariossucursal", "turnosespeciales", "descansosempleado" })
        {
            await using var tx = await db.BeginTransactionAsync();
            await Execute(db, $"UPDATE `{table}` SET activo=0", tx);
            await using var context = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(db, new MariaDbServerVersion(new Version(10,4,32))).Options);
            await context.Database.UseTransactionAsync(tx);
            var service = new AvailabilityService(context, TimeProvider.System);
            var slots = await service.FindAsync(1, 1, 1, new DateOnly(2030,1,7), default);
            Check(table switch
            {
                "horariossucursal" => slots.Count == 0,
                "turnosespeciales" => !slots.Contains(TimeSpan.FromHours(19)),
                _ => slots.Contains(TimeSpan.FromHours(12))
            }, "Disponibilidad correcta al desactivar " + table);
            if (table == "horariossucursal")
            {
                var appointment = await context.Citas.AsNoTracking().SingleAsync(c => c.IdCita == 2);
                Check(!await service.CanConfirmAsync(appointment, default), "Confirmación respeta horario de sucursal desactivado");
            }
            await tx.RollbackAsync();
        }
        var legacy = config.GetConnectionString("HairFlowTests") ?? throw new InvalidOperationException();
        if (new MySqlConnectionStringBuilder(legacy).Database != "bddtproy_test") throw new InvalidOperationException();
        await using (var context = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(legacy, new MariaDbServerVersion(new Version(10,4,32))).Options))
        {
            Check((await new AvailabilityService(context, TimeProvider.System).FindAsync(int.MaxValue,int.MaxValue,int.MaxValue,new DateOnly(2030,1,7),default)).Count == 0,
                "Lectura compatible con esquema anterior en bddtproy_test");
        }
        Check(await AllData(db) == data, "Pruebas de disponibilidad revertidas sin cambiar filas");
        Check(await Scalar(real, "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND ((TABLE_NAME IN ('empleadohabilidades','favoritos','horarioempleado','horariossucursal','descansosempleado','turnosespeciales') AND COLUMN_NAME='activo') OR (TABLE_NAME IN ('calificaciones','calificacionesempleado') AND COLUMN_NAME='visible'))") == "0", "Migración no aplicada en bddtproy");
        await File.WriteAllTextAsync("docs/resultado-ensayo-bajas-2026-11-23.json", JsonSerializer.Serialize(new
        {
            Database = Target, RestoredDatabase = Restore, VerificationChecks = Passed.Count, Passed,
            MigrationExecuted = true, ReversalBeforeUseExecuted = true, SyntheticRestoreExecuted = true,
            ProductionWrites = false, PersonalDataCopied = false, PhysicalDeletes = false,
            FullProductionBackupRestoreTested = false,
            HarnessCorrections = new[] { "Comparación de cuerpos ignoraba solo diferencias de líneas vacías", "AllowUserVariables en conexión aislada", "Estado tinyint(1) leído como booleano; aserción corregida con COUNT" },
            Pending = new[] { "Flujos de baja/reactivación y auditoría de ocho tablas", "Moderación y consultas de calificaciones/favoritos", "Concurrencia entre cambios de agenda y reservas", "Restauración completa del respaldo real sin copiar datos personales a pruebas" }
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Verificación posterior: {Passed.Count} comprobaciones aprobadas. Sin nueva importación ni DDL; pruebas sintéticas de disponibilidad revertidas.");
    }
    static async Task<string> AllData(MySqlConnection db, bool excludeStates = false)
    {
        var result = new StringBuilder();
        var tables = (await Scalar(db, "SELECT GROUP_CONCAT(TABLE_NAME ORDER BY TABLE_NAME SEPARATOR ',') FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE'")).Split(',');
        foreach (var table in tables)
        {
            string filter = excludeStates && TablesWithState.Contains(table) ? $" AND COLUMN_NAME<>'{Field(table)}'" : "";
            var cols = await Scalar(db, $"SELECT GROUP_CONCAT(CONCAT('`',COLUMN_NAME,'`') ORDER BY ORDINAL_POSITION SEPARATOR ',') FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='{table}'{filter}");
            result.Append(table).Append(await Rows(db, $"SELECT {cols} FROM `{table}` ORDER BY 1")).Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result.ToString())));
    }
    static async Task RestoreDump(MySqlConnectionStringBuilder source, MySqlConnection original, string root)
    {
        string folder = Path.Combine(Path.GetTempPath(), "HairFlowBajas-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        string defaults = Path.Combine(folder, "client.cnf");
        string Q(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        await File.WriteAllTextAsync(defaults, $"[client]\nhost={Q(source.Server)}\nport={source.Port}\nuser={Q(source.UserID)}\npassword={Q(source.Password)}\n");
        try
        {
            var dump = await RunClient("mysqldump.exe", ["--defaults-extra-file="+defaults,"--single-transaction","--skip-add-drop-table","--skip-add-drop-trigger","--skip-add-locks","--skip-disable-keys","--skip-comments","--skip-extended-insert","--hex-blob","--default-character-set=utf8mb4",Target], null);
            Check(!Regex.IsMatch(dump, @"(?im)^\s*(USE |CREATE DATABASE|DROP |DELETE |TRUNCATE )"), "Volcado sintético sin selección de base ni borrado");
            source.Database = Restore;
            await using var restored = new MySqlConnection(source.ConnectionString); await restored.OpenAsync(); await Guard(restored, Restore);
            Check(await Scalar(restored, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()") == "0", "Destino de restauración vacío");
            await RunClient("mysql.exe", ["--defaults-extra-file="+defaults,"--batch","--default-character-set=utf8mb4",Restore], dump);
            foreach (var kind in new[] { "columns", "indexes", "fk", "triggers" })
                Check(await Rows(restored, MetaSql(kind)) == await Rows(original, MetaSql(kind)), "Restauración idéntica: " + kind);
            Check(await AllData(restored) == await AllData(original), "Restauración conserva todas las filas y estados sintéticos");
            Check(await Scalar(restored, "SELECT COUNT(*) FROM favoritos WHERE idFavorito=1 AND activo=0") == "1", "Restauración no reactiva favorito");
            Check(await Scalar(restored, "SELECT COUNT(*) FROM calificaciones WHERE idCalificacion=1 AND visible=0") == "1", "Restauración no publica calificación oculta");
            await File.WriteAllTextAsync(Path.Combine(folder, "synthetic-restored.sql"), dump);
            Console.WriteLine("Volcado sintético restaurado; conservado en " + Path.Combine(folder, "synthetic-restored.sql"));
        }
        finally { File.Delete(defaults); } // Solo archivo temporal de credenciales, nunca registros de BD.
    }
    static async Task<string> RunClient(string executable, string[] args, string? stdin)
    {
        var start = new ProcessStartInfo(Path.Combine(@"D:\XAMPP\mysql\bin", executable)) { UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true, RedirectStandardInput=true, StandardInputEncoding=new UTF8Encoding(false), StandardOutputEncoding=Encoding.UTF8 };
        foreach (var a in args) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        if (stdin is not null) await process.StandardInput.WriteAsync(stdin);
        process.StandardInput.Close(); await process.WaitForExitAsync(); await error;
        if (process.ExitCode != 0) throw new InvalidOperationException("Cliente de ensayo falló: " + executable + "; no se imprime salida que pueda contener datos.");
        return await output;
    }
}
