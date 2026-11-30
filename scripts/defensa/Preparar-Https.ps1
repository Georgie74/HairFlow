param()
$ErrorActionPreference = 'Stop'
# Certificado NUEVO de esta laptop; no se distribuye ninguna clave privada.
$subject = 'CN=HairFlow Defensa Local'
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $subject -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date).AddDays(1) } | Select-Object -First 1
if ($null -eq $cert) {
    $cert = New-SelfSignedCertificate -Subject $subject -DnsName 'localhost' -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddMonths(3) -KeyExportPolicy NonExportable -FriendlyName 'HairFlow defensa local'
}
$store = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','CurrentUser')
try {
    $store.Open('ReadWrite')
    $public = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 -ArgumentList @(,$cert.RawData)
    $store.Add($public)
} finally { $store.Close() }
Write-Host 'HTTPS local preparado para este usuario Windows. No se exportaron claves privadas.'
