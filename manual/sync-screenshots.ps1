<#
.SYNOPSIS
  Mirrors every picture the manual prints into Aviqualizer/Assets/Screenshots/.

.DESCRIPTION
  manual/img/ stays the live set: it is what manual.html loads and what the PDFs are printed
  from. This copies each image the page actually references into the reference folder and
  deletes any copy the page no longer uses, so the two never drift apart.

  It runs automatically before a commit that touches manual/ (see .githooks/pre-commit and
  `git config core.hooksPath .githooks`), and it can be run by hand after a reshoot:

      powershell -ExecutionPolicy Bypass -File manual/sync-screenshots.ps1
#>
param(
  [string]$Root = (Split-Path $PSScriptRoot -Parent)
)

$ErrorActionPreference = "Stop"
$html = Join-Path $Root "manual/manual.html"
$srcDir = Join-Path $Root "manual/img"
$dstDir = Join-Path $Root "Aviqualizer/Assets/Screenshots"

if (-not (Test-Path $html)) { Write-Host "no manual.html at $html"; exit 1 }
if (-not (Test-Path $dstDir)) { New-Item -ItemType Directory -Force -Path $dstDir | Out-Null }

# the images the page loads, read from the markup rather than guessed from the folder
$used = [regex]::Matches((Get-Content -Raw $html), 'src="img/([^"]+)"') |
  ForEach-Object { $_.Groups[1].Value } |
  Sort-Object -Unique

$missing = @()
foreach ($name in $used) {
  if (-not (Test-Path (Join-Path $srcDir $name))) { $missing += $name }
}
if ($missing.Count -gt 0) {
  Write-Host ("manual.html loads images that are not on disk: " + ($missing -join ", "))
  exit 1
}

$copied = 0
$same = 0
foreach ($name in $used) {
  $from = Join-Path $srcDir $name
  $to = Join-Path $dstDir $name
  if ((Test-Path $to) -and
      ((Get-FileHash $from).Hash -eq (Get-FileHash $to).Hash)) { $same++; continue }
  Copy-Item -Path $from -Destination $to -Force
  $copied++
}

$removed = 0
foreach ($file in Get-ChildItem -Path $dstDir -Filter *.png) {
  if ($used -notcontains $file.Name) {
    Remove-Item $file.FullName -Force
    $removed++
  }
}

Write-Host ("screenshots: {0} in use, {1} copied, {2} unchanged, {3} removed" -f `
  $used.Count, $copied, $same, $removed)
