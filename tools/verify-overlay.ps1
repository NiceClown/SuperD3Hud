param(
    [string]$Bin = (Join-Path $PSScriptRoot '..\bin'),
    [switch]$Benchmark,
    [switch]$BenchOnly
)

# No game process, third-party plugins, user configuration or hooks are needed.
$ErrorActionPreference = 'Stop'
$Bin = (Resolve-Path -LiteralPath $Bin).Path
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('SuperD3Hud-QA-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
Write-Host "QA directory: $scratch"
New-Item -ItemType File -Path (Join-Path $scratch '.qa-sandbox') | Out-Null
Copy-Item -LiteralPath (Join-Path $Bin 'SuperD3Hud.exe') -Destination $scratch
foreach ($assembly in @('SharpDX*.dll', 'Turbo.Plugins*.dll')) {
    Copy-Item -Path (Join-Path $Bin $assembly) -Destination $scratch
}
if (-not $BenchOnly) {
    Copy-Item -LiteralPath (Join-Path $Bin 'roslyn') -Destination $scratch -Recurse
    $cfg = New-Item -ItemType Directory -Path (Join-Path $scratch 'config')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\installer\turbohud_state.txt') -Destination $cfg.FullName
}
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
function Invoke-OverlayCheck([string]$Name) {
    $source = Join-Path $PSScriptRoot ($Name + '.cs')
    $app = Join-Path $scratch ($Name + '.exe')
    & $csc /nologo /target:exe /platform:x64 /optimize+ /r:SuperD3Hud.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Turbo.Plugins.dll /r:SharpDX.dll /r:SharpDX.Direct2D1.dll ('/out:' + $app) $source
    if ($LASTEXITCODE) { throw "Compilation of $Name failed." }
    & $app
    if ($LASTEXITCODE) { throw "$Name failed." }
}
Push-Location -LiteralPath $scratch
try {
    if (-not $BenchOnly) { Invoke-OverlayCheck 'HostSmoke' }
    if ($Benchmark -or $BenchOnly) { Invoke-OverlayCheck 'MapBench' }
}
finally {
    Pop-Location
}
