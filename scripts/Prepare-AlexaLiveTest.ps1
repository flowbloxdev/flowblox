param(
    [Parameter(Mandatory)]
    [ValidatePattern('^arn:aws:lambda:[a-z0-9-]+:\d{12}:function:[A-Za-z0-9_-]+(?::[A-Za-z0-9_-]+)?$')]
    [string]$LambdaArn,
    [Parameter(Mandatory)]
    [ValidatePattern('^https://')]
    [string]$PrivacyPolicyUrl,
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$source = Join-Path $root 'FlowBlox.Alexa\skill-package'
if (!$OutputDirectory) {
    $OutputDirectory = Join-Path $root 'artifacts\voice\live-skill'
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $OutputDirectory) {
    throw 'Output exists; select a fresh directory to preserve existing setup.'
}
$null = [IO.Directory]::CreateDirectory($OutputDirectory)
$destination = Join-Path $OutputDirectory 'skill-package'
Copy-Item -LiteralPath $source -Destination $destination -Recurse
$manifestPath = Join-Path $destination 'skill.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$manifest.manifest.apis.custom.endpoint.uri = $LambdaArn
foreach ($locale in $manifest.manifest.privacyAndCompliance.locales.PSObject.Properties) {
    $locale.Value.privacyPolicyUrl = $PrivacyPolicyUrl
}
$json = $manifest | ConvertTo-Json -Depth 40
if ($json.Contains('REPLACE_WITH_')) {
    throw 'Manifest still contains unresolved deployment settings.'
}
[IO.File]::WriteAllText($manifestPath, $json, [Text.UTF8Encoding]::new($false))
Add-Type -AssemblyName System.IO.Compression.FileSystem
$package = Join-Path $OutputDirectory 'flowblox-alexa-skill-package.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($destination, $package)
Write-Output "Configured skill package: $package"
Write-Output 'Import each interaction model and build it in the Alexa Developer Console; enable Development testing.'
Write-Output 'No AWS resources were created and no skill was published.'