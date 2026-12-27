param(
    [ValidateSet('filter','focus','full')][string]$Suite='focus',
    [string]$Screen='\\.\DISPLAY2',
    [string]$Log=(Join-Path $PSScriptRoot 'private-desktop.log')
)
$ErrorActionPreference='Stop'
$env:WJ_SCREEN=$Screen
$env:WJ_COMPILE_ONLY='1'
$env:WJ_VIRTUAL_MOUSE='1'
$env:WJ_PRIVATE_DESKTOP='1'
Remove-Item Env:WJ_MOUSE -ErrorAction SilentlyContinue
if($Suite -eq 'focus'){$env:WJ_FOCUS_ONLY='1'}else{Remove-Item Env:WJ_FOCUS_ONLY -ErrorAction SilentlyContinue}
if($Suite -eq 'filter'){$env:WJ_FILTER_ONLY='1'}else{Remove-Item Env:WJ_FILTER_ONLY -ErrorAction SilentlyContinue}
try{$work=(& (Join-Path $PSScriptRoot 'Run.ps1')|Select-Object -Last 1)}finally{Remove-Item Env:WJ_COMPILE_ONLY -ErrorAction SilentlyContinue}
if(!(Test-Path -LiteralPath (Join-Path $work 'bin\Winjoshzeld.exe'))){throw 'Compilação privada não produziu executável'}
if(-not ('WinjoshzeldPrivateDesktop' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot 'PrivateDesktop.cs')}
$name='WinjoshzeldQA-'+[guid]::NewGuid().ToString('N')
$started=Get-Date
$code=[WinjoshzeldPrivateDesktop]::Run((Join-Path $work 'bin\Winjoshzeld.exe'),$Log,$name)
[ordered]@{schema='winjoshzeld.qa.private-desktop.v1';suite=$Suite;screen=$Screen;desktop=$name;
    started=$started.ToString('o');finished=(Get-Date).ToString('o');exitCode=$code;log=$Log;work=$work}
