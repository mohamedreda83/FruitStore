# Builds the site and deploys it to MonsterASP.
# The password comes from $env:DEPLOY_PASSWORD or secrets/deploy-password.txt (git-ignored).
param([switch]$WhatIf)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$site = 'site56046'
$password = $env:DEPLOY_PASSWORD
if (-not $password) { $password = (Get-Content 'secrets/deploy-password.txt' -Raw).Trim() }
if (-not (Test-Path 'appsettings.Production.json')) { throw 'appsettings.Production.json is missing (see appsettings.Production.example.json).' }

if (Test-Path publish) { Remove-Item publish -Recurse -Force }
dotnet publish -c Release -o publish
if ($LASTEXITCODE) { throw 'Build failed.' }

# Never ship local-only files: the server keeps its own App_Data (login keys) and logs.
foreach ($p in 'App_Data', 'secrets', 'logs', 'appsettings.Development.json', 'appsettings.Production.example.json') {
    if (Test-Path "publish/$p") { Remove-Item "publish/$p" -Recurse -Force }
}

$msdeploy = 'C:\Program Files\IIS\Microsoft Web Deploy V3\msdeploy.exe'
$msArgs = @(
    '-verb:sync',
    "-source:contentPath=$PSScriptRoot\publish",
    "-dest:contentPath=$site,computerName=https://$site.siteasp.net:8172/msdeploy.axd?site=$site,userName=$site,password=$password,authType=Basic",
    '-allowUntrusted', '-enableRule:AppOffline', '-enableRule:DoNotDeleteRule'
)
if ($WhatIf) { $msArgs += '-whatif' }
& $msdeploy @msArgs | Out-File deploy.log -Encoding utf8
$code = $LASTEXITCODE
Get-Content deploy.log -Tail 3
if ($code) { throw 'Deploy failed, see deploy.log.' }

# The output holds the real settings, so it does not stay on disk.
Remove-Item publish -Recurse -Force
