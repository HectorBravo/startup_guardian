# release.ps1 — build, copy runnable set to repo bin\, then publish a GitHub release.
#
# Flow:
#   1. `dotnet build -c Release` (standard location under the project's own bin\).
#   2. Copy the runtime-required set (exe + dll + runtimeconfig + deps + NuGet dlls
#      actually needed) into the repo's bin\ folder so it mirrors gadgets' layout.
#   3. Zip the same set and publish as a GitHub Release under tag `gui/<stamp>`
#      (matches UpdateService expectations; self-heal on next app start).
#
# Usage (from repo root):
#   .\release.ps1 [-Stamp yyyyMMdd_HHmm] [-Notes "text"] [-BuildOnly]
param(
    [string]$Stamp = (Get-Date -Format 'yyyyMMdd_HHmm'),
    [string]$Notes = '',
    [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
$Repo = 'HectorBravo/startup_guardian'
$Root = $PSScriptRoot
$proj = Join-Path $Root 'src\StartupGuardian\StartupGuardian.csproj'
$buildOut = Join-Path $Root 'src\StartupGuardian\bin\Release\net8.0-windows'
$repoBin = Join-Path $Root 'bin'

# --- 1) Standard build (project's own bin; we do NOT redirect its output). ---
Write-Host 'Building...' -ForegroundColor Cyan
dotnet build $proj -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'build FAILED' }

# Stamp the build so UpdateService sees it as fresh.
foreach ($f in @("$buildOut\StartupGuardian.dll", "$buildOut\StartupGuardian.exe")) {
    if (Test-Path $f) { (Get-Item $f).LastWriteTime = Get-Date }
}

# --- 2) Copy the runnable set into repo bin\. ---
Write-Host "Copying runnable set to $repoBin" -ForegroundColor Cyan
if (-not (Test-Path $repoBin)) { New-Item -ItemType Directory -Path $repoBin | Out-Null }
# Clear stale runtime artifacts first so a removed dependency (e.g. the former
# System.ServiceProcess.ServiceController) doesn't linger and bloat the release.
Get-ChildItem $repoBin -File |
    Where-Object { $_.Extension -in @('.exe', '.dll', '.json') } |
    Remove-Item -Force
# Copy EVERY runtime artifact (exe + dll + json). A fixed file list is unsafe:
# NuGet dependencies pull in transitive assemblies that must sit next to the
# app or loading fails.
$runtimeFiles = Get-ChildItem $buildOut -File |
    Where-Object { $_.Extension -in @('.exe', '.dll', '.json') }
foreach ($f in $runtimeFiles) {
    Copy-Item $f.FullName -Destination (Join-Path $repoBin $f.Name) -Force
}
Write-Host "[ok] repo bin now contains $(@((Get-ChildItem $repoBin).Name) -join ', ')" -ForegroundColor Green

if ($BuildOnly) { Write-Host 'Build-only mode: skipping release.' -ForegroundColor Yellow; exit 0 }

# --- 3) Zip + GitHub release. ---
if (-not $Notes) { $Notes = "Startup Guardian build (stamp $Stamp)." }
$NotesTmp = Join-Path $env:TEMP "sg-release-notes-$Stamp.md"
Set-Content -LiteralPath $NotesTmp -Value $Notes -Encoding UTF8

$zip = Join-Path $env:TEMP "StartupGuardian-$Stamp.zip"
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $repoBin '*') -DestinationPath $zip

$tag = "gui/$Stamp"
# Idempotency: skip if this exact tag already exists.
$prevEa = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
gh release view $tag --repo $Repo 2>$null | Out-Null
$exists = $LASTEXITCODE -eq 0
$ErrorActionPreference = $prevEa
if ($exists) { Write-Host "[skip] $tag already exists" -ForegroundColor Gray; exit 0 }

gh release create $tag $zip --repo $Repo --title "Startup Guardian $Stamp" --notes-file $NotesTmp
if ($LASTEXITCODE -ne 0) { throw "release $tag FAILED" }
Remove-Item -LiteralPath $zip -ErrorAction Ignore
Write-Host "[ok] published $tag" -ForegroundColor Green
