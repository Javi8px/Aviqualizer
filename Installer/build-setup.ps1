# Builds dist\AviqualizerSetupv<version>.exe, the name the release asset carries:
#   1. publishes Aviqualizer into a temp folder
#   2. zips that as the app payload (embedded in the setup EXE)
#   3. copies the VB-CABLE package as the cable payload (when present)
#   4. publishes the single-file setup EXE to dist

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $root '.dotnet\dotnet.exe'
$appProject = Join-Path $root 'Aviqualizer\Aviqualizer.csproj'
$setupProject = Join-Path $PSScriptRoot 'AviqualizerSetup\AviqualizerSetup.csproj'
$payloadDir = Join-Path $PSScriptRoot 'AviqualizerSetup\payload'
$dist = Join-Path $root 'dist'
$publish = Join-Path $env:TEMP ('aviqualizer-publish-' + [guid]::NewGuid().ToString('N'))

Write-Host 'Publishing Aviqualizer...'
& $dotnet publish $appProject -c Release -o $publish --nologo
if ($LASTEXITCODE -ne 0) { throw 'app publish failed' }

# the setup window shows the app's own version, taken from the build we just published
$appVersion = '1.0.0'
try {
    $appVersion = [System.Reflection.AssemblyName]::GetAssemblyName(
        (Join-Path $publish 'Aviqualizer.dll')).Version.ToString(3)
}
catch {
    Write-Host 'Could not read the app version; the setup will report 1.0.0.'
}
Write-Host ("App version: {0}" -f $appVersion)

New-Item -ItemType Directory -Force $payloadDir | Out-Null

$appZip = Join-Path $payloadDir 'app.zip'
if (Test-Path $appZip) { Remove-Item $appZip -Force }
Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $appZip -CompressionLevel Optimal
Remove-Item $publish -Recurse -Force -ErrorAction SilentlyContinue

$cable = Join-Path $PSScriptRoot 'driver\VBCABLE_Driver_Pack46.zip'
$cableZip = Join-Path $payloadDir 'cable.zip'
if (Test-Path $cable) {
    Copy-Item $cable $cableZip -Force
    Write-Host 'Embedded VB-CABLE pack 46.'
}
elseif (Test-Path $cableZip) {
    Remove-Item $cableZip -Force
    Write-Host 'No VB-CABLE pack found - setup will download it at install time.'
}

New-Item -ItemType Directory -Force $dist | Out-Null
Write-Host 'Publishing the setup EXE...'
& $dotnet publish $setupProject -c Release -o $dist --nologo -p:Version=$appVersion
if ($LASTEXITCODE -ne 0) { throw 'setup publish failed' }

# the release assets carry their version (AviqualizerSetupv1.2.1.exe), so the build does too
$exe = Join-Path $dist ("AviqualizerSetupv{0}.exe" -f $appVersion)
$built = Join-Path $dist 'AviqualizerSetup.exe'
if (Test-Path $built) { Move-Item $built $exe -Force }
$size = [math]::Round((Get-Item $exe).Length / 1MB, 2)
Write-Host ("setup EXE: {0} ({1} MB)" -f $exe, $size)
