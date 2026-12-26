param([switch]$Setup,[switch]$Sandbox)
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$stage=Join-Path $PSScriptRoot 'Assets'
$bin=Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $bin,$stage -Force | Out-Null
$refs=@('/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll','/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll','/r:Accessibility.dll')
foreach ($r in 'PresentationCore','PresentationFramework','WindowsBase','UIAutomationClient','UIAutomationTypes') { $refs+="/r:$fx\WPF\$r.dll" }
foreach ($theme in 'Zonai','Sheikah'){
  foreach($name in 'aurora','ocaso','pulso','vigilia','aura','selo','busca','filete'){
    $outPath=Join-Path $stage "$theme.$name.def"
    if(!(Test-Path -LiteralPath $outPath)){throw "Missing resource $outPath"}
    $refs+="/resource:$outPath,$theme.$name"
  }
  $ico=Join-Path $stage "$theme.ico"
  $refs+="/resource:$ico,$theme.ico"
}
$src=(Get-ChildItem -Path "$PSScriptRoot\src\*.cs").FullName
$name='Winjoshzeld.exe'
if($Setup){$name='Winjoshzeld-Setup.exe';$refs+='/define:SETUP'}
if($Sandbox){$name='Winjoshzeld-Test.exe';$refs+='/define:SANDBOX';$refs+='/main:Winjoshzeld.SetupAudit'}
$ico=Join-Path $stage 'Zonai.ico'
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /unsafe /win32icon:$ico /win32manifest:"$PSScriptRoot\app.manifest" /out:"$bin\$name" @refs @src
if ($LASTEXITCODE) { throw 'Falha ao compilar' }
Get-Item "$bin\$name" | Select-Object FullName,Length
