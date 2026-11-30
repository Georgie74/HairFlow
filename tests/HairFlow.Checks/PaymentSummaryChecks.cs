using HairFlow.Data;
using HairFlow.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using System.Security.Claims;

internal static class PaymentSummaryChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrEmpty(connection) || new MySqlConnectionStringBuilder(connection).Database != "bddtproy_test")
            throw new Exception("Se requiere bddtproy_test.");
        await using var db = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>()
            .UseMySql(connection, new MariaDbServerVersion(new Version(10,4,32))).Options);
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT DATABASE()";
        if (Convert.ToString(await command.ExecuteScalarAsync()) != "bddtproy_test") throw new Exception("Destino rechazado.");
        var accounts = new AccountService(db,new PasswordVerifier());
        var access = new ResourceAccessService(db,TimeProvider.System);
        var service = new PaymentService(db,accounts,access,new(db,TimeProvider.System),TimeProvider.System);
        var appointments = await db.Citas.AsNoTracking().Where(c => db.Usuarios.Any(u => u.IdUsuario == c.IdUsuario && u.Correo.StartsWith("hf-pay-")))
            .OrderByDescending(c => c.IdCita).Take(27).ToListAsync();
        int checks=0, allowed=0, denied=0; bool pending=false, confirmed=false, empty=false;
        void Check(bool ok) { if(!ok) throw new Exception("Resumen financiero incorrecto."); checks++; }
        foreach(var cita in appointments)
        {
            var customer = await db.Usuarios.AsNoTracking().SingleAsync(u=>u.IdUsuario==cita.IdUsuario);
            var prefix = customer.Correo[..customer.Correo.LastIndexOf("-client@")];
            var users = await db.Usuarios.AsNoTracking().Where(u=>u.Correo.StartsWith(prefix)).ToListAsync();
            var payments = await db.Pagos.AsNoTracking().Where(p=>p.IdCita==cita.IdCita).ToListAsync();
            pending |= payments.Any(p=>p.Estado=="pendiente"); confirmed |= payments.Any(p=>p.Estado=="confirmado"); empty |= payments.Count==0;
            foreach(var user in users)
            {
                var principal = await accounts.PrincipalAsync(user,default);
                if(principal is null) principal = new ClaimsPrincipal(new ClaimsIdentity());
                var can = principal.IsInRole("cliente") && user.IdUsuario==cita.IdUsuario ||
                    principal.HasClaim("permission","registrarPagos") &&
                    (await access.Appointments(principal,"propietario").AnyAsync(c=>c.IdCita==cita.IdCita) ||
                     await access.Appointments(principal,"encargado").AnyAsync(c=>c.IdCita==cita.IdCita));
                var summary = await service.SummaryAsync(principal,cita.IdCita,default);
                Check((summary is not null)==can);
                if(summary is null) { denied++; continue; }
                allowed++;
                Check(summary.PrecioReservado==cita.PrecioReservado);
                var total=payments.Where(p=>p.Estado=="confirmado").Sum(p=>p.Monto);
                Check(summary.TotalConfirmado==total && summary.SaldoPendiente==cita.PrecioReservado-total);
                Check(summary.Pagos.Select(p=>p.IdPago).SequenceEqual(payments.OrderBy(p=>p.IdPago).Select(p=>p.IdPago)));
                Check(await service.SummaryAsync(principal,int.MaxValue,default) is null);
            }
        }
        Check(pending && confirmed && empty && allowed>0 && denied>0);
        Console.WriteLine($"Resumen: {checks} comprobaciones aprobadas; {allowed} accesos autorizados, {denied} denegados; pendientes, confirmados y citas sin pagos. Solo lectura en bddtproy_test.");
    }
}
