# Builds the "one file" distribution of SSA Bot.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\build-onefile.ps1               # small exe (.NET 8 needed)
#   powershell -ExecutionPolicy Bypass -File .\scripts\build-onefile.ps1 -SelfContained # + the big, standalone exe
#
# Result:
#   dist\SSABot.exe               -> single executable, needs the .NET 8 Desktop Runtime (x86)
#   dist\SSABot-selfcontained.exe -> single executable with the runtime inside (only with -SelfContained)
#   dist\SSABot-portable.zip      -> classic portable folder (exe + Data + User)
#
# Requirements: .NET 8 SDK, Visual Studio 2022 (MSBuild + C++ workload), internet access for NuGet.

param(
    [string]$Configuration = "Release",
    [string]$DistPath = "dist",
    [switch]$SelfContained,
    [switch]$SkipPython,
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
New-Item -ItemType Directory -Force -Path (Join-Path $staging "Data\Logs") | Out-Null

if ($SkipPython -and (Test-Path (Join-Path $staging "Data\Python"))) {
    Remove-Item -Recurse -Force (Join-Path $staging "Data\Python")
    Write-Host "      python runtime skipped (-SkipPython)"
}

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

$payloadMb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "      payload: $payloadMb MB"

# ---------------------------------------------------------------- 5/5 publish
function Publish-SSABot {
    param(
        [string]$OutDir,
        [bool]$WithRuntime,
        [string]$ExeName
    )

    if (Test-Path $OutDir) { Remove-Item -Recurse -Force $OutDir }

    $publishArgs = @(
        "publish",
        (Join-Path $root "Application\OasisBot\OasisBot.csproj"),
        "-c", $Configuration,
        "-r", "win-x86",
        "--self-contained", $(if ($WithRuntime) { "true" } else { "false" }),
        "-p:PlatformTarget=x86",
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-p:SatelliteResourceLanguages=en",
        "-p:SSABotPayload=$zip",
        "-o", $OutDir
    )

    $publishLog = Join-Path $dist ("publish-" + (Split-Path $OutDir -Leaf) + ".log")
    # Compression inside the bundle is only supported for self contained applications.
    if ($WithRuntime) {
        $publishArgs += "-p:EnableCompressionInSingleFile=true"
    }

    & dotnet @publishArgs 2>&1 | Tee-Object -FilePath $publishLog | Out-Host
    if ($LASTEXITCODE -ne 0) {
        $tail = (Get-Content $publishLog -Tail 20) -join " | "
        throw "dotnet publish failed for $OutDir : $tail"
    }

    $produced = Join-Path $OutDir "SSABot.exe"
    if (-not (Test-Path $produced)) { throw "dotnet publish did not produce SSABot.exe" }

    $target = Join-Path $dist $ExeName
    Copy-Item -Force $produced $target

    $size = [math]::Round((Get-Item $target).Length / 1MB, 1)
    Write-Host "      $ExeName : $size MB"

    Write-Output $OutDir
}

Write-Host "[5/5] Publishing the single executable (needs .NET 8 Desktop Runtime)..."
$smallDir = Publish-SSABot -OutDir (Join-Path $dist "onefile") -WithRuntime $false -ExeName "SSABot.exe"

$bigDir = $null
if ($SelfContained) {
    Write-Host "      publishing the self contained variant..."
    $bigDir = Publish-SSABot -OutDir (Join-Path $dist "onefile-selfcontained") -WithRuntime $true -ExeName "SSABot-selfcontained.exe"
}

$leftovers = @()
if (Test-Path $smallDir) {
    $leftovers += Get-ChildItem $smallDir -File | Where-Object { $_.Name -ne "SSABot.exe" }
}

if ($leftovers.Count -gt 0) {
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
    Copy-Item -Force (Join-Path $dist "SSABot.exe") (Join-Path $portableSource "SSABot.exe")
    if ($SelfContained) { Copy-Item -Force (Join-Path $dist "SSABot-selfcontained.exe") (Join-Path $portableSource "SSABot-selfcontained.exe") }
    Compress-Archive -Path (Join-Path $portableSource "*") -DestinationPath $portableZip -CompressionLevel Optimal
}

Write-Host ""
Write-Host "Done."
Get-ChildItem $dist -File | ForEach-Object {
    Write-Host ("  " + $_.Name.PadRight(30) + ([math]::Round($_.Length / 1MB, 1)).ToString().PadLeft(8) + " MB")
}
Write-Host ""
