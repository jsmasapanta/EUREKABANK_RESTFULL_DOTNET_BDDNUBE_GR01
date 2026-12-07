# ===================================================================
#  Crea la base EUREKABANK_REST y el login monster en SQL Server de AWS RDS
#  (o en un SQL Server local).
#  Ejecuta en orden: 01_Crea_BD.sql, 02_Carga_Datos.sql, 03_Crea_Login_monster.sql y 05_Mashup.sql
#
#  Uso con AWS RDS (usuario maestro "admin" creado en la consola de AWS):
#    $env:SQLCMDPASSWORD = "<clave de admin>"
#    powershell -ExecutionPolicy Bypass -File ".\crear_bdd.ps1" `
#      -Servidor "eurekabank.c2pmqkss600p.us-east-1.rds.amazonaws.com,1433" -Usuario admin
#
#  Uso con SQL Server local (usuario de Windows):
#    powershell -ExecutionPolicy Bypass -File ".\crear_bdd.ps1" -Servidor localhost
#
#  OJO: borra y vuelve a crear EUREKABANK_REST (se pierden los movimientos hechos).
# ===================================================================
param(
    [string]$Servidor = 'eurekabank.c2pmqkss600p.us-east-1.rds.amazonaws.com,1433',
    # Vacío = autenticación de Windows (-E). Con usuario, sqlcmd toma la clave de $env:SQLCMDPASSWORD.
    [string]$Usuario = ''
)
$autenticacion = if ($Usuario) { @('-U', $Usuario) } else { @('-E') }

$ErrorActionPreference = 'Stop'
$scripts = '01_Crea_BD.sql', '02_Carga_Datos.sql', '03_Crea_Login_monster.sql', '05_Mashup.sql'

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'No se encontró sqlcmd. Ejecute los 4 scripts a mano en SQL Server Management Studio (en ese orden).'
}

foreach ($s in $scripts) {
    Write-Host ">> $s" -ForegroundColor Cyan
    # -C: confiar en el certificado · -b: parar si hay error · -f 65001: UTF-8 · -l 30: espera para la nube
    sqlcmd -S $Servidor @autenticacion -C -b -l 30 -f 65001 -i (Join-Path $PSScriptRoot $s)
    if ($LASTEXITCODE -ne 0) { throw "Falló $s (código $LASTEXITCODE)." }
}

Write-Host "`nComprobando el login monster..." -ForegroundColor Cyan
sqlcmd -S $Servidor -U monster -P monster -C -l 30 -d EUREKABANK_REST -W -Q "SET NOCOUNT ON; SELECT COUNT(*) AS Cuentas FROM Cuenta; SELECT COUNT(*) AS Movimientos FROM Movimiento;"
if ($LASTEXITCODE -ne 0) {
    throw 'El login monster no pudo entrar. Revise que SQL Server tenga el modo de autenticación mixto (ver 03_Crea_Login_monster.sql).'
}
Write-Host "`nListo: EUREKABANK_REST creada en $Servidor." -ForegroundColor Green
