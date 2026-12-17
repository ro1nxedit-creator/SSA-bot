[CmdletBinding()]
param(
    [string]$OasisBotSourceDir = "",
    [string]$OasisBotVersion = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$buildRoot = Join-Path $repoRoot "build"
$sourceDir = $OasisBotSourceDir

function Assert-Command([string]$Name, [string]$Help) {
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "$Name is required. $Help"
    }
}

function Get-OasisBotVersion([string]$SourcePath, [string]$Fallback) {
    if ($Fallback) { return $Fallback }
    $projectPath = Join-Path $SourcePath "Application\OasisBot\OasisBot.csproj"
    if (Test-Path $projectPath) {
        [xml]$project = Get-Content $projectPath
        $value = $project.Project.PropertyGroup.InformationalVersion | Where-Object { $_ } | Select-Object -First 1
        if ($value) { return [string]$value }
    }
    return "custom"
}

function Get-RelativePath([string]$Root, [string]$FilePath) {
    $relative = $FilePath.Substring($Root.Length).TrimStart([char[]]@([char]92, [char]47))
    return $relative.Replace([string][char]92, '/')
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-DeflateZip([string]$Root, [string]$Destination, [System.IO.FileInfo[]]$Files) {
    $stream = [System.IO.File]::Create($Destination)
    $archive = $null
    try {
        $archive = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Create, $false)
        foreach ($file in $Files) {
            $relative = Get-RelativePath $Root $file.FullName
            if ([string]::IsNullOrWhiteSpace($relative)) { continue }
            $entry = $archive.CreateEntry($relative, [System.IO.Compression.CompressionLevel]::Optimal)
            $entryStream = $entry.Open()
            $inputStream = [System.IO.File]::OpenRead($file.FullName)
            try { $inputStream.CopyTo($entryStream) }
            finally { $inputStream.Dispose(); $entryStream.Dispose() }
        }
    }
    finally {
        if ($archive) { $archive.Dispose() }
        $stream.Dispose()
    }
}

Assert-Command "git" "Install Git for Windows."
Assert-Command "dotnet" "Install the .NET 8 SDK."
Assert-Command "npm" "Install Node.js LTS."
Assert-Command "cargo" "Install Rust using rustup with the MSVC Windows target."

if (-not $sourceDir) {
    $sourceDir = Join-Path $buildRoot "upstream\OasisBot"
    if (-not (Test-Path (Join-Path $sourceDir "OasisBot.sln"))) {
        if (Test-Path $sourceDir) { Remove-Item -Recurse -Force $sourceDir }
        New-Item -ItemType Directory -Force -Path (Split-Path $sourceDir -Parent) | Out-Null
        Write-Host "Fetching OasisBot source (AGPL-3.0)…" -ForegroundColor Cyan
        git clone --depth 1 --recursive https://github.com/Silkroad-Developer-Community/OasisBot.git $sourceDir
        if ($LASTEXITCODE -ne 0) { throw "Could not clone the OasisBot source repository." }
    }
}

$sourceDir = (Resolve-Path $sourceDir).Path
if (-not (Test-Path (Join-Path $sourceDir "OasisBot.sln"))) {
    throw "OasisBot.sln was not found in -OasisBotSourceDir: $sourceDir"
}

# Keep a user-supplied checkout untouched: the patch is applied in the build's private source copy.
$workingSource = Join-Path $buildRoot "patched-oasisbot"
$defaultSourcePath = [System.IO.Path]::GetFullPath((Join-Path $buildRoot "upstream\OasisBot"))
$sourcePath = [System.IO.Path]::GetFullPath($sourceDir)
if ($sourcePath -ine $defaultSourcePath) {
    if (Test-Path $workingSource) { Remove-Item -Recurse -Force $workingSource }
    New-Item -ItemType Directory -Force -Path $workingSource | Out-Null
    Get-ChildItem -Path $sourceDir -Force | Where-Object { $_.Name -notin @(".git", "Build", "bin", "obj", ".vs", "node_modules") } | ForEach-Object {
        Copy-Item -Path $_.FullName -Destination $workingSource -Recurse -Force
    }
    git -C $workingSource init --quiet
    if ($LASTEXITCODE -ne 0) { throw "Could not prepare a private patched OasisBot source copy." }
    $sourceDir = $workingSource
}

$patchPath = Join-Path $repoRoot "patches\oasisbot-cli-account.patch"
$null = git -C $sourceDir apply --check --unidiff-zero $patchPath 2>$null
if ($LASTEXITCODE -eq 0) {
    git -C $sourceDir apply --unidiff-zero $patchPath
    if ($LASTEXITCODE -ne 0) { throw "Could not apply the OasisBot multi-account patch." }
}
else {
    $null = git -C $sourceDir apply --reverse --check --unidiff-zero $patchPath 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "The OasisBot source does not match the bundled account-selection patch. Use a compatible OasisBot checkout or update patches/oasisbot-cli-account.patch."
    }
    Write-Host "OasisBot account-selection patch is already applied." -ForegroundColor DarkGray
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) {
    throw "Visual Studio Build Tools with MSBuild and the C++ workload are required to build OasisBot."
}
$vsPath = & $vswhere -latest -property installationPath
if (-not $vsPath) { throw "Could not find Visual Studio Build Tools." }
$msbuild = Join-Path $vsPath "MSBuild\Current\Bin\MSBuild.exe"
if (-not (Test-Path $msbuild)) { throw "MSBuild.exe was not found at $msbuild" }

Push-Location $sourceDir
try {
    Write-Host "Restoring OasisBot dependencies…" -ForegroundColor Cyan
    dotnet restore OasisBot.sln
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

    Write-Host "Building the patched x86 OasisBot engine…" -ForegroundColor Cyan
    & $msbuild /p:Configuration=Release /p:Platform=x86 OasisBot.sln
    if ($LASTEXITCODE -ne 0) { throw "The OasisBot solution build failed." }

    $xigncodeProject = Join-Path $sourceDir "Library\RSBot.XigncodeHost\XigncodeHost.vcxproj"
    if (Test-Path $xigncodeProject) {
        & $msbuild /p:Configuration=Release /p:Platform=Win32 $xigncodeProject
        if ($LASTEXITCODE -ne 0) { throw "The XigncodeHost build failed." }
    }

    # Publish an x86 self-contained .NET app so a separate desktop runtime install is not needed.
    $selfContainedDir = Join-Path $buildRoot "self-contained-oasisbot"
    if (Test-Path $selfContainedDir) { Remove-Item -Recurse -Force $selfContainedDir }
    New-Item -ItemType Directory -Force -Path $selfContainedDir | Out-Null
    Write-Host "Publishing OasisBot with its .NET runtime…" -ForegroundColor Cyan
    $publishDirArgument = "-p:PublishDir=$selfContainedDir"
    dotnet publish Application\OasisBot\OasisBot.csproj -c Release -r win-x86 --self-contained true `
        -p:Platform=x86 -p:PublishSingleFile=false -p:DebugSymbols=false -p:DebugType=None `
        $publishDirArgument
    if ($LASTEXITCODE -ne 0) { throw "The self-contained OasisBot publish failed." }
}
finally {
    Pop-Location
}

$portableDir = Join-Path $sourceDir "Build"
$botExe = Join-Path $portableDir "OasisBot.exe"
$selfContainedExe = Join-Path $buildRoot "self-contained-oasisbot\OasisBot.exe"
if (-not (Test-Path $botExe)) { throw "OasisBot.exe was not found in the upstream Build folder: $portableDir" }
if (-not (Test-Path $selfContainedExe)) { throw "The self-contained OasisBot.exe was not generated." }

$version = Get-OasisBotVersion $sourceDir $OasisBotVersion
New-Item -ItemType Directory -Force -Path $buildRoot | Out-Null
$stagingDir = Join-Path $buildRoot "embedded-oasisbot"
$bundlePath = Join-Path $buildRoot "oasisbot-portable.zip"
$sourcePackageDir = Join-Path $buildRoot "oasisbot-source"
$sourceBundlePath = Join-Path $buildRoot "OasisBot-Source.zip"
foreach ($path in @($stagingDir, $sourcePackageDir)) {
    if (Test-Path $path) { Remove-Item -Recurse -Force $path }
    New-Item -ItemType Directory -Force -Path $path | Out-Null
}
foreach ($path in @($bundlePath, $sourceBundlePath)) {
    if (Test-Path $path) { Remove-Item -Force $path }
}

# Put the upstream portable assets and self-contained app side by side at the engine root.
# Never package Build\\User: it may contain the build machine's saved logins and profile data.
Get-ChildItem -Path $portableDir -Force | Where-Object { $_.Name -ne "User" } | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination $stagingDir -Recurse -Force
}
Copy-Item -Path (Join-Path $buildRoot "self-contained-oasisbot\*") -Destination $stagingDir -Recurse -Force

$licensePath = Join-Path $sourceDir "LICENSE"
if (Test-Path $licensePath) {
    Copy-Item $licensePath (Join-Path $stagingDir "LICENSE-OasisBot.txt") -Force
}
$accountPatch = Join-Path $repoRoot "patches\oasisbot-cli-account.patch"
Copy-Item $accountPatch (Join-Path $stagingDir "PATCH-oasisbot-cli-account.patch") -Force

# Ship source corresponding to the patched engine with the one-file binary.
$sourceFiles = Get-ChildItem -Path $sourceDir -Recurse -File -Force | Where-Object {
    $relative = Get-RelativePath $sourceDir $_.FullName
    $parts = $relative -split '/'
    $blocked = $false
    foreach ($part in $parts) {
        if ($part -in @(".git", "Build", "bin", "obj", ".vs", "node_modules")) { $blocked = $true; break }
    }
    -not $blocked
}
foreach ($file in $sourceFiles) {
    $relative = Get-RelativePath $sourceDir $file.FullName
    $destination = Join-Path $sourcePackageDir ($relative.Replace('/', [string][char]92))
    $parent = Split-Path $destination -Parent
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    Copy-Item $file.FullName $destination -Force
}
New-Item -ItemType Directory -Force -Path (Join-Path $sourcePackageDir "patches") | Out-Null
Copy-Item $accountPatch (Join-Path $sourcePackageDir "patches\oasisbot-cli-account.patch") -Force
@"
OasisBot source for the bundled build.
Upstream: https://github.com/Silkroad-Developer-Community/OasisBot
Upstream version: $version
The patch in patches/oasisbot-cli-account.patch makes --account select the saved login and applies --character independently of --account.
The compiled OasisBot engine is self-contained for Windows x86. To reproduce the build, see the upstream README and this repository's scripts/build-one-exe.ps1.
"@ | Set-Content -Encoding UTF8 (Join-Path $sourcePackageDir "OASIS-CONTROL-SOURCE-NOTICE.txt")

$sourceFilesToZip = Get-ChildItem -Path $sourcePackageDir -Recurse -File -Force
Write-Host "Packaging the matching AGPL-3.0 OasisBot source…" -ForegroundColor Cyan
Write-DeflateZip $sourcePackageDir $sourceBundlePath $sourceFilesToZip
Copy-Item $sourceBundlePath (Join-Path $stagingDir "OasisBot-Source.zip") -Force
@"
OasisBot is a separate program from Silkroad Developer Community.
Source: https://github.com/Silkroad-Developer-Community/OasisBot
License: GNU Affero General Public License v3.0 (AGPL-3.0); see LICENSE-OasisBot.txt.
Bundled upstream version: $version
Oasis Control starts OasisBot as a separate process and includes a small source patch so --account selects the requested saved login and --character can be passed independently.
The matching source, including that patch, is available as OasisBot-Source.zip in this runtime directory.
"@ | Set-Content -Encoding UTF8 (Join-Path $stagingDir "THIRD-PARTY-NOTICE.txt")

Write-Host "Compressing the portable engine for embedding…" -ForegroundColor Cyan
$engineFiles = Get-ChildItem -Path $stagingDir -Recurse -File -Force
Write-DeflateZip $stagingDir $bundlePath $engineFiles

Write-Host "Installing locked Tauri frontend dependencies…" -ForegroundColor Cyan
Push-Location $repoRoot
try {
    npm ci
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed." }
}
finally { Pop-Location }

$env:OASISBOT_BUNDLE = $bundlePath
$env:OASISBOT_VERSION = $version
Push-Location $repoRoot
try {
    Write-Host "Building the single-file Tauri executable…" -ForegroundColor Cyan
    npm run tauri -- build --no-bundle
    if ($LASTEXITCODE -ne 0) { throw "Tauri build failed." }
}
finally {
    Pop-Location
    Remove-Item Env:\OASISBOT_BUNDLE -ErrorAction SilentlyContinue
    Remove-Item Env:\OASISBOT_VERSION -ErrorAction SilentlyContinue
}

$exePath = Join-Path $repoRoot "src-tauri\target\release\oasis-control.exe"
if (-not (Test-Path $exePath)) {
    throw "Build completed, but the executable was not found at the expected path: $exePath"
}

Write-Host "`nDone: $exePath" -ForegroundColor Green
Write-Host "This is one executable. On first run it extracts the embedded OasisBot engine and matching source into AppData."
