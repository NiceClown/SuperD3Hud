param(
    [string]$Setup = (Join-Path $PSScriptRoot '..\SuperD3Hud-Setup.exe'),
    [string]$PreviousBin,
    [string]$Scratch = (Join-Path ([IO.Path]::GetTempPath()) ('SuperD3Hud Setup ' + [Guid]::NewGuid().ToString('N')))
)
# Run against a new scratch directory. Never update a real installation in tests.
$ErrorActionPreference = 'Stop'
$Setup = (Resolve-Path -LiteralPath $Setup).Path
if (Test-Path -LiteralPath $Scratch) { throw 'Please supply an unused scratch path.' }
$Scratch = (New-Item -ItemType Directory -Path $Scratch).FullName
Write-Host "Setup QA directory: $Scratch"
function Invoke-TestSetup([string]$Directory, [int]$Expected = 0) {
    $p = Start-Process -FilePath $Setup -ArgumentList @('--quiet', '--target', ('"' + $Directory + '"')) -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne $Expected) { throw "Installer returned $($p.ExitCode), expected $Expected." }
    $left = Get-ChildItem -LiteralPath $Directory -Recurse -File | Where-Object { $_.Name -match '\.tmp(\.bak)?$' }
    if ($left) { throw "Leftover temporary file: $($left[0].FullName)" }
}
function Get-InstallSnapshot([string]$Directory) {
    $files = Get-ChildItem -LiteralPath $Directory -File -Recurse | Sort-Object FullName
    foreach ($file in $files) {
        $name = $file.FullName.Substring($Directory.Length)
        "$name $((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)"
    }
}
$fresh = Join-Path $Scratch 'clean install'
Invoke-TestSetup $fresh
$version = (Get-Item -LiteralPath $Setup).VersionInfo.FileVersion
if (!$version -or (Get-Item -LiteralPath (Join-Path $fresh 'SuperD3Hud.exe')).VersionInfo.FileVersion -ne $version) {
    throw 'Missing or inconsistent launcher version.'
}
foreach ($name in 'config\settings.ini','config\turbohud_state.txt','roslyn\csc.exe','Turbo.Plugins.dll','Turbo.Plugins.Default.dll','README.ru.md','README.md','plugins-local','plugins-turbohud') {
    if (-not (Test-Path -LiteralPath (Join-Path $fresh $name))) { throw "Missing file or folder: $name" }
}
$settings = Get-Content -LiteralPath (Join-Path $fresh 'config\settings.ini')
if ($settings -notcontains 'DetectionMode=Visual' -or $settings -notcontains 'ShowBossDirection=1') {
    throw 'Installation defaults are incomplete.'
}
Write-Host "PASS  clean installation, version $version"

$upgrade = (New-Item -ItemType Directory -Path (Join-Path $Scratch 'upgrade')).FullName
if ($PreviousBin) {
    foreach ($file in 'SuperD3Hud.exe','Turbo.Plugins.dll','Turbo.Plugins.Default.dll') {
        Copy-Item -LiteralPath (Join-Path $PreviousBin $file) -Destination $upgrade
    }
} else { Set-Content -LiteralPath (Join-Path $upgrade 'SuperD3Hud.exe') -Value 'old version' }
foreach ($name in 'config\settings.ini','config\macros.ini','config\turbohud_state.txt','plugins-turbohud\user\local.cs','plugins-local\local.cs') {
    $path = Join-Path $upgrade $name
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
    Set-Content -LiteralPath $path -Value ('user data ' + $name) -Encoding UTF8
}
$expected = @(Get-InstallSnapshot $upgrade | Where-Object { $_ -match '^\\(config|plugins-)' })
Invoke-TestSetup $upgrade
$actual = @(Get-InstallSnapshot $upgrade | Where-Object { $_ -match '^\\(config|plugins-)' })
if (Compare-Object $expected $actual) { throw 'User files changed during update.' }
$cleanBinary = Get-FileHash -LiteralPath (Join-Path $fresh 'SuperD3Hud.exe')
if ((Get-FileHash -LiteralPath (Join-Path $upgrade 'SuperD3Hud.exe')).Hash -ne $cleanBinary.Hash) { throw 'Upgrade failed.' }
Write-Host 'PASS  upgrade preserves plugin source, configuration, macros and plugin preferences'

Set-Content -LiteralPath (Join-Path $upgrade 'SuperD3Hud.exe') -Value 'previous launcher'
$before = @(Get-InstallSnapshot $upgrade)
$lock = [IO.File]::Open((Join-Path $upgrade 'roslyn\csc.exe'), 'Open', 'Read', 'None')
try { Invoke-TestSetup $upgrade 1 }
finally { $lock.Dispose() }
$after = @(Get-InstallSnapshot $upgrade)
if (Compare-Object $before $after) { throw 'Incomplete rollback after locked file.' }
Write-Host 'PASS  locked file causes a nonzero exit and restores the previous installation'
Invoke-TestSetup $upgrade
if ((Get-FileHash -LiteralPath (Join-Path $upgrade 'SuperD3Hud.exe')).Hash -ne $cleanBinary.Hash) { throw 'Retry failed.' }
Write-Host 'PASS  installation succeeds when retried after unlocking'
