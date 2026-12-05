<#
.SYNOPSIS
  Ejecuta comandos de la solución KEM con el SDK .NET 10 local (KEM_Ejecucion/.dotnet) y el PostgreSQL portable
  local (KEM_Ejecucion/.postgres), sin instalaciones globales ni servicios de Windows.
.EXAMPLE
  ./scripts/kem.ps1 pg-init   # una sola vez: crea el clúster local y guarda la cadena de conexión en user secrets
  ./scripts/kem.ps1 pg-start  # inicia PostgreSQL (localhost:5432)
  ./scripts/kem.ps1 build
  ./scripts/kem.ps1 test
  ./scripts/kem.ps1 api       # http://localhost:5180/swagger
  ./scripts/kem.ps1 web       # http://localhost:5190
  ./scripts/kem.ps1 pg-stop
#>
param([Parameter(Mandatory)][ValidateSet('restore','build','test','api','web','pg-init','pg-start','pg-stop','pg-status')][string]$Accion)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$env:DOTNET_ROOT = Join-Path $raiz '.dotnet'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$dotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
if (-not (Test-Path $dotnet)) { throw "No se encontró el SDK local en $($env:DOTNET_ROOT). Ver README.md." }

# PostgreSQL portable (binarios oficiales de EnterpriseDB extraídos en .postgres/pgsql; ver README.md).
# PostgreSQL en Windows no admite rutas con caracteres no ASCII (la carpeta del proyecto contiene «ó»):
# se usa la ruta corta 8.3 de .postgres, que es ASCII.
$pgRaiz = Join-Path $raiz '.postgres'
if (Test-Path $pgRaiz) { $pgRaiz = (New-Object -ComObject Scripting.FileSystemObject).GetFolder((Resolve-Path $pgRaiz).Path).ShortPath }
$pgBin = Join-Path $pgRaiz 'pgsql/bin'
$pgDatos = Join-Path $pgRaiz 'data'
$pgLog = Join-Path $pgRaiz 'postgres.log'
$pgPuerto = 5432
$proyectoApi = 'src/KEM.Api/KEM.Api.csproj'
$idSecretosApi = 'kem-ejecucion-api'

function Assert-Postgres {
  if (-not (Test-Path (Join-Path $pgBin 'pg_ctl.exe'))) { throw "No se encontraron los binarios de PostgreSQL en $pgBin. Ver README.md." }
}

function New-Clave {
  # 32 caracteres alfanuméricos aleatorios (generador criptográfico). Nunca se imprimen.
  $alfabeto = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
  $bytes = [byte[]]::new(32)
  $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
  try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
  -join ($bytes | ForEach-Object { $alfabeto[$_ % $alfabeto.Length] })
}

function Set-SecretosApi([hashtable]$Valores) {
  # Escribe en el almacén de user secrets de KEM.Api (%APPDATA%/Microsoft/UserSecrets/<id>/secrets.json),
  # fuera del repositorio, fusionando con los valores existentes. Las claves nunca se imprimen.
  $dir = Join-Path (Join-Path (Join-Path $env:APPDATA 'Microsoft') 'UserSecrets') $idSecretosApi
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  $archivo = Join-Path $dir 'secrets.json'
  $actual = [ordered]@{}
  if (Test-Path $archivo) {
    $json = [System.IO.File]::ReadAllText($archivo)
    if ($json.Trim()) { ($json | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $actual[$_.Name] = $_.Value } }
  }
  foreach ($k in $Valores.Keys) { $actual[$k] = $Valores[$k] }
  [System.IO.File]::WriteAllText($archivo, ($actual | ConvertTo-Json), (New-Object System.Text.UTF8Encoding($false)))
}

Push-Location $raiz
try {
  switch ($Accion) {
    'restore' { & $dotnet restore KEM.sln }
    'build'   { & $dotnet build KEM.sln }
    'test'    { & $dotnet test KEM.sln }
    'api'     { & $dotnet run --project $proyectoApi --launch-profile http }
    'web'     { & $dotnet run --project src/KEM.Web/KEM.Web.csproj --launch-profile http }
    'pg-init' {
      Assert-Postgres
      if (Test-Path $pgDatos) { throw "El clúster ya existe en $pgDatos. No se reinicializa (no se borran datos)." }
      $claveAdmin = New-Clave
      $claveKem = New-Clave
      # Primero se guardan las credenciales (solo en user secrets de KEM.Api, fuera del repositorio).
      Set-SecretosApi @{
        'ConnectionStrings:Kem' = "Host=localhost;Port=$pgPuerto;Database=kem_ejecucion;Username=kem;Password=$claveKem"
        'Kem:Postgres:ClaveAdministrador' = $claveAdmin
      }
      $archivoClave = Join-Path $pgRaiz '.pwfile'
      try {
        [System.IO.File]::WriteAllText($archivoClave, $claveAdmin)
        # Superusuario 'postgres' con scram-sha-256; pg_hba solo admite conexiones locales (127.0.0.1 / ::1).
        & (Join-Path $pgBin 'initdb.exe') -D $pgDatos -U postgres -A scram-sha-256 "--pwfile=$archivoClave" -E UTF8 --locale-provider=builtin --builtin-locale=C.UTF-8 | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'initdb falló.' }
      } finally { Remove-Item $archivoClave -Force -ErrorAction SilentlyContinue }
      Add-Content -Path (Join-Path $pgDatos 'postgresql.conf') -Value "`nlisten_addresses = 'localhost'`nport = $pgPuerto`n" -Encoding ascii
      & (Join-Path $pgBin 'pg_ctl.exe') -D $pgDatos -l $pgLog -w start
      if ($LASTEXITCODE -ne 0) { throw "No se pudo iniciar PostgreSQL. Revisa $pgLog." }
      $env:PGPASSWORD = $claveAdmin
      try {
        # Rol de aplicación sin superusuario; CREATEDB para que las pruebas de integración creen bases temporales.
        $sql = "CREATE ROLE kem LOGIN CREATEDB PASSWORD '$claveKem'; CREATE DATABASE kem_ejecucion OWNER kem ENCODING 'UTF8';"
        $sql | & (Join-Path $pgBin 'psql.exe') -h localhost -p $pgPuerto -U postgres -d postgres -v ON_ERROR_STOP=1 -q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear el rol o la base de datos.' }
      } finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
      Write-Host "PostgreSQL inicializado en localhost:$pgPuerto (base kem_ejecucion, rol kem). Credenciales guardadas en user secrets de KEM.Api."
    }
    'pg-start' {
      Assert-Postgres
      & (Join-Path $pgBin 'pg_ctl.exe') -D $pgDatos -l $pgLog -w start
    }
    'pg-stop' {
      Assert-Postgres
      & (Join-Path $pgBin 'pg_ctl.exe') -D $pgDatos -m fast -w stop
    }
    'pg-status' {
      Assert-Postgres
      & (Join-Path $pgBin 'pg_ctl.exe') -D $pgDatos status
    }
  }
} finally { Pop-Location }
