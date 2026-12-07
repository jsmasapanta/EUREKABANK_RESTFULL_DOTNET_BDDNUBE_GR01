# ===================================================================
#  Publica el CLIENTE WEB (ASP.NET Core .NET 8) en IIS, puerto 5088,
#  para que los demás equipos lo abran en http://IP-DE-LA-PC:5088
#  sin tener que dejar Visual Studio o "dotnet run" abiertos.
#
#  EJECUTAR COMO ADMINISTRADOR:
#    powershell -ExecutionPolicy Bypass -File ".\publicar_web_iis.ps1"
#
#  Requisitos: IIS (ya activado por 04. SERVIDOR\publicar_iis.ps1) y el
#  "ASP.NET Core Hosting Bundle" de .NET 8 (módulo AspNetCoreModuleV2).
#  El cliente web busca al servidor SOAP en ServidorSoap de appsettings.json
#  (por defecto 192.168.100.2:8088); también se cambia desde su login.
# ===================================================================

$ErrorActionPreference = 'Stop'
$Puerto   = 5088
$Sitio    = 'EUREKA_REST_WEB'
$Destino  = 'C:\inetpub\eureka_rest_web'
$Proyecto = Join-Path $PSScriptRoot 'EUREKA_RESTFUL_DOTNET_CLIWEB\EUREKA_RESTFUL_DOTNET_CLIWEB\EUREKA_RESTFUL_DOTNET_CLIWEB.csproj'
$Temporal = Join-Path $env:TEMP 'eureka_rest_web_publicado'

function Paso($texto) { Write-Host "`n>> $texto" -ForegroundColor Cyan }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw 'Abra la terminal COMO ADMINISTRADOR y vuelva a ejecutar el script.' }
if (-not (Test-Path 'C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll')) {
    throw 'Falta el "ASP.NET Core Hosting Bundle" de .NET 8 (https://dotnet.microsoft.com/download/dotnet/8.0). Instálelo y vuelva a ejecutar.'
}

# 1. Compilar y publicar en una carpeta temporal
Paso "1/5  Publicando el cliente web (Release)..."
if (Test-Path $Temporal) { Remove-Item $Temporal -Recurse -Force }
dotnet publish $Proyecto -c Release -o $Temporal --nologo
if ($LASTEXITCODE -ne 0) { throw 'No se pudo publicar el cliente web.' }

# 2. Detener el sitio (si existe) y copiar. Si ya había un appsettings.json en IIS se conserva,
#    porque ahí queda guardado el servidor que se eligió desde el login.
Paso "2/5  Copiando a $Destino..."
Import-Module WebAdministration
if (Test-Path "IIS:\Sites\$Sitio") { Stop-Website -Name $Sitio -ErrorAction SilentlyContinue }
if (Test-Path "IIS:\AppPools\$Sitio") { Stop-WebAppPool -Name $Sitio -ErrorAction SilentlyContinue; Start-Sleep -Seconds 2 }
New-Item -ItemType Directory -Force -Path $Destino | Out-Null
$excluir = @()
if (Test-Path (Join-Path $Destino 'appsettings.json')) { $excluir = @('/XF', 'appsettings.json') }
robocopy $Temporal $Destino /E /NFL /NDL /NJH /NJS /NP @excluir | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy falló (código $LASTEXITCODE)." }

# 3. Grupo de aplicaciones SIN código administrado (ASP.NET Core corre su propio proceso) y sitio en el 5088
Paso "3/5  Creando el sitio '$Sitio' en el puerto $Puerto..."
if (-not (Test-Path "IIS:\AppPools\$Sitio")) { New-WebAppPool -Name $Sitio | Out-Null }
Set-ItemProperty "IIS:\AppPools\$Sitio" -Name managedRuntimeVersion -Value ''
if (Test-Path "IIS:\Sites\$Sitio") { Remove-Website -Name $Sitio }
New-Website -Name $Sitio -Port $Puerto -PhysicalPath $Destino -ApplicationPool $Sitio | Out-Null
icacls $Destino /grant "IIS AppPool\$($Sitio):(OI)(CI)RX" /T /Q | Out-Null
# Permiso de escritura solo sobre appsettings.json: "Cambiar servidor" del login lo guarda ahí.
icacls (Join-Path $Destino 'appsettings.json') /grant "IIS AppPool\$($Sitio):M" /Q | Out-Null

# Mashup: la cámara (pago QR) y el GPS (mapa de agencias) del navegador solo funcionan en páginas https
# (o en localhost). Se agrega https en el 5443 con un certificado de prueba: el navegador mostrará un aviso
# la primera vez ("Configuración avanzada → Continuar"); después la cámara y la ubicación quedan permitidas.
$PuertoSeguro = 5443
$cert = Get-ChildItem Cert:\LocalMachine\My | Where-Object { $_.FriendlyName -eq 'EUREKA REST WEB' -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate -DnsName 'localhost', $env:COMPUTERNAME -CertStoreLocation Cert:\LocalMachine\My `
        -FriendlyName 'EUREKA REST WEB' -NotAfter (Get-Date).AddYears(2)
}
New-WebBinding -Name $Sitio -Protocol https -Port $PuertoSeguro | Out-Null
try {
    (Get-WebBinding -Name $Sitio -Protocol https).AddSslCertificate($cert.Thumbprint, 'My')
} catch {
    # Ya había un certificado en ese puerto (publicación anterior): se reemplaza.
    netsh http delete sslcert ipport=0.0.0.0:$PuertoSeguro | Out-Null
    (Get-WebBinding -Name $Sitio -Protocol https).AddSslCertificate($cert.Thumbprint, 'My')
}
Start-WebAppPool -Name $Sitio
Start-Website -Name $Sitio

# 4. Firewall: puerto 5088 en cualquier perfil (la Wi-Fi puede estar como red Pública), solo red local
Paso "4/5  Abriendo el puerto $Puerto en el firewall..."
Get-NetFirewallRule -DisplayName "EUREKA REST WEB $Puerto" -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -DisplayName "EUREKA REST WEB $Puerto" -Direction Inbound -Protocol TCP `
    -LocalPort $Puerto, $PuertoSeguro -Action Allow -Profile Any -RemoteAddress LocalSubnet | Out-Null

# 5. Comprobación
Paso '5/5  Comprobando...'
try {
    $r = Invoke-WebRequest "http://localhost:$Puerto/Acceso/Login" -UseBasicParsing -TimeoutSec 60
    Write-Host "   Cliente web OK (HTTP $($r.StatusCode))" -ForegroundColor Green
} catch {
    Write-Host "   No respondió: $($_.Exception.Message)" -ForegroundColor Red
}

$ips = Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notmatch '^(127|169)\.' -and $_.InterfaceAlias -match 'Wi-?Fi|Ethernet' }
Write-Host "`nListo. Desde otros equipos de la red:" -ForegroundColor Green
foreach ($ip in $ips) { Write-Host ("   {0,-12} http://{1}:{2}   (con cámara y GPS: https://{1}:{3})" -f $ip.InterfaceAlias, $ip.IPAddress, $Puerto, $PuertoSeguro) }
