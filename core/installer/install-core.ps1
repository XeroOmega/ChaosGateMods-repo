<#
Installs or removes the ChaosGate Mods Core Pack (the HUD layout / Smooth Fields core change).

  install-core.ps1 [-ChaosGate <folder>]              install (swap the two core files in)
  install-core.ps1 [-ChaosGate <folder>] -Uninstall   put the original files back
  install-core.ps1 [-ChaosGate <folder>] -Status      only say what is installed

It only swaps when both files are exactly the ChaosGate version this pack was built for, keeps the originals in
data\core-pack\backup-<version>, and puts them back on -Uninstall. It changes nothing else.
#>
param([string]$ChaosGate = "", [switch]$Uninstall, [switch]$Status)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$pack = Get-Content -Raw -LiteralPath (Join-Path $here 'core-pack.json') | ConvertFrom-Json

function Say([string]$m) { Write-Host $m }
function Stop-With([string]$m) { Write-Host ""; Write-Host "Nothing was changed: $m" -ForegroundColor Yellow; exit 1 }
function Hash([string]$p) { if (Test-Path -LiteralPath $p -PathType Leaf) { (Get-FileHash -Algorithm SHA256 -LiteralPath $p).Hash.ToLowerInvariant() } else { "" } }

if (-not $ChaosGate) {
    $guess = @((Split-Path -Parent $here), (Split-Path -Parent (Split-Path -Parent $here)), (Get-Location).Path) | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'ChaosGate Launcher.exe') }
    if ($guess) { $ChaosGate = @($guess)[0] }
    else { $ChaosGate = Read-Host 'Path of your ChaosGate folder (the one with "ChaosGate Launcher.exe")' }
}
$ChaosGate = $ChaosGate.Trim('"').TrimEnd('\', '/')
if (-not (Test-Path -LiteralPath (Join-Path $ChaosGate 'ChaosGate Launcher.exe'))) { Stop-With "no ChaosGate Launcher.exe in $ChaosGate." }
$root = (Resolve-Path -LiteralPath $ChaosGate).Path

$state = foreach ($f in $pack.Files) {
    $target = Join-Path $root $f.Path
    $h = Hash $target
    [pscustomobject]@{ F = $f; Target = $target; Hash = $h; Vanilla = ($h -eq $f.Vanilla); Patched = ($h -eq $f.Patched) }
}
$allVanilla = -not ($state | Where-Object { -not $_.Vanilla })
$allPatched = -not ($state | Where-Object { -not $_.Patched })
$backup = Join-Path $root ("data\core-pack\backup-" + $pack.ChaosGateVersion)

Say "ChaosGate Mods Core Pack $($pack.CorePack) for ChaosGate $($pack.ChaosGateVersion)"
Say "ChaosGate folder: $root"
if ($allPatched) { Say "Installed now: this Core Pack." }
elseif ($allVanilla) { Say "Installed now: the original ChaosGate $($pack.ChaosGateVersion) files." }
else { Say "Installed now: core files this pack doesn't know (another ChaosGate version, or files changed by something else)." }
if ($Status) { exit 0 }

$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like 'ChaosGate*' -or $_.ProcessName -eq 'Epitaph' }
if ($running) { Stop-With "close the game and ChaosGate first ($(($running.ProcessName | Sort-Object -Unique) -join ', ') still running)." }

if ($Uninstall) {
    if ($allVanilla) { Say "The original files are already in place."; exit 0 }
    if (-not $allPatched) { Stop-With "the core files are not this Core Pack's, so they are left alone. Reinstalling ChaosGate also restores them." }
    foreach ($s in $state) {
        $b = Join-Path $backup $s.F.Path
        if ((Hash $b) -ne $s.F.Vanilla) { Stop-With "the backup in $backup is missing or changed. Reinstall the official ChaosGate $($pack.ChaosGateVersion) to restore the files." }
    }
    foreach ($s in $state) { Copy-Item -LiteralPath (Join-Path $backup $s.F.Path) -Destination $s.Target -Force }
    $bad = $state | Where-Object { (Hash $_.Target) -ne $_.F.Vanilla }
    if ($bad) { throw "Restoring failed for $($bad.F.Path -join ', '). The backup is still in $backup." }
    Say "Done. The original ChaosGate files are back. HUD Layout Editor and Smooth Fields now wait for the Core Pack; uninstall them in the Insert menu if you like."
    exit 0
}

if ($allPatched) { Say "Already installed."; exit 0 }
if (-not $allVanilla) {
    Stop-With "this pack is for ChaosGate $($pack.ChaosGateVersion) and your core files don't match it. If ChaosGate updated, get the Core Pack built for your version (see the README); until then HUD Layout Editor and Smooth Fields wait, and nothing else is affected."
}
foreach ($s in $state) {
    $src = Join-Path $here ("files\" + $s.F.Path)
    if ((Hash $src) -ne $s.F.Patched) { Stop-With "$($s.F.Path) in this pack is damaged. Download the pack again." }
}
foreach ($s in $state) {
    $b = Join-Path $backup $s.F.Path
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $b) | Out-Null
    if ((Hash $b) -ne $s.F.Vanilla) { Copy-Item -LiteralPath $s.Target -Destination $b -Force }
    if ((Hash $b) -ne $s.F.Vanilla) { Stop-With "the backup of $($s.F.Path) could not be written." }
}
$done = @()
try {
    foreach ($s in $state) {
        Copy-Item -LiteralPath (Join-Path $here ("files\" + $s.F.Path)) -Destination $s.Target -Force
        $done += $s
        if ((Hash $s.Target) -ne $s.F.Patched) { throw "$($s.F.Path) did not copy correctly" }
    }
} catch {
    foreach ($s in $done) { Copy-Item -LiteralPath (Join-Path $backup $s.F.Path) -Destination $s.Target -Force }
    Stop-With "$($_.Exception.Message). The original files were put back."
}
$plugins = Join-Path $here 'plugins-available'
if (Test-Path -LiteralPath $plugins) {
    New-Item -ItemType Directory -Force -Path (Join-Path $root 'plugins-available') | Out-Null
    Get-ChildItem -LiteralPath $plugins -Directory | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $root 'plugins-available') -Recurse -Force }
}
Say "Done. Start ChaosGate, press Insert, open All plugins and install HUD Layout Editor or Smooth Fields."
Say "To undo: run Uninstall Core Pack.cmd. Originals are kept in $backup."
