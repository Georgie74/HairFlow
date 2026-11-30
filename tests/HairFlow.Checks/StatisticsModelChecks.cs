using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

internal static class StatisticsModelChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Modelos Prob/Est: " + name);
            checks++;
        }
        bool Near(decimal? actual, decimal expected)
            => actual.HasValue && Math.Abs(actual.Value - expected) < 0.00000000000000000000000001m;

        var facts = new AppointmentFact[]
        {
            new(1, "Corte A", 9, "cancelada", 10),
            new(1, "Corte A", 9, "cancelada", 10),
            new(1, "Corte A", 10, "completada", 10),
            new(2, "Corte B", 11, "cancelada", 10),
            new(2, "Corte B", 11, "completada", 10),
            new(2, "Corte B", 12, "completada", 10),
            new(2, "Corte B", 12, "completada", 10),
            new(3, "Corte pendiente", 13, "pendiente", 10),
            new(3, "Corte pendiente", 13, "confirmada", 10)
        };
        var report = StatisticsService.Calculate(facts);
        Check(report.Resueltas == 7 && report.Canceladas == 3 && report.NoResueltas == 2,
            "población resuelta excluye pendientes y confirmadas");
        Check(report.ProbabilidadesPorServicio.Count == 2 &&
              report.ProbabilidadesPorServicio.Sum(row => row.Resueltas) == 7,
            "servicios por IdServicio forman partición exhaustiva y excluyente");
        var serviceA = report.ProbabilidadesPorServicio.Single(row => row.ServicioId == 1);
        var serviceB = report.ProbabilidadesPorServicio.Single(row => row.ServicioId == 2);
        Check(Near(serviceA.CancelacionCondicional, 2m / 3m) &&
              Near(serviceA.ProbabilidadServicio, 3m / 7m) &&
              Near(serviceA.ServicioDadoCancelacion, 2m / 3m),
            "condicional y Bayes conocidos para servicio A");
        Check(Near(serviceB.CancelacionCondicional, .25m) &&
              Near(serviceB.ProbabilidadServicio, 4m / 7m) &&
              Near(serviceB.ServicioDadoCancelacion, 1m / 3m),
            "condicional y Bayes conocidos para servicio B");
        Check(Near(report.ProbabilidadesPorServicio.Sum(row => row.ProbabilidadServicio), 1m) &&
              Near(report.ProbabilidadesPorServicio.Sum(row => row.ServicioDadoCancelacion), 1m),
            "prior y posteriores suman uno en sus universos");
        Check(serviceA.ProcedimientoBayes.Formula.Contains("P(Bⱼ | A)", StringComparison.Ordinal) &&
              serviceA.ProcedimientoBayes.Sustitucion.Contains("2/3", StringComparison.Ordinal),
            "procedimiento Bayes documenta fórmula y sustitución");

        var noCancellation = StatisticsService.Calculate([
            new(1, "A", 9, "completada", 10),
            new(2, "B", 9, "completada", 10)
        ]);
        Check(noCancellation.Cancelacion == 0m &&
              noCancellation.ProbabilidadesPorServicio.All(row => row.CancelacionCondicional == 0m &&
                  row.ServicioDadoCancelacion is null),
            "Bayes no calculable cuando P(cancelada)=0");
        var noResolved = StatisticsService.Calculate([new(1, "A", 9, "pendiente", 10)]);
        Check(noResolved.Cancelacion is null && noResolved.ProbabilidadesPorServicio.Count == 0,
            "probabilidades no calculables sin citas resueltas");

        var binomial = StatisticsService.CalculateBinomial(4, 2, 4, 1);
        Check(binomial.ProbabilidadEmpirica == .25m &&
              Math.Abs(binomial.Probabilidad!.Value - .2109375d) < 1e-14,
            "P(X=2) conocida para n=4 y p=0.25");
        Check(binomial.Procedimiento.Formula.Contains("C(n,k)", StringComparison.Ordinal) &&
              binomial.Procedimiento.Sustitucion.Contains("C(4,2)", StringComparison.Ordinal),
            "procedimiento binomial incluye fórmula y sustitución");
        Check(StatisticsService.CalculateBinomial(4, 0, 5, 0).Probabilidad == 1d &&
              StatisticsService.CalculateBinomial(4, 1, 5, 0).Probabilidad == 0d,
            "binomial con p=0");
        Check(StatisticsService.CalculateBinomial(4, 4, 5, 5).Probabilidad == 1d &&
              StatisticsService.CalculateBinomial(4, 3, 5, 5).Probabilidad == 0d,
            "binomial con p=1");
        Check(StatisticsService.CalculateBinomial(4, 2, 0, 0).Probabilidad is null &&
              StatisticsService.CalculateBinomial(4, 2, 0, 0).Procedimiento.Resultado.StartsWith("No calculable", StringComparison.Ordinal),
            "binomial sin denominador no inventa probabilidad");
        Check(Throws<ArgumentOutOfRangeException>(() => StatisticsService.CalculateBinomial(0, 0, 2, 1)) &&
              Throws<ArgumentOutOfRangeException>(() => StatisticsService.CalculateBinomial(4, 5, 2, 1)),
            "binomial rechaza n/k fuera de rango");

        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Falta ConnectionStrings:HairFlowTests para las pruebas de autorización.");
        var target = new MySqlConnectionStringBuilder(connection);
        var live = new MySqlConnectionStringBuilder(config.GetConnectionString("HairFlow") ?? "");
        if (!string.Equals(target.Database, "bddtproy_test", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(target.Database, live.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pruebas estadísticas rechazadas: destino distinto de bddtproy_test.");

        var dbOptions = new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)))
            .Options;
        await using var db = new HairFlowContext(dbOptions);
        await db.Database.OpenConnectionAsync();
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "SELECT DATABASE()";
            if (!string.Equals(Convert.ToString(await command.ExecuteScalarAsync()), "bddtproy_test", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("DATABASE() no coincide con bddtproy_test.");
            command.CommandText = "SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'";
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0)
                throw new InvalidOperationException("Se detectaron cuentas fuera del dominio sintético.");
            Console.WriteLine("Preflight Prob/Est: DATABASE()=bddtproy_test; solo lectura.");
        }

        var accounts = new AccountService(db, new PasswordVerifier());
        var service = new StatisticsService(db, accounts, new ManagementAccess(db, TimeProvider.System), TimeProvider.System);
        var owner = await (from user in db.Usuarios
                           join assignment in db.Usuarioroles on user.IdUsuario equals assignment.IdUsuario
                           join role in db.Roles on assignment.IdRol equals role.IdRol
                           where user.Activo && role.Nombre == "propietario" &&
                                 db.Barberias.Any(shop => shop.IdPropietario == user.IdUsuario &&
                                     db.Sucursales.Any(branch => branch.IdBarberia == shop.IdBarberia))
                           select user).FirstAsync();
        var principal = (await accounts.PrincipalAsync(owner, default))!;
        var shop = await db.Barberias.FirstAsync(item => item.IdPropietario == owner.IdUsuario);
        var branch = await db.Sucursales.FirstAsync(item => item.IdBarberia == shop.IdBarberia);
        var yesterday = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/La_Paz").DateTime).AddDays(-1);
        var filter = new StatisticsFilter
        {
            BarberiaId = shop.IdBarberia,
            SucursalId = branch.IdSucursal,
            Desde = yesterday.AddDays(-29),
            Hasta = yesterday
        };
        var authorized = await service.QueryAsync(principal, filter, default, 4, 2);
        Check(authorized?.Reporte is not null && authorized.Binomial is not null &&
              authorized.N == 4 && authorized.K == 2,
            "propietario autorizado conserva filtros al calcular modelos");
        var expectedResolved = await db.Citas.CountAsync(c =>
            c.Fecha >= filter.Desde!.Value && c.Fecha <= filter.Hasta!.Value &&
            (c.Estado == "cancelada" || c.Estado == "completada") &&
            db.Sucursalservicios.Any(offer => offer.IdSucursalServicio == c.IdSucursalServicio &&
                offer.IdSucursal == branch.IdSucursal));
        Check(authorized!.Reporte!.Resueltas == expectedResolved &&
              authorized.Reporte.ProbabilidadesPorServicio.Sum(row => row.Resueltas) == expectedResolved,
            "partición y denominador conservan sucursal/fechas autorizadas");
        var invalid = await service.QueryAsync(principal, filter, default, 0, 0);
        Check(invalid?.ErrorBinomial is not null && invalid.Reporte is not null,
            "n/k inválidos no alteran estadísticas descriptivas");
        var client = await (from user in db.Usuarios
                            join assignment in db.Usuarioroles on user.IdUsuario equals assignment.IdUsuario
                            join role in db.Roles on assignment.IdRol equals role.IdRol
                            where user.Activo && role.Nombre == "cliente" &&
                                  !db.Barberias.Any(shop => shop.IdPropietario == user.IdUsuario)
                            select user).FirstAsync();
        var forged = (await accounts.PrincipalAsync(client, default))!;
        ((ClaimsIdentity)forged.Identity!).AddClaim(new(ClaimTypes.Role, "propietario"));
        ((ClaimsIdentity)forged.Identity!).AddClaim(new("permission", "administrarBarberias"));
        Check(await service.QueryAsync(forged, filter, default, 4, 2) is null,
            "rol falsificado no accede a probabilidades ni datos");
        Check(await service.QueryAsync(new ClaimsPrincipal(new ClaimsIdentity()), filter, default, 4, 2) is null,
            "anónimo no accede a probabilidades");

        Console.WriteLine($"Modelos Prob/Est: {checks} comprobaciones aprobadas; sin escrituras.");

        static bool Throws<TException>(Action action) where TException : Exception
        {
            try { action(); return false; }
            catch (TException) { return true; }
        }
    }
}
