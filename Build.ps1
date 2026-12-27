param([switch]$Setup,[switch]$Sandbox,[switch]$Sign)
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if(!(Test-Path -LiteralPath "$fx\csc.exe")){throw 'Microsoft .NET Framework x64 compiler not found'}
foreach($name in 'PresentationCore','PresentationFramework','WindowsBase','UIAutomationClient','UIAutomationTypes'){
  if(!(Test-Path -LiteralPath "$fx\WPF\$name.dll")){throw "Missing WPF assembly: $name"}
}
$stage=Join-Path $PSScriptRoot 'Assets'
$bin=Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $bin,$stage -Force | Out-Null
$refs=@('/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll','/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:Accessibility.dll')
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
if($Sign){
  if($Sandbox){throw 'Sandbox cannot be signed'}
  $refs+='/define:SIGNED'
  $cert=Get-Item 'Cert:\CurrentUser\My\8FF7E287B3D50695BFD63DA7C6E45B175CE19E13'
  if(!$cert.HasPrivateKey -or $cert.NotBefore -gt (Get-Date) -or $cert.NotAfter -lt (Get-Date) -or
    '1.3.6.1.5.5.7.3.3' -notin $cert.EnhancedKeyUsageList.ObjectId){throw 'Signing key unavailable'}
}
if($Setup){$name='Winjoshzeld-Setup.exe';$refs+='/define:SETUP'}
if($Sandbox){$name='Winjoshzeld-Test.exe';$refs+='/define:SANDBOX';$refs+='/main:Winjoshzeld.SetupAudit'}
$ico=Join-Path $stage 'Zonai.ico'
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /unsafe /win32icon:$ico /win32manifest:"$PSScriptRoot\app.manifest" /out:"$bin\$name" @refs @src
if ($LASTEXITCODE) { throw 'Falha ao compilar' }
if($Sign){
  $result=Set-AuthenticodeSignature -FilePath "$bin\$name" -Certificate $cert -HashAlgorithm SHA256 -IncludeChain Signer
  if($result.SignerCertificate.Thumbprint -ne $cert.Thumbprint){throw 'Signing failed'}
  if($result.Status -ne 'Valid'){Write-Warning "Local test signature only. Windows status: $($result.Status). Do not publish."}
  $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$bin\$name"))
  $check=$assembly.GetType('Winjoshzeld.Signature').GetMethod('Verify',[Reflection.BindingFlags]'NonPublic, Static')
  $check.Invoke($null,@("$bin\$name"))
}
Get-Item "$bin\$name" | Select-Object FullName,Length
