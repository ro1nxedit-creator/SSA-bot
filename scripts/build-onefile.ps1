# Builds the "one file" distribution of SSA Bot.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\build-onefile.ps1
#
# Result:
#   dist\SSABot.exe               -> single executable (bot + manager + data payload)
#   dist\SSABot-portable.zip      -> classic portable folder (exe + Data + User)
#
# Requirements: .NET 8 SDK, Visual Studio 2022 (MSBuild + C++ workload), internet access for NuGet.

param(
    [string]$Configuration = "Release",
    [string]$DistPath = "dist",
    [switch]$SkipPortable
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root "Build"
$dist = Join-Path $root $DistPath

Write-Host ""
Write-Host "=============================================="
Write-Host " SSA Bot - single executable build"
Write-Host "=============================================="
Write-Host ""

# ---------------------------------------------------------------- 1/5 restore
Write-Host "[1/5] Restoring NuGet packages..."
dotnet restore (Join-Path $root "OasisBot.sln")
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

# ---------------------------------------------------------------- 2/5 build
Write-Host "[2/5] Building the solution (x86)..."
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) {
    $vsPath = & $vswhere -latest -property installationPath
    $msbuild = Join-Path $vsPath "MSBuild\Current\Bin\MSBuild.exe"
}
else {
    $msbuild = "msbuild"
}

& $msbuild (Join-Path $root "OasisBot.sln") "/p:Configuration=$Configuration" "/p:Platform=x86" /m /v:m
if ($LASTEXITCODE -ne 0) { throw "MSBuild failed." }

# ---------------------------------------------------------------- 3/5 native helper
Write-Host "[3/5] Building the native helper (XigncodeHost)..."
$vcxproj = Join-Path $root "Library\RSBot.XigncodeHost\XigncodeHost.vcxproj"
if (Test-Path $vcxproj) {
    & $msbuild $vcxproj "/p:Configuration=Release" "/p:Platform=Win32" /v:m
    if ($LASTEXITCODE -ne 0) { Write-Host "WARNING: XigncodeHost could not be built. Clients with xigncode may fail." }
}

if (-not (Test-Path (Join-Path $build "Data"))) {
    throw "Build\Data was not produced. Check the build log."
}

# ---------------------------------------------------------------- 4/5 payload
Write-Host "[4/5] Packing the data payload..."
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$staging = Join-Path $dist "payload"
if (Test-Path $staging) { Remove-Item -Recurse -Force $staging }
New-Item -ItemType Directory -Force -Path $staging | Out-Null

Copy-Item -Recurse -Force (Join-Path $build "Data") (Join-Path $staging "Data")

$nativeFiles = @("Client.Library.dll", "XigncodeHost.exe", "XigncodeHost.pdb")
foreach ($native in $nativeFiles) {
    $source = Join-Path $build $native
    if (Test-Path $source) {
        Copy-Item -Force $source $staging
        Write-Host "      + $native"
    }
}

$zip = Join-Path $dist "payload.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }

$sevenZip = Get-Command 7z -ErrorAction SilentlyContinue
if ($sevenZip) {
    Push-Location $staging
    & 7z a -tzip -mx=9 $zip "*" | Out-Null
    Pop-Location
}
else {
    Compress-Archive -Path (Join-Path $staging "*") -DestinationPath $zip -CompressionLevel Optimal
}

Write-Host "      payload: $([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB"

# ---------------------------------------------------------------- 5/5 publish
Write-Host "[5/5] Publishing the single executable..."
$onefile = Join-Path $dist "onefile"
if (Test-Path $onefile) { Remove-Item -Recurse -Force $onefile }

dotnet publish (Join-Path $root "Application\OasisBot\OasisBot.csproj") `
    -c $Configuration `
    -r win-x86 `
    --self-contained true `
    -p:PlatformTarget=x86 `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    "-p:SSABotPayload=$zip" `
    -o $onefile

if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Copy-Item -Force (Join-Path $onefile "SSABot.exe") (Join-Path $dist "SSABot.exe")

$leftovers = Get-ChildItem $onefile -File | Where-Object { $_.Name -ne "SSABot.exe" }
if ($leftovers) {
    Write-Host ""
    Write-Host "NOTE: the publish folder also contains these files. They are NOT needed by the"
    Write-Host "      single executable but you can ship them next to it if you prefer:"
    foreach ($item in $leftovers) { Write-Host ("      - " + $item.Name) }
}

if (-not $SkipPortable) {
    Write-Host "Creating the portable archive..."
    $portableZip = Join-Path $dist "SSABot-portable.zip"
    if (Test-Path $portableZip) { Remove-Item -Force $portableZip }
    $portableSource = Join-Path $dist "portable"
    if (Test-Path $portableSource) { Remove-Item -Recurse -Force $portableSource }
    New-Item -ItemType Directory -Force -Path $portableSource | Out-Null
    Copy-Item -Recurse -Force (Join-Path $build "*") $portableSource
    Copy-Item -Force (Join-Path $onefile "SSABot.exe") (Join-Path $portableSource "SSABot.exe")
    Compress-Archive -Path (Join-Path $portableSource "*") -DestinationPath $portableZip -CompressionLevel Optimal
}

Write-Host ""
Write-Host "Done."
Write-Host "  single exe : $(Join-Path $dist 'SSABot.exe')"
if (-not $SkipPortable) { Write-Host "  portable   : $(Join-Path $dist 'SSABot-portable.zip')" }
Write-Host ""
