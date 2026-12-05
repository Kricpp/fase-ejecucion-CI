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
  # Módulos integrados (modulos/): cada uno es una aplicación propia con su base SQLite.
  ./scripts/kem.ps1 acc-api   # Accesibilidad · API  http://localhost:5062/swagger
  ./scripts/kem.ps1 acc-web   # Accesibilidad · Web  http://localhost:5080
  ./scripts/kem.ps1 errores   # Protección contra errores  http://localhost:5070
  ./scripts/kem.ps1 todo      # abre una ventana por servicio: KEM API/Web + los módulos
  # Pasar los módulos a PostgreSQL (servidor ya instalado; pide la contraseña del administrador y no la guarda):
  ./scripts/kem.ps1 pg-modulos -Puerto 5432 [-IncluirKem]
  ./scripts/kem.ps1 modulos-sqlite   # vuelve los módulos a SQLite (no borra nada en PostgreSQL)
#>
param(
  [Parameter(Mandatory)][ValidateSet('restore','build','test','api','web','pg-init','pg-start','pg-stop','pg-status','acc-api','acc-web','errores','todo','pg-modulos','modulos-sqlite')][string]$Accion,
  # Solo para pg-modulos: servidor PostgreSQL ya instalado (solo localhost) y si también se configura KEM.
  [int]$Puerto = 5432,
  [string]$Administrador = 'postgres',
  [switch]$IncluirKem
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$env:DOTNET_ROOT = Join-Path $raiz '.dotnet'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$dotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
if (-not (Test-Path $dotnet)) {
  # Sin SDK local: se usa el SDK instalado en el equipo si cumple global.json (10.0.404 o superior de la misma banda).
  $global = Get-Command dotnet -ErrorAction SilentlyContinue
  if (-not $global) { throw "No se encontró el SDK local en $($env:DOTNET_ROOT) ni un dotnet en el PATH. Ver README.md." }
  Write-Warning "No hay SDK local en $($env:DOTNET_ROOT); se usa $($global.Source)."
  Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue
  $dotnet = $global.Source
}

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

function Get-RutaSecretos([string]$Id) {
  Join-Path (Join-Path (Join-Path (Join-Path $env:APPDATA 'Microsoft') 'UserSecrets') $Id) 'secrets.json'
}

function Get-Secretos([string]$Id) {
  $archivo = Get-RutaSecretos $Id
  $actual = [ordered]@{}
  if (Test-Path $archivo) {
    $json = [System.IO.File]::ReadAllText($archivo)
    if ($json.Trim()) { ($json | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $actual[$_.Name] = $_.Value } }
  }
  $actual
}

function Set-SecretosApi([hashtable]$Valores, [string]$Id = $idSecretosApi) {
  # Escribe en el almacén de user secrets (%APPDATA%/Microsoft/UserSecrets/<id>/secrets.json; por defecto el de
  # KEM.Api), fuera del repositorio, fusionando con los valores existentes. Las claves nunca se imprimen.
  $dir = Join-Path (Join-Path (Join-Path $env:APPDATA 'Microsoft') 'UserSecrets') $Id
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  $archivo = Join-Path $dir 'secrets.json'
  $actual = Get-Secretos $Id
  foreach ($k in $Valores.Keys) { $actual[$k] = $Valores[$k] }
  [System.IO.File]::WriteAllText($archivo, ($actual | ConvertTo-Json), (New-Object System.Text.UTF8Encoding($false)))
}

# Módulos integrados: id de user secrets de la copia (propio), id de la app original (para heredar la clave de Groq),
# rol y base en PostgreSQL y nombre de la cadena de conexión que lee cada módulo.
$modulosPg = @(
  @{ Nombre = 'Accesibilidad'; Id = 'kem-modulo-accesibilidad'; IdOriginal = 'accesibilidad-api-tesis'; Rol = 'kem_accesibilidad'; Base = 'kem_accesibilidad'; Cadena = 'Accesibilidad' },
  @{ Nombre = 'Protección contra errores'; Id = 'kem-modulo-proteccion-errores'; IdOriginal = 'error-protection-eval-iso25023'; Rol = 'kem_proteccion_errores'; Base = 'kem_proteccion_errores'; Cadena = 'ProteccionErrores' }
)

function Find-Psql {
  $local = Join-Path $pgBin 'psql.exe'
  if (Test-Path $local) { return $local }
  $enPath = Get-Command psql -ErrorAction SilentlyContinue
  if ($enPath) { return $enPath.Source }
  $instalado = Get-ChildItem 'C:\Program Files\PostgreSQL\*\bin\psql.exe' -ErrorAction SilentlyContinue |
    Sort-Object { [int]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
  if ($instalado) { return $instalado.FullName }
  throw 'No se encontró psql.exe (PostgreSQL portable, PATH o C:\Program Files\PostgreSQL).'
}

function Invoke-Psql([string]$Psql, [string]$Sql) {
  $salida = $Sql | & $Psql -h localhost -p $Puerto -U $Administrador -d postgres -v ON_ERROR_STOP=1 -q -t -A
  if ($LASTEXITCODE -ne 0) { throw 'psql falló (revisa el puerto, el usuario y la contraseña del administrador).' }
  $salida
}

function New-RolYBase([string]$Psql, [string]$Rol, [string]$Base, [string]$Clave, [switch]$CrearBases) {
  # Idempotente: crea el rol o le asigna una clave nueva; crea la base solo si no existe (nunca borra datos).
  $opciones = if ($CrearBases) { 'LOGIN CREATEDB' } else { 'LOGIN' }
  $existeRol = Invoke-Psql $Psql "SELECT 1 FROM pg_roles WHERE rolname = '$Rol';"
  if ($existeRol) { Invoke-Psql $Psql "ALTER ROLE $Rol $opciones PASSWORD '$Clave';" | Out-Null }
  else { Invoke-Psql $Psql "CREATE ROLE $Rol $opciones PASSWORD '$Clave';" | Out-Null }
  $existeBase = Invoke-Psql $Psql "SELECT 1 FROM pg_database WHERE datname = '$Base';"
  if (-not $existeBase) { Invoke-Psql $Psql "CREATE DATABASE $Base OWNER $Rol ENCODING 'UTF8';" | Out-Null; 'creada' }
  else { 'ya existía (se conserva)' }
}

Push-Location $raiz
try {
  switch ($Accion) {
    'restore' { & $dotnet restore KEM.sln }
    'build'   { & $dotnet build KEM.sln }
    'test'    { & $dotnet test KEM.sln }
    'api'     { & $dotnet run --project $proyectoApi --launch-profile http }
    'web'     { & $dotnet run --project src/KEM.Web/KEM.Web.csproj --launch-profile http }
    # Módulos integrados. Se ejecutan desde la carpeta de su proyecto para que su SQLite quede junto a él.
    'acc-api' { Push-Location 'modulos/Accesibilidad/src/Accesibilidad.Api'; try { & $dotnet run --launch-profile http } finally { Pop-Location } }
    'acc-web' { Push-Location 'modulos/Accesibilidad/src/Accesibilidad.Web'; try { & $dotnet run --launch-profile http } finally { Pop-Location } }
    'errores' { Push-Location 'modulos/ProteccionErrores/ErrorProtectionEval'; try { & $dotnet run --launch-profile http } finally { Pop-Location } }
    'todo' {
      # Una ventana de PowerShell por servicio (se cierran con Ctrl+C en cada una). PostgreSQL debe estar en marcha para KEM.
      $script = $PSCommandPath
      foreach ($servicio in 'api','web','acc-api','acc-web','errores') {
        Start-Process powershell -ArgumentList '-NoExit','-ExecutionPolicy','Bypass','-File',"`"$script`"",$servicio
      }
      Write-Host 'KEM Web: http://localhost:5190 · KEM API: http://localhost:5180/swagger'
      Write-Host 'Accesibilidad: http://localhost:5080 (API 5062) · Protección contra errores: http://localhost:5070'
    }
    'pg-modulos' {
      $psql = Find-Psql
      Write-Host "PostgreSQL en localhost:$Puerto con $psql (administrador: $Administrador)."
      $segura = Read-Host -AsSecureString "Contraseña de '$Administrador' (no se guarda)"
      $env:PGPASSWORD = [System.Net.NetworkCredential]::new('', $segura).Password
      try {
        foreach ($m in $modulosPg) {
          $clave = New-Clave
          $estado = New-RolYBase $psql $m.Rol $m.Base $clave
          # La copia hereda una sola vez los secretos de la app original (p. ej. la clave de Groq), sin imprimirlos.
          $heredados = @{}
          if (-not (Test-Path (Get-RutaSecretos $m.Id))) {
            $original = Get-Secretos $m.IdOriginal
            foreach ($k in $original.Keys) { $heredados[$k] = $original[$k] }
          }
          $heredados['BaseDatos:Proveedor'] = 'PostgreSql'
          $heredados["ConnectionStrings:$($m.Cadena)"] = "Host=localhost;Port=$Puerto;Database=$($m.Base);Username=$($m.Rol);Password=$clave"
          Set-SecretosApi $heredados -Id $m.Id
          Write-Host "$($m.Nombre): base $($m.Base) $estado; conexión guardada en user secrets '$($m.Id)'."
        }
        if ($IncluirKem) {
          if ((Get-Secretos $idSecretosApi)['ConnectionStrings:Kem']) {
            Write-Host "KEM: ya tiene ConnectionStrings:Kem en user secrets '$idSecretosApi'; no se cambia."
          } else {
            $clave = New-Clave
            # CREATEDB: las pruebas de integración de KEM crean y borran bases temporales.
            $estado = New-RolYBase $psql 'kem' 'kem_ejecucion' $clave -CrearBases
            Set-SecretosApi @{ 'ConnectionStrings:Kem' = "Host=localhost;Port=$Puerto;Database=kem_ejecucion;Username=kem;Password=$clave" }
            Write-Host "KEM: base kem_ejecucion $estado; conexión guardada en user secrets '$idSecretosApi'."
          }
        }
      } finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
      Write-Host 'Listo. Las tablas de los módulos se crean al iniciarlos (acc-api, errores).'
    }
    'modulos-sqlite' {
      foreach ($m in $modulosPg) {
        Set-SecretosApi @{ 'BaseDatos:Proveedor' = 'Sqlite' } -Id $m.Id
        Write-Host "$($m.Nombre): vuelve a SQLite (los datos en PostgreSQL no se tocan)."
      }
    }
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
