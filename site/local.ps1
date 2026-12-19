$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$root=Join-Path $env:LOCALAPPDATA 'FishOver'
[void][IO.Directory]::CreateDirectory($root)
$env:HUD_DB=Join-Path $root 'local-site.sqlite'
$env:HUD_URL='http://127.0.0.1:8787'
$env:PORT='8787'
$config=Join-Path $root 'site.txt'
if(!(Test-Path -LiteralPath $config)){
 node server.mjs invite $config
 if($LASTEXITCODE){throw 'Invite failed'}
}elseif((Get-Content $config -First 1) -ne $env:HUD_URL){throw 'Another site is configured. Existing key unchanged.'}
node server.mjs
