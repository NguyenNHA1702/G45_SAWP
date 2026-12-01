<#
.SYNOPSIS
    Moves the school clock (dev only) to 07:30 of a day relative to the current school date.
    Uses POST /api/dev/clock, so the API and the web client follow it without a restart.
.EXAMPLE
    .\scripts\demo\clock-shift.ps1 forward
    .\scripts\demo\clock-shift.ps1 back
    .\scripts\demo\clock-shift.ps1 +7
    .\scripts\demo\clock-shift.ps1 -3 08:10
#>
param(
    [Parameter(Position = 0, Mandatory = $true)]
    [string]$Step,
    [Parameter(Position = 1)]
    [string]$Time = '07:30',
    [int]$Port = 5299
)

$ErrorActionPreference = 'Stop'

switch -Regex ($Step) {
    '^forward$'     { $days = 1; break }
    '^back$'        { $days = -1; break }
    '^[+-]?\d+$'    { $days = [int]$Step; break }
    default         { Write-Error "Unknown step '$Step': use forward, back, +N or -N."; exit 1 }
}
if ($Time -notmatch '^[0-2]\d:[0-5]\d$') { Write-Error 'Time must be HH:MM.'; exit 1 }

$base = "http://localhost:$Port/api/dev/clock"
try {
    $current = (Invoke-RestMethod -Uri $base -Method Get).schoolToday
} catch {
    Write-Error "API not reachable on :$Port (or dev clock disabled)."; exit 1
}

$target = ([datetime]::ParseExact($current, 'yyyy-MM-dd', $null)).AddDays($days).ToString('yyyy-MM-dd')
$body = @{ schoolTime = "${target}T${Time}:00" } | ConvertTo-Json
try {
    $result = Invoke-RestMethod -Uri $base -Method Post -ContentType 'application/json' -Body $body
} catch {
    Write-Error 'Could not set the clock.'; exit 1
}
Write-Host "School clock: $current -> $target $Time ($($result.schoolNow))"
