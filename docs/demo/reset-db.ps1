<#
.SYNOPSIS
    Drops the SAWP database on Windows to get a fresh one.
    Start the API afterwards to apply migrations and create the demo accounts again, then run
    seed_demo_via_api.py for the full demo data.
.EXAMPLE
    .\docs\demo\reset-db.ps1
    .\docs\demo\reset-db.ps1 -Yes
#>
[CmdletBinding()]
param(
    [Alias('y')]
    [switch]$Yes
)

$ErrorActionPreference = 'Stop'

$DemoDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$Root = (Resolve-Path (Join-Path $DemoDir '..\..')).Path
$Backend = Join-Path $Root 'SAWP.Backend'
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

if (-not (Test-Path (Join-Path $Backend 'API'))) {
    Write-Error ("Repository layout not found.`n  Script location : $DemoDir`n  Running from    : $(Get-Location)`n  Repository root : $Root`n  Missing         : $Backend\API`n  Expected        : <repo>\SAWP.Backend\API\ and <repo>\docs\demo\ (these scripts)`n  How to fix      : run the script from a full checkout and keep it in docs\demo\.")
    exit 1
}

$cs = Get-ConnectionString
if ([string]::IsNullOrWhiteSpace($cs)) {
    $api = Join-Path $Backend 'API'
    $lines = @('No connection string found.', "  Running from        : $(Get-Location)", "  Repository root     : $Root", '  Looked for (in order):',
        '    1. environment variable ConnectionStrings__DefaultConnection -> not set')
    foreach ($f in @('appsettings.Local.json', 'appsettings.Development.json')) {
        $p = Join-Path $api $f
        $state = if (Test-Path $p) { 'found, but has no ConnectionStrings:DefaultConnection value' } else { 'not found' }
        $lines += "    - $p -> $state"
    }
    $lines += '  Expected layout     : <repo>\SAWP.Backend\API\appsettings.Local.json (git-ignored, one per developer)'
    $lines += '  How to fix (any one):'
    $lines += "    a) copy $api\appsettings.Local.example.json to $api\appsettings.Local.json and edit ConnectionStrings:DefaultConnection"
    $lines += '    b) set the environment variable ConnectionStrings__DefaultConnection'
    $lines += "    c) put the connection string in $api\appsettings.Development.json"
    Write-Error ($lines -join "`n")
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

Write-Host 'Done. Start the API to migrate and create the demo accounts; run seed_demo_via_api.py for the full demo data.'
