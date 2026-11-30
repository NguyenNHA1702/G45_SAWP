<#
.SYNOPSIS
    Drops the SAWP database on Windows to get a fresh one.
    Start the API afterwards to apply migrations and seed the demo data again.
.EXAMPLE
    .\scripts\demo\reset-db.ps1
    .\scripts\demo\reset-db.ps1 -Yes
#>
[CmdletBinding()]
param(
    [Alias('y')]
    [switch]$Yes
)

$ErrorActionPreference = 'Stop'

$DemoDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$Root = (Resolve-Path (Join-Path $DemoDir '..\..')).Path
$Backend = Join-Path $Root 'code\SAWP.Backend'
$ApiPort = 5299

function Get-ConnectionString {
    if ($env:ConnectionStrings__DefaultConnection) {
        return $env:ConnectionStrings__DefaultConnection
    }
    foreach ($file in @('appsettings.Local.json', 'appsettings.Development.json')) {
        $path = Join-Path $Backend "API\$file"
        if (Test-Path $path) {
            $json = Get-Content -Path $path -Raw -Encoding UTF8 | ConvertFrom-Json
            $cs = $json.ConnectionStrings.DefaultConnection
            if (-not [string]::IsNullOrWhiteSpace($cs)) {
                return $cs
            }
        }
    }
    return $null
}

$cs = Get-ConnectionString
if ([string]::IsNullOrWhiteSpace($cs)) {
    Write-Error "No connection string found. Create $Backend\API\appsettings.Local.json (see appsettings.Local.example.json)."
    exit 1
}

$parts = @{}
foreach ($kv in $cs.Split(';')) {
    if ($kv -match '^\s*([^=]+?)\s*=\s*(.*?)\s*$') {
        $parts[$matches[1].ToLowerInvariant()] = $matches[2]
    }
}

$server = $parts['server']; if (-not $server) { $server = $parts['data source'] }
$db = $parts['database']; if (-not $db) { $db = $parts['initial catalog'] }
$user = $parts['user id']; if (-not $user) { $user = $parts['uid'] }; if (-not $user) { $user = $parts['user'] }
$pwd = $parts['password']; if (-not $pwd) { $pwd = $parts['pwd'] }
$trusted = ($parts['trusted_connection'] -eq 'True') -or ($parts['integrated security'] -eq 'True') -or ([string]::IsNullOrWhiteSpace($user))

if (-not $Yes) {
    $answer = Read-Host "This drops database '$db' on $server and all its data. Type 'yes' to continue"
    if ($answer -ne 'yes') {
        Write-Host 'Aborted.'
        exit 1
    }
}

# Stop API process listening on port 5299 if running
$conns = Get-NetTCPConnection -LocalPort $ApiPort -State Listen -ErrorAction SilentlyContinue
if ($conns) {
    $pids = $conns | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($p in $pids) {
        Write-Host "Stopping the API on :$ApiPort (pid $p) ..."
        Stop-Process -Id $p -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Seconds 1
} else {
    Write-Host "API is not running on :$ApiPort"
}

$sql = "IF DB_ID('$db') IS NOT NULL BEGIN ALTER DATABASE [$db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$db]; END"
Write-Host "Dropping database $db on $server ..."

$sqlcmdArgs = @('-S', $server, '-C', '-Q', $sql)
if ($trusted) {
    $sqlcmdArgs += '-E'
} else {
    $sqlcmdArgs += @('-U', $user, '-P', $pwd)
}

& sqlcmd @sqlcmdArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "sqlcmd failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

$cursorFile = Join-Path $Root 'tests\system\results\.date-cursor'
if (Test-Path $cursorFile) {
    Remove-Item -Path $cursorFile -Force
}

Write-Host 'Done. Start the API to migrate and seed a fresh database.'
