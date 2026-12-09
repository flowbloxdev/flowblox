param([string]$Configuration='Release',[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$binaryRoot=Join-Path $root "FlowBlox.Alexa\bin\$Configuration\net10.0"
if(!$OutputDirectory){$OutputDirectory=Join-Path $root 'artifacts\voice'}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
foreach($required in @('FlowBlox.Alexa.dll','FlowBlox.Alexa.deps.json','FlowBlox.Alexa.runtimeconfig.json')){
 if(!(Test-Path -LiteralPath (Join-Path $binaryRoot $required))){throw 'Compile/test the selected configuration before packaging.'}
}
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Package($target,$source,$files){
 if(Test-Path -LiteralPath $target){throw 'Package already exists; choose a fresh output directory.'}
 $stream=[IO.File]::Open($target,[IO.FileMode]::CreateNew)
 $archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
 try{
  foreach($file in $files){
   $relative=$file.FullName.Substring($source.Length+1).Replace('\','/')
   [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal)|Out-Null
  }
 }finally{$archive.Dispose();$stream.Dispose()}
 Get-FileHash -LiteralPath $target | Select-Object Path,Hash
}
$binaryRoot=(Resolve-Path -LiteralPath $binaryRoot).Path
$binaries=Get-ChildItem -LiteralPath $binaryRoot -Recurse -File | Where-Object {
 ($_.Extension -eq '.dll' -and $_.Name -ne 'FlowBlox.Integrations.resources.dll') -or $_.Name -in @('FlowBlox.Alexa.deps.json','FlowBlox.Alexa.runtimeconfig.json')
}
Package (Join-Path $OutputDirectory 'flowblox-alexa-lambda.zip') $binaryRoot $binaries
$skillRoot=(Resolve-Path -LiteralPath (Join-Path $root 'FlowBlox.Alexa\skill-package')).Path
Package (Join-Path $OutputDirectory 'flowblox-alexa-skill-package.zip') $skillRoot (Get-ChildItem -LiteralPath $skillRoot -Recurse -File | Where-Object { $_.Extension -in @('.json','.png') })