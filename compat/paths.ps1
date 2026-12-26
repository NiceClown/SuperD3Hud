# Optional SDK for the bundled default plugins and the Roslyn compiler.
function Get-TurboHudSourceRoot([string]$ProjectRoot) {
    if ($env:SUPERD3HUD_TURBOHUD) {
        $external = (Get-Item -LiteralPath $env:SUPERD3HUD_TURBOHUD -ErrorAction Stop).FullName
        if (-not (Test-Path -LiteralPath (Join-Path $external 'plugins\Default') -PathType Container) -or
            -not (Test-Path -LiteralPath (Join-Path $external 'roslyn\csc.exe') -PathType Leaf)) {
            throw 'SUPERD3HUD_TURBOHUD must contain plugins\Default and roslyn\csc.exe.'
        }
        return $external
    }
    return Join-Path (Split-Path -Parent $ProjectRoot) 'TurboHUD_LightningMOD_For_D3\TurboHUD'
}
