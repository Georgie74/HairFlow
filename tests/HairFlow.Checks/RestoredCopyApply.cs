using HairFlow.Data;
using HairFlow.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class RestoredCopyApply
{
    const string Evidence = "docs/resultado-migracion-copia-bajas-2026-11-23.json";
    const string Script = "docs/migraciones/2026-11-23-bajas-copia-restaurada.sql";
    const string ApprovedHash = "F71C7A7517DBA6E611922BBF76F928F3BFEFD090BF48D10D628C4D6362E9B733";
    static readonly Dictionary<string, string> Flags = new()
    {
        ["empleadohabilidades"]="activo", ["favoritos"]="activo", ["horarioempleado"]="activo",
        ["horariossucursal"]="activo", ["descansosempleado"]="activo", ["turnosespeciales"]="activo",
        ["calificaciones"]="visible", ["calificacionesempleado"]="visible"
    };
    public static async Task RunAsync(IConfiguration config)
    {
        var checks = new List<string>();
        var completed = new List<string>();
        string stage = "Preflight", status = "En curso";
        async Task Save(string? error = null) => await File.WriteAllTextAsync(Evidence, JsonSerializer.Serialize(new
        {
            Target = RestoredCopyPreflight.Target, TimestampUtc = DateTimeOffset.UtcNow, Status = status,
            Stage = stage, CompletedSqlSteps = completed, Checks = checks, Error = error,
            ScriptSHA256 = ApprovedHash, AutomaticRetries = false, AutomaticReversal = false
        }, new JsonSerializerOptions { WriteIndented = true }));
        void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
            checks.Add(name);
        }
        // No sobrescribir evidencia previa de una ejecución, aunque haya quedado parcial.
        if (File.Exists(Evidence)) throw new InvalidOperationException("Ya existe evidencia de aplicación: inspeccionar manualmente, no repetir.");
        try
        {
            Require(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Script))) == ApprovedHash, "Script idéntico al autorizado");
            var script = await File.ReadAllTextAsync(Script);
            var statements = BajasMigrationChecks.Statements(script).ToArray();
            Require(statements.Length == 11 && statements.Count(x => x.StartsWith("ALTER TABLE")) == 8 && statements.Count(x => x.StartsWith("CREATE OR REPLACE TRIGGER")) == 2, "Guard, ocho ALTER y dos triggers");
            await RestoredCopyPreflight.RunAsync(config);
            var cs = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new InvalidOperationException("Sin configuración"))
            { Database = RestoredCopyPreflight.Target, AllowUserVariables = true, UseAffectedRows = false };
            await using var db = new MySqlConnection(cs.ConnectionString);
            await db.OpenAsync();
            async Task<string> Scalar(string sql)
            {
                await using var cmd = new MySqlCommand(sql, db);
                return Convert.ToString(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture) ?? "";
            }
            async Task Guard()
            {
                if (await Scalar("SELECT DATABASE()") != RestoredCopyPreflight.Target) throw new InvalidOperationException("Destino incorrecto");
            }
            async Task Exec(string sql)
            {
                await Guard();
                await using var cmd = new MySqlCommand(sql, db) { CommandTimeout = 60 };
                await cmd.ExecuteNonQueryAsync();
            }
            async Task<List<string[]>> Read(string sql)
            {
                await using var cmd = new MySqlCommand(sql, db);
                await using var reader = await cmd.ExecuteReaderAsync();
                var rows = new List<string[]>();
                while (await reader.ReadAsync())
                {
                    var row = new string[reader.FieldCount];
                    for (var i=0; i<row.Length; i++)
                    {
                        var value = reader.GetValue(i);
                        row[i] = value switch
                        {
                            DBNull => "null:", byte[] b => "bytes:" + Convert.ToBase64String(b),
                            DateTime d => "date:" + d.ToString("O", CultureInfo.InvariantCulture),
                            _ => value.GetType().Name + ":" + Convert.ToString(value, CultureInfo.InvariantCulture)
                        };
                    }
                    rows.Add(row);
                }
                return rows;
            }
            async Task<string[]> Snapshot(string sql) => (await Read(sql)).Select(r => JsonSerializer.Serialize(r)).Order(StringComparer.Ordinal).ToArray();
            async Task<string[]> Strings(string sql)
            {
                await using var cmd = new MySqlCommand(sql, db);
                await using var reader = await cmd.ExecuteReaderAsync();
                var rows = new List<string>();
                while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
                return rows.ToArray();
            }
            static string Id(string value)
            {
                if (!Regex.IsMatch(value, "^[a-zA-Z0-9_]+$")) throw new InvalidOperationException("Identificador inesperado");
                return "`" + value + "`";
            }
            await Guard();
            Require(await Scalar("SELECT COUNT(*) FROM information_schema.PROCESSLIST WHERE DB=DATABASE() AND ID<>CONNECTION_ID()") == "0", "Sin otras conexiones a la copia al iniciar");
            var tables = await Strings("SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME");
            var columns = new Dictionary<string, string[]>();
            var data = new Dictionary<string, string[]>();
            var columnMeta = new Dictionary<string, string[]>();
            const string columnFields = "COLUMN_NAME,ORDINAL_POSITION,COLUMN_TYPE,IS_NULLABLE,COLUMN_DEFAULT,EXTRA,CHARACTER_SET_NAME,COLLATION_NAME";
            foreach (var table in tables)
            {
                _ = Id(table);
                columns[table] = await Strings($"SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='{table}' ORDER BY ORDINAL_POSITION");
                data[table] = await Snapshot("SELECT " + string.Join(',', columns[table].Select(Id)) + " FROM " + Id(table));
                columnMeta[table] = await Snapshot($"SELECT {columnFields} FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='{table}'");
            }
            const string indexesSql = "SELECT TABLE_NAME,INDEX_NAME,NON_UNIQUE,SEQ_IN_INDEX,COLUMN_NAME,SUB_PART,INDEX_TYPE FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE()";
            const string fkSql = "SELECT TABLE_NAME,CONSTRAINT_NAME,COLUMN_NAME,ORDINAL_POSITION,REFERENCED_TABLE_SCHEMA,REFERENCED_TABLE_NAME,REFERENCED_COLUMN_NAME FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA=DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL";
            const string rulesSql = "SELECT TABLE_NAME,CONSTRAINT_NAME,UPDATE_RULE,DELETE_RULE FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE()";
            const string contextsSql = "SELECT TRIGGER_NAME,DEFINER,SQL_MODE,CHARACTER_SET_CLIENT,COLLATION_CONNECTION,DATABASE_COLLATION,EVENT_MANIPULATION,EVENT_OBJECT_TABLE,ACTION_TIMING FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE()";
            var indexes = await Snapshot(indexesSql); var fks = await Snapshot(fkSql); var rules = await Snapshot(rulesSql); var contexts = await Snapshot(contextsSql);
            var triggerNames = await Strings("SELECT TRIGGER_NAME FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME");
            var bodies = new Dictionary<string,string>();
            foreach(var name in triggerNames) { _=Id(name); bodies[name] = await Scalar($"SELECT ACTION_STATEMENT FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() AND TRIGGER_NAME='{name}'"); }
            async Task<Dictionary<int,bool>> Coverage()
            {
                await using var readContext = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(db, new MariaDbServerVersion(new Version(10,4,32))).Options);
                var service = new AvailabilityService(readContext, TimeProvider.System);
                var result = new Dictionary<int,bool>();
                foreach(var appointment in await readContext.Citas.AsNoTracking().ToListAsync())
                {
                    var branch = int.Parse(await Scalar($"SELECT idSucursal FROM sucursalservicios WHERE idSucursalServicio={appointment.IdSucursalServicio}"), CultureInfo.InvariantCulture);
                    result[appointment.IdCita] = await service.CalendarCoversAsync(appointment, branch, default);
                }
                return result;
            }
            var coverage = await Coverage();
            Require(await Scalar("SELECT COUNT(*) FROM usuarios WHERE correo LIKE 'demo.%.20261123.b41b@hairflow.example'") == "4", "Cuatro cuentas demo presentes antes de migrar");
            Require(await Scalar("SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() AND (DEFINER<>CURRENT_USER() OR SQL_MODE<>'NO_ZERO_IN_DATE,NO_ZERO_DATE,NO_ENGINE_SUBSTITUTION' OR CHARACTER_SET_CLIENT<>'utf8mb4' OR COLLATION_CONNECTION<>'utf8mb4_unicode_ci')") == "0", "Contexto original de los diez triggers confirmado");
            stage = "Configurar sesión de la copia";
            await Save();
            await Exec("SET SESSION sql_mode='NO_ZERO_IN_DATE,NO_ZERO_DATE,NO_ENGINE_SUBSTITUTION'");
            await Exec("SET NAMES utf8mb4 COLLATE utf8mb4_unicode_ci");
            await Exec("SET @HairFlowDestino='hairflow_restore_bddtproy_20261123_0816', @HairFlowAutorizarCopiaRestaurada=1");
            for (int i=0; i<statements.Length; i++)
            {
                stage = $"SQL {i+1}/11: " + (i==0 ? "guard" : statements[i].Split('\n')[0].Split(" BEFORE")[0].Split(" ADD COLUMN")[0]);
                await Save(); // Si falla escritura de evidencia, no se envía ese paso a MariaDB.
                await Exec(statements[i]);
                completed.Add(stage);
                await Save();
            }
            stage = "Verificación posterior de solo lectura";
            await Save();
            Require((await Strings("SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME")).SequenceEqual(tables) && tables.Length==32, "32 tablas originales conservadas");
            Require((await Snapshot(indexesSql)).SequenceEqual(indexes), "Todos los índices conservados");
            Require((await Snapshot(fkSql)).SequenceEqual(fks) && (await Snapshot(rulesSql)).SequenceEqual(rules) && rules.Length==43, "43 relaciones y reglas conservadas");
            Require((await Snapshot(contextsSql)).SequenceEqual(contexts) && contexts.Length==10, "Diez triggers: nombres, eventos, DEFINER y contexto conservados");
            foreach (var table in tables)
            {
                Require((await Snapshot("SELECT " + string.Join(',', columns[table].Select(Id)) + " FROM " + Id(table))).SequenceEqual(data[table]), "Todas las filas originales conservadas: " + table);
                var exclusion = Flags.TryGetValue(table, out var flag) ? $" AND COLUMN_NAME<>'{flag}'" : "";
                Require((await Snapshot($"SELECT {columnFields} FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='{table}'{exclusion}")).SequenceEqual(columnMeta[table]), "Columnas originales conservadas: " + table);
                Require(await Scalar($"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='{table}'") == (columns[table].Length + (flag is null ? 0 : 1)).ToString(), "Número de columnas esperado: " + table);
            }
            foreach (var (table, flag) in Flags)
            {
                Require(await Scalar($"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='{table}' AND COLUMN_NAME='{flag}' AND COLUMN_TYPE='tinyint(1)' AND IS_NULLABLE='NO' AND COLUMN_DEFAULT='1' AND ORDINAL_POSITION={columns[table].Length+1}") == "1", "Flag correcto: " + table);
                Require(await Scalar($"SELECT COUNT(*) FROM {Id(table)} WHERE {Id(flag)}<>1 OR {Id(flag)} IS NULL") == "0", "Estado inicial 1 conservador: " + table);
                var clause = await Scalar($"SELECT CHECK_CLAUSE FROM information_schema.CHECK_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND TABLE_NAME='{table}' AND CONSTRAINT_NAME='ck_bajas_{table}'");
                Require(Regex.Replace(clause.ToLowerInvariant(), "[\\s`()]+", "") == flag + "in0,1", "CHECK 0/1: " + table);
            }
            static string Normalize(string s) => string.Join('\n', s.Replace("\r\n", "\n").Split('\n').Where(l=>!l.TrimStart().StartsWith("--")).Select(l=>l.TrimEnd())).Trim();
            foreach(var name in triggerNames)
            {
                var expected = name is "citaAntesActualizar" or "citaAntesInsertar"
                    ? Regex.Match(script, "CREATE OR REPLACE TRIGGER `" + name + "`[^\\n]+\\n(.*?)\\$\\$", RegexOptions.Singleline).Groups[1].Value : bodies[name];
                Require(expected.Length>0 && Normalize(await Scalar($"SELECT ACTION_STATEMENT FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() AND TRIGGER_NAME='{name}'"))==Normalize(expected), "Cuerpo esperado: " + name);
            }
            Require(data["usuarios"].Length==14, "14 usuarios intactos; demos e historiales incluidos en comparación integral");
            Require(await Scalar("SELECT COUNT(*) FROM usuarios WHERE correo LIKE 'demo.%.20261123.b41b@hairflow.example'") == "4", "Cuatro cuentas demo conservadas después de migrar");
            var afterCoverage = await Coverage();
            Require(coverage.Count == afterCoverage.Count && coverage.All(x=>afterCoverage.TryGetValue(x.Key, out var value) && value==x.Value), "AvailabilityService conserva cobertura de todas las citas existentes");
            await using var context = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(db, new MariaDbServerVersion(new Version(10,4,32))).Options);
            var schema = new LogicalDeletionSchema(context);
            Require(await schema.ReadyAsync(default), "EF reconoce esquema completo de bajas");
            Require(await schema.VisibleRatings().AsNoTracking().CountAsync()==data["calificaciones"].Length && await schema.VisibleEmployeeRatings().AsNoTracking().CountAsync()==data["calificacionesempleado"].Length, "Lecturas EF de calificaciones visibles conservadas");
            await Guard();
            status = "Aprobada"; stage = "Finalizado; producción no modificada";
            await Save();
            Console.WriteLine($"Aplicación aprobada: {completed.Count} pasos SQL y {checks.Count} verificaciones; destino exclusivo {RestoredCopyPreflight.Target}.");
        }
        catch (Exception ex)
        {
            status = "Detenida";
            // No imprimir mensajes SQL: podrían contener datos. Etapa y código bastan para inspección.
            var safe = ex is MySqlException sql ? $"MySqlException {sql.Number}; SQLSTATE {sql.SqlState}" : ex is InvalidOperationException ? ex.Message : ex.GetType().Name;
            await Save(safe);
            Console.WriteLine($"DETENIDA en {stage}. Pasos SQL completados: {completed.Count}. Error: {safe}. Sin reintento ni reversión.");
            Environment.ExitCode = 1;
        }
    }
}
