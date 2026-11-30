using HairFlow.Data;
using HairFlow.Services;
using HairFlow.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using MySqlConnector;
using PdfSharp.Pdf.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

internal static class PaymentReceiptChecks
{
    public static async Task RunAsync(IConfiguration config)
    {
        var connection = config.GetConnectionString("HairFlowTests");
        if (string.IsNullOrEmpty(connection) || new MySqlConnectionStringBuilder(connection).Database != "bddtproy_test") throw new Exception("Destino rechazado.");
        await using var db = new HairFlowContext(new DbContextOptionsBuilder<HairFlowContext>().UseMySql(connection,new MariaDbServerVersion(new Version(10,4,32))).Options);
        await db.Database.OpenConnectionAsync();
        await using(var cmd=db.Database.GetDbConnection().CreateCommand())
        {
            cmd.CommandText="SELECT DATABASE()";
            if(Convert.ToString(await cmd.ExecuteScalarAsync())!="bddtproy_test")throw new Exception("Destino rechazado.");
            cmd.CommandText="SELECT COUNT(*) FROM usuarios WHERE correo NOT LIKE '%@example.test'";
            if(Convert.ToInt32(await cmd.ExecuteScalarAsync())!=0)throw new Exception("Datos no sintéticos.");
        }
        var client=await db.Usuarios.Where(u=>u.Correo.StartsWith("hf-pay-") && u.Correo.EndsWith("-client@example.test") && db.Citas.Any(c=>c.IdUsuario==u.IdUsuario && db.Pagos.Any(p=>p.IdCita==c.IdCita && p.Estado=="confirmado"))).OrderByDescending(u=>u.IdUsuario).FirstAsync();
        var prefix=client.Correo[..client.Correo.LastIndexOf("-client@")];
        var users=await db.Usuarios.Where(u=>u.Correo.StartsWith(prefix+"-")).ToDictionaryAsync(u=>u.Correo[(prefix.Length+1)..u.Correo.IndexOf('@')]);
        var roles=await db.Roles.ToDictionaryAsync(r=>r.Nombre,r=>r.IdRol);
        // Restore only these existing synthetic fixture operators for receipt-specific permission checks.
        var owner=users["owner"]; var manager=users["manager"];
        if(!await db.Usuarioroles.AnyAsync(r=>r.IdUsuario==owner.IdUsuario && r.IdRol==roles["propietario"]))
            db.Usuarioroles.Add(new(){IdUsuario=owner.IdUsuario,IdRol=roles["propietario"]});
        var assignment=await db.Encargadossucursal.SingleAsync(a=>a.IdUsuario==manager.IdUsuario);
        assignment.Activo=true; await db.SaveChangesAsync();
        var accounts=new AccountService(db,new PasswordVerifier());
        var payments=new PaymentService(db,accounts,new(db,TimeProvider.System),new(db,TimeProvider.System),TimeProvider.System);
        var receipts=new PaymentReceiptService(db,payments);
        var paymentEmail=new PaymentEmailService(db,payments,receipts,
            new SmtpPaymentEmailTransport(Options.Create(new PaymentSmtpOptions())),
            NullLogger<PaymentEmailService>.Instance);
        async Task<ClaimsPrincipal> Principal(string key)=> (await accounts.PrincipalAsync(users[key],default))!;
        async Task<IActionResult> Download(string key,int appointment,int payment)
        {
            var controller=new PagosController(payments,paymentEmail){ControllerContext=new(){HttpContext=new DefaultHttpContext{User=await Principal(key)}}};
            return await controller.Comprobante(appointment,payment,receipts,default);
        }
        var rows=await db.Pagos.AsNoTracking().Where(p=>db.Citas.Any(c=>c.IdCita==p.IdCita && c.IdUsuario==client.IdUsuario)).ToListAsync();
        var confirmed=rows.First(p=>p.Estado=="confirmado");
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name); checks++; Console.WriteLine("OK "+name);}
        foreach(var key in new[]{"client","owner","manager"})
        {
            var result=await Download(key,confirmed.IdCita,confirmed.IdPago);
            Check(result is FileContentResult {ContentType:"application/pdf"},"descarga "+key);
            var file=(FileContentResult)result;
            using var pdf=PdfReader.Open(new MemoryStream(file.FileContents),PdfDocumentOpenMode.Import);
            Check(pdf.PageCount>0 && file.FileDownloadName==$"HairFlow-comprobante-{confirmed.IdPago}.pdf","PDF válido y nombre seguro");
            if(key=="client")await File.WriteAllBytesAsync(Path.Combine(Path.GetTempPath(),"HairFlow-receipt-check.pdf"),file.FileContents);
        }
        foreach(var key in new[]{"client2","other","employee"})
            Check(await Download(key,confirmed.IdCita,confirmed.IdPago) is NotFoundResult or ForbidResult,"denegado "+key);
        foreach(var state in new[]{"pendiente","anulado","devuelto"})
        {
            var row=rows.First(p=>p.Estado==state);
            Check(await Download("client",row.IdCita,row.IdPago) is NotFoundResult,"sin PDF "+state);
        }
        var another=rows.First(p=>p.IdCita!=confirmed.IdCita);
        Check(await Download("client",another.IdCita,confirmed.IdPago) is NotFoundResult,"IDs mezclados");
        Check(await Download("client",confirmed.IdCita,int.MaxValue) is NotFoundResult,"pago inexistente");
        var outside=rows.First(p=>db.Citas.Any(c=>c.IdCita==p.IdCita && db.Sucursalservicios.Any(o=>o.IdSucursalServicio==c.IdSucursalServicio && o.IdSucursal!=assignment.IdSucursal)));
        Check(await Download("manager",outside.IdCita,outside.IdPago) is NotFoundResult,"encargado fuera de sucursal");
        Check(await receipts.GenerateAsync(new ClaimsPrincipal(new ClaimsIdentity()),confirmed.IdCita,confirmed.IdPago,default) is null,"anónimo sin PDF");
        Console.WriteLine($"Comprobantes: {checks} comprobaciones aprobadas; bddtproy_test; PDF temporal generado.");
    }
}
