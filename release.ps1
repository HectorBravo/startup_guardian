# release.ps1 — Build, publish, and create a GitHub Release for StartupGuardian.
#
#   Tag format: gui/<yyyyMMdd_HHmm>
#   Zip name:   StartupGuardian-<yyyyMMdd_HHmm>.zip
#   The release binary's LastWriteTime is stamped to match the tag.
#   The UpdateService reads BuildStamp (exe LastWriteTime) vs GitHub releases
#   to detect when an update is available.
#
# Usage (from repo root):
#   .\release.ps1 [-Stamp yyyyMMdd_HHmm] [-Notes "text"]
param(
    [string]$Stamp = (Get-Date -Format 'yyyyMMdd_HHmm'),
    [string]$Notes = ''
)
$ErrorActionPreference = 'Stop'
$Repo = 'HectorBravo/startup_guardian'
$Root = $PSScriptRoot

if (-not $Notes) { $Notes = "StartupGuardian build $Stamp" }
$NotesTmp = Join-Path $env:TEMP "sg-release-notes-$Stamp.md"
Set-Content -LiteralPath $NotesTmp -Value $Notes -Encoding UTF8

$proj = Join-Path $Root 'src\StartupGuardian'
# Publish under the repo's bin folder (same layout as nvidia_app/gadgets).
$pubDir = Join-Path $Root 'bin\StartupGuardian'

# Write releaseinfo.txt (embedded resource = zip name for update identity)
$zipName = "StartupGuardian-$Stamp.zip"
[System.IO.File]::WriteAllText((Join-Path $proj 'releaseinfo.txt'), $zipName)

Write-Host "Building (Release)…" -ForegroundColor Cyan
dotnet build "$Root\startup_guardian.sln" -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'BUILD FAILED' }

Write-Host "Publishing → $pubDir" -ForegroundColor Cyan
if (Test-Path $pubDir) { Remove-Item -LiteralPath $pubDir -Recurse -Force }
dotnet publish $proj -c Release -o $pubDir --nologo
if ($LASTEXITCODE -ne 0) { throw 'PUBLISH FAILED' }

# Stamp assemblies with release time
$stampDate = [datetime]::ParseExact($Stamp, 'yyyyMMdd_HHmm', $null)
foreach ($f in @("$pubDir\StartupGuardian.dll", "$pubDir\StartupGuardian.exe")) {
    if (Test-Path $f) { (Get-Item $f).LastWriteTime = $stampDate }
}

# Zip exe + dll + json (no pdb)
$files = Get-ChildItem $pubDir | Where-Object { $_.Extension.TrimStart('.') -in @('exe','dll','json') }
$zip = Join-Path $env:TEMP $zipName
if (Test-Path $zip) { Remove-Item -LiteralPath $zip }
Compress-Archive -Path $files.FullName -DestinationPath $zip

$tag = "gui/$Stamp"
# Idempotency check
$prevEa = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
gh release view $tag --repo $Repo 2>$null | Out-Null
$exists = $LASTEXITCODE -eq 0
$ErrorActionPreference = $prevEa
if ($exists) { Write-Host "[skip] $tag already exists" -ForegroundColor Gray; exit 0 }

Write-Host "Creating release $tag…" -ForegroundColor Green
gh release create $tag $zip --repo $Repo --title "StartupGuardian - $Stamp" --notes-file $NotesTmp
if ($LASTEXITCODE -ne 0) { throw "RELEASE FAILED" }

Remove-Item -LiteralPath $zip -ErrorAction Ignore
Remove-Item -LiteralPath $NotesTmp -ErrorAction Ignore
Write-Host "[ok] $tag published" -ForegroundColor Green
