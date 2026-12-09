param(
    [string]$SkillApiSource='C:\Projekte\other\flowblox-skill-api',
    [string]$Php='C:\xampp\php\php.exe'
)
$ErrorActionPreference='Stop'
$repository=Split-Path $PSScriptRoot -Parent
$env:FLOWBLOX_SKILL_API_SOURCE=$SkillApiSource
$env:FLOWBLOX_TEST_PHP=$Php
$env:FLOWBLOX_RUN_SKILL_DB_TESTS='1'
& $Php (Join-Path $SkillApiSource 'tests\run.php')
if($LASTEXITCODE -ne 0){throw 'PHP/MySQL tests failed.'}
dotnet test (Join-Path $repository 'FlowBlox.Integrations.Tests\FlowBlox.Integrations.Tests.csproj') --no-restore --verbosity minimal
if($LASTEXITCODE -ne 0){throw 'Alexa/client integration tests failed.'}
dotnet test (Join-Path $repository 'FlowBlox.WebServer.Tests\FlowBlox.WebServer.Tests.csproj') --no-restore --verbosity minimal -p:PublishRunnerHost=false
if($LASTEXITCODE -ne 0){throw 'WebServer speech tests failed.'}