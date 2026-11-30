using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

internal static class LogicalHttpChecks
{
    public static string? VisualDirectory { get; private set; }
    private static async Task Snapshot(string name,string html)
    {
        VisualDirectory ??= Path.Combine(Path.GetTempPath(),"HairFlow-bajas-visual-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(VisualDirectory);
        var css=new Uri(Path.Combine(Directory.GetCurrentDirectory(),"wwwroot","css")+Path.DirectorySeparatorChar).AbsoluteUri;
        html=html.Replace("href=\"/css/","href=\""+css);
        html=Regex.Replace(html,"(name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*", "$1REMOVED");
        html=html.Replace("</body>","<script>window.addEventListener('load',()=>{document.documentElement.dataset.viewport=innerWidth;document.documentElement.dataset.scroll=document.documentElement.scrollWidth;});</script></body>");
        await File.WriteAllTextAsync(Path.Combine(VisualDirectory,name+".html"),html);
    }
    public static async Task RunAsync(string connection,string ownerEmail,string clientEmail,string password,int linkId,Action<bool,string> check)
    {
        if(new MySqlConnector.MySqlConnectionStringBuilder(connection).Database!="hairflow_bajas_test_20261123")throw new Exception("Destino HTTP rechazado.");
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        var start=new ProcessStartInfo("dotnet"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Directory.GetCurrentDirectory(),RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"HairFlow.dll"));start.ArgumentList.Add("--urls");start.ArgumentList.Add($"https://localhost:{port}");
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";
        start.Environment["ConnectionStrings__HairFlow"]=connection;
        start.Environment["PaymentEmail__Smtp__Host"]="";
        using var process=Process.Start(start)!;
        var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        HttpClient Client()=>new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new(),ServerCertificateCustomValidationCallback=(request,_,_,_)=>request.RequestUri?.IsLoopback==true}){BaseAddress=new Uri($"https://localhost:{port}"),Timeout=TimeSpan.FromSeconds(15)};
        static string Token(string html)
        {
            var m=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            if(!m.Success)throw new Exception("No se obtuvo token antiforgery.");return WebUtility.HtmlDecode(m.Groups[1].Value);
        }
        try
        {
            using var owner=Client(); bool ready=false;
            for(int i=0;i<40;i++)
            {
                if(process.HasExited)throw new Exception("No inició la instancia HTTPS aislada; no se muestran sus logs.");
                try{using var r=await owner.GetAsync("/Account/Login");if(r.StatusCode==HttpStatusCode.OK){ready=true;break;}}catch(HttpRequestException){}
                await Task.Delay(250);
            }
            check(ready,"Instancia HTTPS aislada disponible");
            async Task Login(HttpClient client,string email)
            {
                string token=Token(await client.GetStringAsync("/Account/Login"));
                using var response=await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Correo",email},{"Contrasena",password},{"__RequestVerificationToken",token}}));
                check(response.StatusCode==HttpStatusCode.Redirect,"Login HTTPS sintético");
            }
            await Login(owner,ownerEmail);
            using(var index=await owner.GetAsync("/Bajas?tipo=habilidades"))
            {check(index.StatusCode==HttpStatusCode.OK,"Listado MVC autorizado");await Snapshot("index",await index.Content.ReadAsStringAsync());}
            string url=$"/Bajas/Cambiar?tipo=habilidades&id={linkId}";
            var html=await owner.GetStringAsync(url);await Snapshot("confirmar",html);string token=Token(html);
            var form=new Dictionary<string,string>{{"Tipo","habilidades"},{"Id",linkId.ToString()},{"Activo","false"},{"EstadoAnterior","true"},{"Motivo","Prueba HTTPS"}};
            using(var bad=await owner.PostAsync("/Bajas/Cambiar",new FormUrlEncodedContent(form)))check(bad.StatusCode==HttpStatusCode.BadRequest,"POST sin antiforgery rechazado");
            form["__RequestVerificationToken"]=token;
            using(var changed=await owner.PostAsync("/Bajas/Cambiar",new FormUrlEncodedContent(form)))check(changed.StatusCode==HttpStatusCode.Redirect,"Baja MVC redirige tras guardar");
            html=await owner.GetStringAsync(url);form["__RequestVerificationToken"]=Token(html);form["Activo"]="true";form["EstadoAnterior"]="false";
            using(var changed=await owner.PostAsync("/Bajas/Cambiar",new FormUrlEncodedContent(form)))check(changed.StatusCode==HttpStatusCode.Redirect,"Reactivación MVC redirige tras guardar");
            using var stranger=Client();await Login(stranger,clientEmail);
            using(var denied=await stranger.GetAsync(url))check(denied.StatusCode==HttpStatusCode.NotFound,"Identificador ajeno denegado por HTTP");
        }
        finally
        {
            if(!process.HasExited)process.Kill(entireProcessTree:true);
            await process.WaitForExitAsync();await output;await error;
        }
    }
}
