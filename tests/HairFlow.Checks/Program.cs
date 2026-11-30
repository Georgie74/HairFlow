using HairFlow.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;

if (args.Contains("--defense-synthetic-hash")) { DefensePreparation.Hash(); return; }
if (args.Contains("--defense-readonly"))
{
    await DefensePreparation.ReadOnlyAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--apply-authorized-restored-bajas"))
{
    await RestoredCopyApply.RunAsync(new ConfigurationBuilder().AddJsonFile("appsettings.json", true).AddJsonFile("appsettings.Development.json", true).AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--restored-bajas-preflight"))
{
    await RestoredCopyPreflight.RunAsync(new ConfigurationBuilder().AddJsonFile("appsettings.json", true).AddJsonFile("appsettings.Development.json", true).AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}
if (args.Contains("--bajas-integration"))
{
    await LogicalIntegrationChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--verify-bajas"))
{
    await BajasMigrationChecks.VerifyCompletedAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--inspect-bajas"))
{
    await BajasMigrationChecks.InspectAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--bajas-migration"))
{
    await BajasMigrationChecks.RunAsync(new ConfigurationBuilder().AddJsonFile("appsettings.json", true).AddJsonFile("appsettings.Development.json", true).AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build(), args);
    return;
}

if (args.Contains("--lifecycle"))
{
    await LifecycleChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--logical-deletions"))
{
    await LogicalDeletionChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--map-coordinate-validation"))
{
    var coordinateCases = new (decimal? Lat, decimal? Lon, bool Expected)[]
    {
        (-90m, -180m, true),
        (90m, 180m, true),
        (0m, 0m, true),
        (90.0000001m, 0m, false),
        (0m, -180.0000001m, false),
        (90m, null, false),
        (null, null, false)
    };

    foreach (var (lat, lon, expected) in coordinateCases)
    {
        var branch = new MapBranchDto { Latitud = lat, Longitud = lon };
        if (branch.TieneCoordenadas != expected)
            throw new Exception($"Validación de coordenadas incorrecta para ({lat}, {lon}).");
    }

    bool IsValidFilter(MapFilterForm form) =>
        Validator.TryValidateObject(form, new ValidationContext(form), [], validateAllProperties: true);

    if (!IsValidFilter(new MapFilterForm()) ||
        !IsValidFilter(new MapFilterForm { Lat = -90, Lon = 180 }) ||
        IsValidFilter(new MapFilterForm { Lat = 0 }) ||
        IsValidFilter(new MapFilterForm { Lat = 91, Lon = 0 }))
        throw new Exception("Validación de coordenadas del filtro del mapa incorrecta.");

    Console.WriteLine("Map coordinate validation: 11 focused checks passed.");
    return;
}

if (args.Contains("--statistics-models"))
{
    await StatisticsModelChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--statistics-live"))
{
    await StatisticsChecks.ReadLiveAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--statistics"))
{
    await StatisticsChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--payment-email"))
{
    await PaymentEmailChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--payment-receipts"))
{
    await PaymentReceiptChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--payment-mvc"))
{
    await PaymentMvcChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--payment-summary"))
{
    await PaymentSummaryChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());
    return;
}

if (args.Contains("--payments"))
{
    var config = new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build();
    await PaymentChecks.RunAsync(config);
    return;
}

if (args.Contains("--inventory-movements"))
{
    var config = new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build();
    await InventoryMovementChecks.RunAsync(config);
    return;
}

if (args.Contains("--inventory"))
{
    var config = new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build();
    await InventoryChecks.RunAsync(config);
    return;
}

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "HairFlow.csproj"))) root = Directory.GetParent(root)?.FullName ?? throw new Exception("Ejecutar dentro de HairFlow.");
var sql = File.ReadAllText(Path.Combine(root, "docs/bddtproyMod2.sql"));
int checks = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FALLO: " + name); checks++; }
// La cadena sin usuario ni contraseña se utiliza ?nicamente para generar metadatos/SQL; no se conecta.
var options = new DbContextOptionsBuilder<HairFlowContext>().UseMySql("Server=localhost;Database=bddtproy", new MariaDbServerVersion(new Version(10, 4, 32))).Options;
using var db = new HairFlowContext(options);
var model = db.GetService<IDesignTimeModel>().Model;
var tables = Regex.Matches(sql, @"CREATE TABLE `([^`]+)` \((.*?)\)\s*(?:ENGINE[^;]*)?;", RegexOptions.Singleline);
Check(tables.Count == 32 && model.GetEntityTypes().Count() == 32, "32 tablas exactas");
foreach (Match table in tables)
{
    var name = table.Groups[1].Value;
    var entity = model.GetEntityTypes().Single(e => e.GetTableName() == name);
    var store = StoreObjectIdentifier.Table(name, null);
    var columns = Regex.Matches(table.Groups[2].Value, @"^\s*`([^`]+)`\s+(\w+(?:\([^\n]*?\))?)(.*?)(?:,)?$", RegexOptions.Multiline);
    Check(columns.Count == entity.GetProperties().Count(), name + " columnas sin shadow properties");
    foreach (Match col in columns)
    {
        var p = entity.GetProperties().Single(p => p.GetColumnName(store) == col.Groups[1].Value);
        Check(p.GetColumnType() == col.Groups[2].Value, name + "." + p.Name + " tipo");
        Check(p.IsNullable == !col.Groups[3].Value.Contains("NOT NULL"), name + "." + p.Name + " nullable");
        Check(!p.IsShadowProperty(), name + "." + p.Name + " explícita");
    }
    var alters = string.Join("\n", Regex.Matches(sql, "ALTER TABLE `" + name + @"`\s+(.*?);", RegexOptions.Singleline).Select(m => m.Groups[1].Value));
    var pk = Regex.Match(alters, @"ADD PRIMARY KEY \(`([^`]+)`\)").Groups[1].Value;
    Check(entity.FindPrimaryKey()!.Properties.Single().GetColumnName(store) == pk, name + " PK");
    Check(entity.FindPrimaryKey()!.Properties.Single().ValueGenerated == ValueGenerated.OnAdd, name + " autoincrement");
    foreach (Match index in Regex.Matches(alters, @"ADD (UNIQUE )?KEY `([^`]+)` \(([^)]+)\)"))
    {
        var mapped = entity.GetIndexes().Single(i => i.GetDatabaseName() == index.Groups[2].Value);
        Check(mapped.IsUnique == index.Groups[1].Success, name + " ?ndice ?nico");
        Check(mapped.Properties.Select(p => p.GetColumnName(store)).SequenceEqual(Regex.Matches(index.Groups[3].Value, "`([^`]+)`").Select(m => m.Groups[1].Value)), name + " ?ndice columnas");
    }
    foreach (Match fk in Regex.Matches(alters, @"ADD CONSTRAINT `([^`]+)` FOREIGN KEY \(`([^`]+)`\) REFERENCES `([^`]+)` \(`([^`]+)`\)"))
    {
        var mapped = entity.GetForeignKeys().Single(f => f.GetConstraintName() == fk.Groups[1].Value);
        Check(mapped.Properties.Single().GetColumnName(store) == fk.Groups[2].Value && mapped.PrincipalEntityType.GetTableName() == fk.Groups[3].Value, name + " FK");
        Check(mapped.DeleteBehavior == DeleteBehavior.Restrict, name + " sin cascada");
    }
}
Check(model.GetEntityTypes().Sum(e => e.GetForeignKeys().Count()) == 43, "43 FKs exactas");
var verifier = new PasswordVerifier();
var hash = BCrypt.Net.BCrypt.HashPassword("HairFlow-verification-only", 4);
Check(verifier.Verify("HairFlow-verification-only", hash), "bcrypt válido");
Check(verifier.Verify("HairFlow-verification-only", "$2y$" + hash[4..]), "bcrypt PHP 2y");
Check(!verifier.Verify("otra", hash), "bcrypt incorrecto");
Check(!verifier.Verify("plain", "plain"), "rechazo texto plano");
Check(!verifier.Verify(new string('x', 73), hash), "sin truncamiento 72 bytes");
Check(!verifier.Verify(new string('á', 37), hash), "límite UTF8");
Check(!verifier.Verify("x", "$2y$31$" + new string('a', 53)), "rechazo coste abusivo");
var invalidProfile = new ProfileViewModel { Nombre = " ", Apellido = " " };
Check(!Validator.TryValidateObject(invalidProfile, new ValidationContext(invalidProfile), [], true), "perfil vacío rechazado");
Check(typeof(ProfileViewModel).GetProperties().Select(p => p.Name).Order().SequenceEqual(new[] { "Apellido", "Nombre", "Telefono" }), "perfil lista permitida");
var access = new ResourceAccessService(db, TimeProvider.System);
ClaimsPrincipal Principal(string role, string permission) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, "123"), new(ClaimTypes.Role, role), new("permission", permission)], "checks"));
foreach (var (role, permission) in new[] { ("cliente", "reservarCitas"), ("propietario", "administrarBarberias"), ("encargado", "administrarSucursal"), ("empleado", "verMisTurnos") })
{
    var principal = Principal(role, permission);
    string query = access.Appointments(principal, role).ToQueryString();
    Check(query.Contains("WHERE") && query.Contains("123"), role + " SQL filtrado usuario");
    Check(access.Branches(principal, "desconocido").ToQueryString().Contains("FALSE"), role + " rol inválido cerrado");
    if (role == "encargado") Check(query.Contains("fechaInicio") && query.Contains("fechaFin") && query.Contains("activo"), "vigencia de encargado");
}

var management = new ManagementAccess(db, TimeProvider.System);
foreach (var role in AccountService.Roles)
{
    var person = Principal(role, role == "propietario" ? "administrarBarberias" : role == "encargado" ? "administrarSucursal" : "verMisTurnos");
    Check(management.Businesses(person).ToQueryString().Contains("WHERE"), "Filtro negocio " + role);
    Check(management.Branches(person).ToQueryString().Contains("WHERE"), "Filtro sucursal " + role);
}
var inventoryAccess = new InventoryAccessService(db, management);
ClaimsPrincipal InventoryPrincipal(string role, params string[] permissions)
    => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, "123"), new Claim(ClaimTypes.Role, role),
         .. permissions.Select(permission => new Claim("permission", permission))],
        "checks"));
var inventoryOwner = InventoryPrincipal("propietario", "administrarBarberias", "gestionarInventario");
var inventoryManager = InventoryPrincipal("encargado", "administrarSucursal", "gestionarInventario");
Check(inventoryAccess.CanManage(inventoryOwner), "propietario con permiso gestiona inventario");
Check(inventoryAccess.CanManage(inventoryManager), "encargado con permiso gestiona inventario");
Check(!inventoryAccess.CanManage(InventoryPrincipal("cliente", "gestionarInventario")), "cliente no gestiona inventario");
Check(!inventoryAccess.CanManage(InventoryPrincipal("propietario", "administrarBarberias")), "permiso de inventario requerido");
Check(inventoryAccess.Businesses(inventoryOwner).ToQueryString().Contains("idPropietario"), "productos acotados por propietario");
var managerInventorySql = inventoryAccess.Branches(inventoryManager).ToQueryString();
Check(managerInventorySql.Contains("encargadossucursal") && managerInventorySql.Contains("fechaInicio") &&
      managerInventorySql.Contains("fechaFin") && managerInventorySql.Contains("activo"), "existencias acotadas por asignación vigente");
var catalog = new CatalogService(db);
Check(catalog.Query(new SearchForm { Texto = "corte", Ubicacion = "zona", Servicio = "barba", Minima = 3 }).ToQueryString().Contains("AVG"), "Búsqueda con filtros y promedio SQL");
bool Valid(object form) => Validator.TryValidateObject(form, new ValidationContext(form), [], true);
Check(!Valid(new RegisterViewModel { Nombre = "A", Apellido = "B", Correo = "x@example.test", Contrasena = "short", Confirmacion = "short" }), "Contraseña corta rechazada");
Check(!Valid(new RegisterViewModel { Nombre = "A", Apellido = "B", Correo = "x@example.test", Contrasena = new string('á', 40), Confirmacion = new string('á', 40) }), "Registro sin truncamiento bcrypt");
Check(!Valid(new RegisterViewModel { Nombre = "A", Apellido = "B", Correo = "x@example.test", Contrasena = "Valid-long-pass1", Confirmacion = "different-long1" }), "Confirmación requerida");
Check(!Valid(new BarberiaForm { Nombre = " " }), "Negocio vacío rechazado");
Check(!Valid(new ProductoForm { Nombre = " ", Unidad = "unidad" }), "producto sin nombre rechazado");
Check(!Valid(new ProductoForm { Nombre = "Producto válido", Unidad = "" }), "producto sin unidad rechazado");
Check(!Valid(new ProductoForm { Nombre = new string('x', 101), Unidad = "unidad" }), "nombre de producto fuera de esquema rechazado");
Check(!Valid(new ProductoForm { Nombre = "Producto válido", Unidad = new string('x', 31) }), "unidad fuera de esquema rechazada");
Check(!Valid(new OfertaForm { IdServicio = 1, Precio = -1, DuracionMinutos = 20 }), "Precio negativo rechazado");
Check(!Valid(new OfertaForm { IdServicio = 1, Precio = 1.001m, DuracionMinutos = 20 }), "Escala decimal validada");
Check(!Valid(new OfertaForm { IdServicio = 1, Precio = 1, DuracionMinutos = 0 }), "Duración cero rechazada");
Check(!Valid(new AssignmentForm { Correo = "x@example.test", Rol = "propietario" }), "Rol privilegiado no asignable desde sucursal");
foreach (var entity in model.GetEntityTypes())
    foreach (var property in entity.GetProperties().Where(p => p.GetColumnType() == "tinyint(1)"))
        Check(property.ValueGenerated == ValueGenerated.Never, "Bool explícito al insertar " + entity.Name);
Check(!AvailabilityService.Overlaps(TimeSpan.FromHours(9),TimeSpan.FromHours(10),TimeSpan.FromHours(10),TimeSpan.FromHours(11)), "intervalos adyacentes disponibles");
Check(AvailabilityService.Overlaps(TimeSpan.FromHours(9),TimeSpan.FromHours(11),TimeSpan.FromHours(10),TimeSpan.FromHours(12)), "solapamiento parcial");
Check(AvailabilityService.Overlaps(TimeSpan.FromHours(9),TimeSpan.FromHours(12),TimeSpan.FromHours(10),TimeSpan.FromHours(11)), "intervalo contenido");
Check(!Valid(new AgendaForm{Inicio=TimeSpan.FromHours(11),Fin=TimeSpan.FromHours(10)}),"agenda invertida rechazada");
Check(!Valid(new AgendaForm{Tipo="ausencia",Motivo=" "}),"ausencia exige motivo");
Check(!Valid(new AgendaForm{Tipo="ausencia",Motivo="Prueba",Fecha=new(2027,1,2),FechaFin=new(2027,1,1)}),"ausencia invertida rechazada");
Check(!Valid(new AgendaForm{Estado="inventado"}),"estado inválido rechazado");
Check(!Valid(new AgendaForm{DiaSemana=8}),"día inválido rechazado");
Check(Valid(new AgendaForm{Tipo="descanso",Inicio=TimeSpan.FromHours(12),Fin=TimeSpan.FromHours(13)}),"descanso válido");
Check(!Valid(new EmpleadoForm{Nombre="",Apellido=""}),"empleado sin nombre rechazado");
Check(DatabaseErrors.IsDataFailure(new InvalidOperationException("Wrapper",new AuditDatabaseException())),"error BD envuelto reconocido");
Check(!DatabaseErrors.IsDataFailure(new InvalidOperationException("programación")),"no ocultar error de programación");
Check(DatabaseErrors.IsDataFailure(new AggregateException(new AuditDatabaseException())),"fallo BD agregado");
Check(!DatabaseErrors.IsDataFailure(new AggregateException(new AuditDatabaseException(),new ArgumentException())),"agregado mixto no ocultado");
Check(Valid(new ReservationAction{Accion="cancelar",Motivo=new string('a',200)}),"motivo 200 admitido");
Check(!Valid(new ReservationAction{Accion="cancelar",Motivo=new string('a',201)}),"motivo 201 rechazado");
Check(ReservationService.CanTransition("pendiente","confirmar"),"pendiente confirmable");
Check(!ReservationService.CanTransition("completada","cancelar"),"histórico no cancelable");
Check(!Valid(new ReservationForm{SucursalId=0,EmpleadoId=1,OfertaId=1,Fecha=new(2027,1,1),Hora=TimeSpan.FromHours(9)}),"reserva sucursal 0 rechazada");
Check(!Valid(new ReservationForm{SucursalId=1,EmpleadoId=0,OfertaId=1,Fecha=new(2027,1,1),Hora=TimeSpan.FromHours(9)}),"reserva empleado 0 rechazada");
Check(!Valid(new ReservationForm{SucursalId=1,EmpleadoId=1,OfertaId=0,Fecha=new(2027,1,1),Hora=TimeSpan.FromHours(9)}),"reserva oferta 0 rechazada");
Check(!Valid(new ReservationForm{SucursalId=1,EmpleadoId=1,OfertaId=1,Fecha=default,Hora=TimeSpan.FromHours(9)}),"reserva fecha inválida rechazada");
Check(!Valid(new ReservationForm{SucursalId=1,EmpleadoId=1,OfertaId=1,Fecha=new(2027,1,1),Hora=TimeSpan.FromHours(25)}),"reserva hora fuera de rango rechazada");
Check(Valid(new ReservationForm{SucursalId=1,EmpleadoId=1,OfertaId=1,Fecha=new(2027,1,1),Hora=TimeSpan.FromHours(10)}),"reserva válida admitida");
Check(!Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = -16.5m }), "coordenada incompleta latitud rechazada");
Check(!Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Longitud = -68.15m }), "coordenada incompleta longitud rechazada");
Check(Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = -16.5m, Longitud = -68.15m }), "coordenadas completas válidas");
Check(Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = -90m, Longitud = -180m }), "límites geográficos mínimos admitidos");
Check(Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = 90m, Longitud = 180m }), "límites geográficos máximos admitidos");
Check(!Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = -90.0000001m, Longitud = 0m }), "latitud inferior al rango rechazada");
Check(!Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = 90.0000001m, Longitud = 0m }), "latitud superior al rango rechazada");
Check(!Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = 0m, Longitud = -180.0000001m }), "longitud inferior al rango rechazada");
Check(!Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir", Latitud = 0m, Longitud = 180.0000001m }), "longitud superior al rango rechazada");
Check(Valid(new SucursalForm { Nombre = "Test", Direccion = "Dir" }), "sucursal sin coordenadas válida");
Check(CatalogService.HaversineKm(-16.5, -68.15, -16.5, -68.15) == 0, "haversine distancia idéntica cero");
Check(CatalogService.HaversineKm(-16.5, -68.15, -16.51, -68.15) > 1, "haversine distancia positiva");
Console.WriteLine($"Correctas {checks} comprobaciones de metadatos, bcrypt, validación y SQL filtrado. Sin escrituras ni conexión a BD.");
if (args.Contains("--database"))
{
    var config = new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build();
    var connection = config.GetConnectionString("HairFlow");
    if (string.IsNullOrWhiteSpace(connection)) { Console.WriteLine("BD NO VERIFICADA: ConnectionStrings:HairFlow no está configurada."); return; }
    try
    {
        using var live = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32))).Options);
        await live.Database.OpenConnectionAsync();
        await using var command = live.Database.GetDbConnection().CreateCommand();
        foreach (var entity in model.GetEntityTypes())
        {
            // Nombres exclusivamente del modelo contrastado; no entradas de usuario.
            command.CommandText = "SELECT " + string.Join(",", entity.GetProperties().Select(p => "`" + p.GetColumnName() + "`")) + " FROM `" + entity.GetTableName() + "` LIMIT 0";
            await using var reader = await command.ExecuteReaderAsync();
        }
        Console.WriteLine("BD: 32 proyecciones de columnas reales ejecutadas en solo lectura. No acredita flujos de negocio.");
        Console.WriteLine("Usuarios activos reales: " + await live.Usuarios.CountAsync(u => u.Activo));
        var storedHashes = await live.Usuarios.Select(u => u.Contrasena).ToListAsync();
        Console.WriteLine("Hashes con formato bcrypt: " + storedHashes.Count(h => Regex.IsMatch(h, @"^\$2[aby]\$\d{2}\$[./A-Za-z0-9]{53}$")) + "/" + storedHashes.Count);
        var accounts = new AccountService(live, verifier);
        foreach (var role in AccountService.Roles)
        {
            var ids = await (from ur in live.Usuarioroles join r in live.Roles on ur.IdRol equals r.IdRol where r.Nombre == role select ur.IdUsuario).ToListAsync();
            var sample = await live.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Activo && ids.Contains(u.IdUsuario));
            var principal = sample is null ? null : await accounts.PrincipalAsync(sample, default);
            Console.WriteLine($"Rol {role}: {ids.Count} asignaciones; principal real {(principal?.IsInRole(role) == true ? "correcto" : "sin cuenta activa verificable")}");
            var email = config[$"Verification:{role}:Email"];
            var password = config[$"Verification:{role}:Password"];
            if (email is not null && password is not null)
            {
                var authenticated = await accounts.AuthenticateAsync(email, password, default);
                var signedPrincipal = authenticated is null ? null : await accounts.PrincipalAsync(authenticated, default);
                Console.WriteLine($"Login bcrypt real {role}: {(signedPrincipal?.IsInRole(role) == true ? "CORRECTO" : "FALLO")}");
            }
            else Console.WriteLine($"Login bcrypt real {role}: NO VERIFICADO (credencial de prueba local ausente)");
        }
        command.CommandText = "SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name LIKE 'bddtproy%test%' AND schema_name <> DATABASE()";
        Console.WriteLine("Esquemas candidatos de prueba existentes: " + await command.ExecuteScalarAsync());
        Console.WriteLine("Conexión HairFlowTests configurada: " + !string.IsNullOrWhiteSpace(config.GetConnectionString("HairFlowTests")));
        var liveCatalog = new CatalogService(live);
        var results = await liveCatalog.Query(new SearchForm()).Take(12).ToListAsync();
        Console.WriteLine("Catálogo real: " + results.Count + " negocios leídos");
        await liveCatalog.Query(new SearchForm { Texto = "a", Ubicacion = "La Paz", Servicio = "corte", Minima = 1 }).Take(12).ToListAsync();
        foreach (var result in results) { if (await liveCatalog.DetailsAsync(result.Id, default) is null) throw new Exception("Detalle público inconsistente"); }
        Console.WriteLine("Filtros y detalles de catálogo: consultas reales correctas");
        var mapBranches = await liveCatalog.GetMapBranchesAsync(new MapFilterForm(), default);
        Console.WriteLine($"Mapa real: {mapBranches.Count} sucursales leídas ({mapBranches.Count(b => b.TieneCoordenadas)} con coordenadas, {mapBranches.Count(b => !b.TieneCoordenadas)} sin coordenadas)");
        var mapServices = await liveCatalog.GetActiveServiceNamesAsync(default);
        Console.WriteLine($"Servicios activos para filtro de mapa: {mapServices.Count}");
        var publicCatalogCtrl = new CatalogController(liveCatalog);
        if (await publicCatalogCtrl.Mapa(new MapFilterForm(), default) is not ViewResult) throw new Exception("Vista de mapa no disponible");
        if (await publicCatalogCtrl.MapData(new MapFilterForm(), default) is not JsonResult) throw new Exception("Endpoint MapData no disponible");
        var liveManagement = new ManagementAccess(live, TimeProvider.System);
        foreach (var role in AccountService.Roles)
        {
            var user = await (from u in live.Usuarios join ur in live.Usuarioroles on u.IdUsuario equals ur.IdUsuario join r in live.Roles on ur.IdRol equals r.IdRol where r.Nombre == role && u.Activo select u).FirstOrDefaultAsync();
            if (user is null) continue;
            var principal = await accounts.PrincipalAsync(user, default);
            if (principal is null) continue;
            var businesses = await liveManagement.Businesses(principal).AsNoTracking().ToListAsync();
            if (businesses.Any(b => b.IdPropietario != user.IdUsuario)) throw new Exception("Fuga de propiedad");
            var branches = await liveManagement.Branches(principal).AsNoTracking().ToListAsync();
            Console.WriteLine($"Alcance real {role}: {businesses.Count} negocios propios, {branches.Count} sucursales autorizadas");
            T As<T>(T controller) where T : Controller { controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }; return controller; }
            if (await As(new ProfileController(live)).Index(default) is not ViewResult) throw new Exception("Perfil real no disponible");
            if (await As(new DashboardController(new ResourceAccessService(live, TimeProvider.System))).Index(role, 1, default) is not ViewResult) throw new Exception("Panel real no disponible");
            var liveAvailability = new AvailabilityService(live, TimeProvider.System);
            var liveAccess = new ResourceAccessService(live, TimeProvider.System);
            var liveReservation = new ReservationService(live, liveAvailability, liveAccess, liveManagement, TimeProvider.System);
            var reservasCtrl = As(new ReservasController(live, liveReservation, liveAvailability, liveAccess));
            if (await reservasCtrl.Index(new ReservationList(), role, default) is not ViewResult) throw new Exception("Listado de reservas real no disponible");
            if (role == "cliente" && await reservasCtrl.Create(null, null, null, null, null, default) is not ViewResult) throw new Exception("Formulario de creación de reservas no disponible");
            var sampleCita = await liveReservation.Visible(principal).FirstOrDefaultAsync();
            if (sampleCita is not null && await reservasCtrl.Details(sampleCita.IdCita, default) is not ViewResult) throw new Exception("Detalle de reserva real no disponible");
            foreach (var business in businesses)
            {
                if (await As(new BarberiasController(live, liveManagement)).Details(business.IdBarberia, default) is not ViewResult) throw new Exception("Detalle de negocio no disponible");
                var catalogService = await live.Servicios.FirstOrDefaultAsync(s => s.IdBarberia == business.IdBarberia);
                if (catalogService is not null && await As(new ServiciosController(live, liveManagement)).Edit(catalogService.IdServicio, default) is not ViewResult) throw new Exception("Formulario de servicio no disponible");
            }
            foreach (var branch in branches)
            {
                if(await As(new EmpleadosController(live,liveManagement)).Index(branch.IdSucursal,default) is not ViewResult)throw new Exception("Listado de empleados autorizado no disponible");
                foreach(var e in await live.Empleados.AsNoTracking().Where(e=>e.IdSucursal==branch.IdSucursal).ToListAsync())
                {
                    if(await As(new AgendaController(live,liveManagement)).Index(e.IdEmpleado,default) is not ViewResult)throw new Exception("Agenda autorizada no disponible");
                    if(await As(new HabilidadesController(live,liveManagement)).Index(e.IdEmpleado,default) is not ViewResult)throw new Exception("Habilidades autorizadas no disponibles");
                }
                if (await As(new SucursalesController(live, liveManagement)).Details(branch.IdSucursal, default) is not ViewResult) throw new Exception("Detalle de sucursal no disponible");
                if (await As(new OfertasController(live, liveManagement)).Edit(branch.IdSucursal, null, default) is not ViewResult) throw new Exception("Formulario de oferta no disponible");
            }
            var otherBusiness = await live.Barberias.AsNoTracking().FirstOrDefaultAsync(b => b.IdPropietario != user.IdUsuario);
            if (otherBusiness is not null && await As(new BarberiasController(live, liveManagement)).Details(otherBusiness.IdBarberia, default) is not NotFoundResult) throw new Exception("ID ajeno accesible");
            Console.WriteLine($"Controladores GET con datos reales {role}: perfil/panel/catálogo autorizado correctos; ID de negocio ajeno rechazado");

            var oldHash = user.Contrasena;
            if (await accounts.AuthenticateAsync(user.Correo, Guid.NewGuid().ToString("N"), default) is not null) throw new Exception("Contraseña incorrecta aceptada");
            if (await live.Usuarios.AsNoTracking().Where(u => u.IdUsuario == user.IdUsuario).Select(u => u.Contrasena).SingleAsync() != oldHash) throw new Exception("Hash alterado");
        }
        var availability=new AvailabilityService(live,TimeProvider.System);
        var sampleOffer=await live.Sucursalservicios.AsNoTracking().FirstOrDefaultAsync(o=>o.Activo);
        if(sampleOffer is not null)
        {
            var employee=await live.Empleados.AsNoTracking().FirstOrDefaultAsync(e=>e.IdSucursal==sampleOffer.IdSucursal&&e.Activo);
            if(employee is not null){await availability.FindAsync(sampleOffer.IdSucursal,employee.IdEmpleado,sampleOffer.IdSucursalServicio,DateOnly.FromDateTime(DateTime.Today.AddDays(1)),default);Console.WriteLine("Disponibilidad: consulta real ejecutada sin escrituras");}
        }
        Console.WriteLine("Rechazo de contraseña incorrecta y conservación de hashes: correcto; éxito con contraseñas reales sigue pendiente");


    }
    catch (Exception ex) when (DatabaseErrors.IsDataFailure(ex) || ex is ArgumentException) { Console.WriteLine("BD NO VERIFICADA: conexión o esquema no disponible; revisar configuración local sin publicar secretos."); Environment.ExitCode = 1; }
}

if (args.Contains("--crud"))
    await CrudChecks.RunAsync(new ConfigurationBuilder().AddUserSecrets("HairFlow-Local-Development").AddEnvironmentVariables().Build());

internal sealed class AuditDatabaseException : System.Data.Common.DbException { }
