<#
.SYNOPSIS
    Builds the release artifacts for Dynamic Island for Windows.

.DESCRIPTION
    Produces, in ./artifacts:
      DynamicIsland-<version>-win-x64.exe                  self-contained single file (no .NET needed)
      DynamicIsland-<version>-win-x64-portable.zip         the same exe zipped
      DynamicIsland-<version>-win-x64-framework-dependent.zip  small build, needs the .NET 8 Desktop Runtime
      SHA256SUMS.txt                                        checksums of everything above

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build/publish.ps1
#>
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    # Overrides <Version> from the .csproj (used by the release workflow, e.g. -VersionOverride 1.1.0)
    [string]$VersionOverride = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'DynamicIsland.csproj'
$artifacts = Join-Path $root 'artifacts'
$work = Join-Path $root 'obj\publish-work'

[xml]$csproj = Get-Content $project
$version = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if ($VersionOverride) { $version = $VersionOverride }
Write-Host "Building Dynamic Island v$version ($Runtime)" -ForegroundColor Cyan

Remove-Item -Recurse -Force $artifacts, $work -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $artifacts, $work | Out-Null

# 1) self-contained single file
$sc = Join-Path $work 'self-contained'
dotnet publish $project -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=true -p:Version=$version -o $sc
if ($LASTEXITCODE -ne 0) { throw 'self-contained publish failed' }

$exeName = "DynamicIsland-$version-$Runtime.exe"
Copy-Item (Join-Path $sc 'DynamicIsland.exe') (Join-Path $artifacts $exeName)

$portableDir = Join-Path $work 'portable'
New-Item -ItemType Directory -Force $portableDir | Out-Null
Copy-Item (Join-Path $sc 'DynamicIsland.exe') $portableDir
Copy-Item (Join-Path $root 'LICENSE'), (Join-Path $root 'README.md') $portableDir
Compress-Archive -Path (Join-Path $portableDir '*') -DestinationPath (Join-Path $artifacts "DynamicIsland-$version-$Runtime-portable.zip")

# 2) framework-dependent single file (small, needs .NET 8 Desktop Runtime)
$fd = Join-Path $work 'framework-dependent'
dotnet publish $project -c $Configuration -r $Runtime --self-contained false `
    -p:PublishSingleFile=true -p:Version=$version -o $fd
if ($LASTEXITCODE -ne 0) { throw 'framework-dependent publish failed' }
Copy-Item (Join-Path $root 'LICENSE'), (Join-Path $root 'README.md') $fd
Compress-Archive -Path (Join-Path $fd '*') -DestinationPath (Join-Path $artifacts "DynamicIsland-$version-$Runtime-framework-dependent.zip")

# 3) checksums
$sums = Get-ChildItem $artifacts -File | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name
}
$sums | Set-Content -Encoding ascii (Join-Path $artifacts 'SHA256SUMS.txt')

Write-Host "`nArtifacts:" -ForegroundColor Green
Get-ChildItem $artifacts | Format-Table Name, @{ n = 'Size (MB)'; e = { [math]::Round($_.Length / 1MB, 1) } } -AutoSize
