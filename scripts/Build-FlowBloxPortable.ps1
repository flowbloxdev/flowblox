<#
.SYNOPSIS
Builds a self-contained Windows x64 portable ZIP without native ONNX runtimes.
#>
param(
    [string]$Tag,
    [string]$Configuration = 'Release'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ($Tag) {
    $version = & (Join-Path $PSScriptRoot 'Get-FlowBloxReleaseVersion.ps1') -Tag $Tag
}
else {
    [xml]$project = Get-Content -LiteralPath (Join-Path $repoRoot 'FlowBlox.Avalonia/FlowBlox.Avalonia.csproj')
    $version = $project.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}

# Each invocation owns a fresh staging directory; never package a developer's existing bin output.
$outputRoot = Join-Path $repoRoot 'artifacts/portable'
$staging = Join-Path $outputRoot ('staging-' + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $staging 'FlowBlox'
New-Item -ItemType Directory -Path $payload -Force | Out-Null

foreach ($name in @('FlowBlox.Avalonia', 'FlowBlox.CLI', 'FlowBlox.RunnerHost')) {
    $projectOutput = Join-Path $staging $name
    $publishArguments = @(
        'publish', (Join-Path $repoRoot "$name/$name.csproj"),
        '-c', $Configuration, '-r', 'win-x64', '--self-contained', 'true',
        '-o', $projectOutput,
        '-p:FlowBloxPortable=true', '-p:PublishRunnerHost=false',
        '-p:DebugType=None', '-p:DebugSymbols=false',
        "-p:Version=$version", "-p:AssemblyVersion=$version.0", "-p:FileVersion=$version.0"
    )
    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Portable publish failed for $name with exit code $LASTEXITCODE."
    }

    foreach ($file in Get-ChildItem -LiteralPath $projectOutput -Recurse -File) {
        # Native NuGet packages can carry large debug symbols even when DebugType=None.
        if ($file.Extension -eq '.pdb') {
            continue
        }

        $relative = $file.FullName.Substring($projectOutput.Length).TrimStart('\', '/')
        $destination = Join-Path $payload $relative
        if (Test-Path -LiteralPath $destination) {
            if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $destination).Hash) {
                throw "Portable publish conflict: $relative ($name)."
            }
            continue
        }
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination
    }
}

foreach ($required in @('FlowBlox.exe', 'FlowBlox.CLI.exe', 'FlowBlox.RunnerHost.exe', 'coreclr.dll', 'hostfxr.dll', 'PresentationFramework.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $payload $required) -PathType Leaf)) {
        throw "Required portable file missing: $required"
    }
}
$excluded = Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {
    $_.Name -match '^(onnxruntime|DirectML).*\.dll$|^FlowBlox\.(WorkerService|WebServer)\.' -or
    $_.FullName -match '[\\/]onnxruntimes(genai)?[\\/]'
}
if ($excluded) {
    throw "Unexpected portable payload files: $($excluded.FullName -join ', ')"
}
Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE.txt') -Destination $payload
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/portable.md') -Destination (Join-Path $payload 'README.md')

$zipName = "FlowBlox_${version}_win-x64_portable.zip"
$zipPath = Join-Path $outputRoot $zipName
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
[System.IO.Compression.ZipFile]::CreateFromDirectory($payload, $zipPath)
$checksum = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText("$zipPath.sha256", "$checksum  $zipName`n", [System.Text.UTF8Encoding]::new($false))
Write-Host "Portable ZIP: $zipPath"
Write-Host "Unpacked payload for local testing: $payload"
