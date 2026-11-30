using Microsoft.Extensions.Configuration;
using MySqlConnector;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// Exclusivamente lectura: este ejecutor no contiene una ruta de aplicación SQL.
internal static class RestoredCopyPreflight
{
    internal const string Target = "hairflow_restore_bddtproy_20261123_0816";
    internal static async Task RunAsync(IConfiguration config)
    {
        var checks = new List<string>();
        void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Preflight detenido: " + label);
            checks.Add(label);
        }
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HairFlow", "Backups");
        var stem = Path.Combine(folder, "bddtproy-20261123T121149Z-75d20c9c");
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(stem + ".manifest.json"));
        var m = manifest.RootElement;
        var bytes = await File.ReadAllBytesAsync(stem + ".sql");
        Require(m.GetProperty("Database").GetString() == "bddtproy" && m.GetProperty("DumpExitCode").GetInt32() == 0, "Origen y salida del respaldo");
        Require(bytes.LongLength == m.GetProperty("SizeBytes").GetInt64() && Convert.ToHexString(SHA256.HashData(bytes)).Equals(m.GetProperty("SHA256").GetString(), StringComparison.OrdinalIgnoreCase), "Integridad SHA256 y tamaño del respaldo");
        var cs = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? throw new InvalidOperationException("Falta configuración de conexión."));
        Require(cs.Server is "localhost" or "127.0.0.1" or "::1", "Servidor local");
        cs.Database = Target; // Se sustituye ANTES de abrir; nunca conecta a producción.
        await using var db = new MySqlConnection(cs.ConnectionString);
        await db.OpenAsync();
        async Task<string> Scalar(string sql)
        {
            await using var command = new MySqlCommand(sql, db);
            return Convert.ToString(await command.ExecuteScalarAsync()) ?? "";
        }
        Require(await Scalar("SELECT DATABASE()") == Target, "Destino restaurado exacto");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE' AND ENGINE='InnoDB'") == "32", "32 tablas InnoDB");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()") == "32", "Sin vistas u objetos de tabla adicionales");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND UNIQUE_CONSTRAINT_SCHEMA=DATABASE() AND DELETE_RULE='RESTRICT' AND UPDATE_RULE='RESTRICT'") == "43", "43 relaciones locales RESTRICT");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE()") == "10", "10 triggers");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA=DATABASE()") == "0" && await Scalar("SELECT COUNT(*) FROM information_schema.EVENTS WHERE EVENT_SCHEMA=DATABASE()") == "0", "Sin rutinas ni eventos adicionales");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND ((TABLE_NAME IN ('empleadohabilidades','favoritos','horarioempleado','horariossucursal','descansosempleado','turnosespeciales') AND COLUMN_NAME='activo') OR (TABLE_NAME IN ('calificaciones','calificacionesempleado') AND COLUMN_NAME='visible'))") == "0", "Ocho columnas nuevas todavía ausentes");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND CONSTRAINT_NAME LIKE 'ck_bajas_%'") == "0", "Nombres CHECK disponibles");
        Require(await Scalar("SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() AND DEFINER<>CURRENT_USER()") == "0", "DEFINER conservable con usuario actual");
        var counts = new SortedDictionary<string, long>();
        foreach (var table in m.GetProperty("TableRowCounts").EnumerateObject())
        {
            Require(Regex.IsMatch(table.Name, "^[a-z]+$"), "Identificador validado: " + table.Name);
            var count = long.Parse(await Scalar("SELECT COUNT(*) FROM `" + table.Name + "`"));
            Require(count == table.Value.GetInt64(), "Conteo conservado: " + table.Name);
            counts[table.Name] = count;
        }
        Require(counts.Count == 32 && counts["usuarios"] == 14, "32 conteos y 14 usuarios");
        Require(m.GetProperty("DemoAccounts").GetArrayLength() == 4 && m.GetProperty("DemoPrefixCount").GetInt32() == 4, "Cuatro demos en manifiesto");
        var defaults = Path.Combine(folder, "preflight-" + Guid.NewGuid().ToString("N") + ".cnf");
        static string Quote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        string current;
        try
        {
            await File.WriteAllTextAsync(defaults, $"[client]\nhost={Quote(cs.Server)}\nport={cs.Port}\nuser={Quote(cs.UserID)}\npassword={Quote(cs.Password)}\n");
            var start = new ProcessStartInfo(@"D:\XAMPP\mysql\bin\mysqldump.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
            foreach (var arg in new[] { "--defaults-extra-file=" + defaults, "--single-transaction", "--quick", "--routines", "--events", "--triggers", "--hex-blob", "--skip-extended-insert", "--default-character-set=utf8mb4", Target }) start.ArgumentList.Add(arg);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            current = await output;
            await errors; // Nunca imprimir mensajes que pudieran contener credenciales.
            Require(process.ExitCode == 0, "Volcado de comparación de solo lectura");
        }
        finally { if (File.Exists(defaults)) File.Delete(defaults); } // Solo archivo temporal de credenciales.
        var original = Encoding.UTF8.GetString(bytes);
        static string[] Rows(string sql) => sql.Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x.StartsWith("INSERT INTO ", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();
        Require(Rows(original).Length == counts.Values.Sum() && Rows(original).SequenceEqual(Rows(current)), "Todas las filas idénticas al respaldo, incluyendo hashes, demos e historiales");
        static string[] Definitions(string sql, string pattern) => Regex.Matches(sql, pattern, RegexOptions.Singleline).Select(x => Regex.Replace(x.Value, @"\s+", " ").Trim()).Order(StringComparer.Ordinal).ToArray();
        var tables = Definitions(original, @"CREATE TABLE .*?;");
        var triggers = Definitions(original, @"/\*!50003 CREATE\*/.*?END \*/;;");
        Require(tables.Length == 32 && tables.SequenceEqual(Definitions(current, @"CREATE TABLE .*?;")), "Columnas, índices, AUTO_INCREMENT y relaciones idénticos al respaldo");
        Require(triggers.Length == 10 && triggers.SequenceEqual(Definitions(current, @"/\*!50003 CREATE\*/.*?END \*/;;")), "Diez definiciones de triggers idénticas al respaldo");
        var reversal = await File.ReadAllTextAsync("docs/migraciones/2026-11-23-bajas-reversion-copia-restaurada.sql");
        foreach (var name in new[] { "citaAntesActualizar", "citaAntesInsertar" })
        {
            await using var command = new MySqlCommand("SELECT ACTION_STATEMENT FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() AND TRIGGER_NAME=@name", db);
            command.Parameters.AddWithValue("@name", name);
            var body = Convert.ToString(await command.ExecuteScalarAsync()) ?? "";
            var expected = Regex.Match(reversal, "CREATE OR REPLACE TRIGGER `" + name + "`[^\\n]+\\n(.*?)\\$\\$", RegexOptions.Singleline).Groups[1].Value;
            Require(expected.Length > 0 && body.Replace("\r\n", "\n").Trim() == expected.Replace("\r\n", "\n").Trim(), "Reversión corresponde al trigger restaurado: " + name);
        }
        // Contexto de creación debe restaurarse explícitamente por trigger al ejecutar en otra sesión.
        var contexts = new List<object>();
        await using (var command = new MySqlCommand("SELECT TRIGGER_NAME,SQL_MODE,CHARACTER_SET_CLIENT,COLLATION_CONNECTION,DATABASE_COLLATION FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE() ORDER BY TRIGGER_NAME", db))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) contexts.Add(new { Name = reader.GetString(0), SqlMode = reader.GetString(1), Charset = reader.GetString(2), Collation = reader.GetString(3), DatabaseCollation = reader.GetString(4) });
        Require(await Scalar("SELECT DATABASE()") == Target, "Destino confirmado al finalizar");
        var scripts = new Dictionary<string, string>();
        foreach (var name in new[] { "2026-11-23-bajas-copia-restaurada.sql", "2026-11-23-bajas-reversion-copia-restaurada.sql" })
            scripts[name] = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine("docs", "migraciones", name))));
        var evidence = new { Target, VerifiedUtc = DateTimeOffset.UtcNow, ReadOnly = true, MigrationApplied = false, BackupSHA256 = Convert.ToHexString(SHA256.HashData(bytes)), Checks = checks, RowCounts = counts, TriggerContexts = contexts, ScriptsSHA256 = scripts };
        await File.WriteAllTextAsync("docs/resultado-preflight-copia-bajas-2026-11-23.json", JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Preflight aprobado: {checks.Count} comprobaciones; 32 tablas, 43 relaciones, 10 triggers, 14 usuarios y todas las filas conservadas. Sin migración ni DML.");
    }
}
