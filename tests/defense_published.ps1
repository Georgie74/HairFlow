param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSCommandPath)
$app=Join-Path $root 'artifacts\HairFlow-Defensa-Windows-x64-20261123\app'
$secretFile=Join-Path $env:APPDATA 'Microsoft\UserSecrets\HairFlow-Local-Development\secrets.json'
$config=Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
[string]$connection=$config.'ConnectionStrings:HairFlow'
if([string]::IsNullOrWhiteSpace($connection)) { throw 'Sin conexion normal' }
$process=$null
try {
 $start=New-Object Diagnostics.ProcessStartInfo
 $start.FileName=Join-Path $app 'HairFlow.exe'; $start.WorkingDirectory=$app
 $start.UseShellExecute=$false; $start.CreateNoWindow=$true
 $start.RedirectStandardOutput=$true; $start.RedirectStandardError=$true
 $start.EnvironmentVariables['ASPNETCORE_ENVIRONMENT']='Production'
 $start.EnvironmentVariables['DOTNET_ENVIRONMENT']='Production'
 $start.EnvironmentVariables['ConnectionStrings__HairFlow']=$connection
 $start.EnvironmentVariables['Kestrel__Endpoints__Https__Url']='https://localhost:7249'
 $start.EnvironmentVariables['Kestrel__Endpoints__Https__Certificate__Subject']='localhost'
 $start.EnvironmentVariables['Kestrel__Endpoints__Https__Certificate__Store']='My'
 $start.EnvironmentVariables['Kestrel__Endpoints__Https__Certificate__Location']='CurrentUser'
 $start.EnvironmentVariables['Kestrel__Endpoints__Https__Certificate__AllowInvalid']='true'
 $process=New-Object Diagnostics.Process; $process.StartInfo=$start
 [void]$process.Start(); $stdout=$process.StandardOutput.ReadToEndAsync(); $stderr=$process.StandardError.ReadToEndAsync()
 $ready=$false
 for($i=0;$i -lt 30;$i++) {
   if($process.HasExited) { throw 'Publicacion termino antes del arranque. Revisar certificado/configuracion.' }
   $tcp=New-Object Net.Sockets.TcpClient
   try { $tcp.Connect('localhost',7249); $ready=$true } catch {} finally {$tcp.Dispose()}
   if($ready) {break}; Start-Sleep -Milliseconds 500
 }
 if(!$ready){throw 'Puerto HTTPS no disponible'}
 $accounts=@(Import-Clixml (Join-Path $env:LOCALAPPDATA 'HairFlow\Demo-20261123\credenciales.xml') | ForEach-Object { @{role=$_.Rol;email=$_.Credencial.UserName;password=$_.Credencial.GetNetworkCredential().Password} })
 $runner=New-Object Diagnostics.ProcessStartInfo
 $runner.FileName='python'; $runner.Arguments='tests/defense_published_http.py'; $runner.WorkingDirectory=$root
 $runner.UseShellExecute=$false; $runner.CreateNoWindow=$true; $runner.RedirectStandardInput=$true
 $test=New-Object Diagnostics.Process; $test.StartInfo=$runner; [void]$test.Start()
 $test.StandardInput.Write(($accounts | ConvertTo-Json -Compress)); $test.StandardInput.Close(); $test.WaitForExit()
 if($test.ExitCode -ne 0){throw 'Fallo HTTP; evidencia agregada guardada sin datos personales.'}
 Write-Host 'Publicacion autocontenida Production verificada. Se cierra solo el proceso temporal.'
} finally {
 if($null -ne $process -and !$process.HasExited) { $process.Kill(); $process.WaitForExit() }
 $connection=$null; $accounts=$null
}
