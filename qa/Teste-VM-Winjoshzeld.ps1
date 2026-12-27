# Winjoshzeld · uso opcional em VM. Somente lê o sistema e grava arquivos de ensaio nesta pasta.
[CmdletBinding()]
param(
    [ValidateSet('Antes','Instalado','Atualizado','Removido','Amostras')][string]$Etapa='Antes',
    [string]$Instalador=(Join-Path $PSScriptRoot 'Winjoshzeld-Setup.exe')
)
$ErrorActionPreference='Stop'
$version='1.3.6.7'
$expected='C3C3DDF424911F48B54186028701211FDFADCBAF9FE4AD1117AA78BD10216547'
$out=Join-Path $PSScriptRoot "resultados\VM-$version"
if(!(Test-Path -LiteralPath $out)){New-Item -ItemType Directory -Path $out -Force | Out-Null}
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
if($Etapa -eq 'Amostras'){
    $lab=Join-Path $out "Amostras-$stamp"
    New-Item -ItemType Directory -Path $lab |Out-Null
    foreach($folder in 'Pasta 2','Pasta 10'){New-Item -ItemType Directory -Path (Join-Path $lab $folder)|Out-Null}
    foreach($file in 'arquivo 1.txt','arquivo 2.txt','arquivo 10.txt','Ação final.csv','ensaio1.log','ensaio2.TXT','outra2.txt','semextensao','leia.md','Pasta 2\alvo-interno.txt'){
        $path=Join-Path $lab $file
        $n=if($file -eq 'arquivo 10.txt'){2048}else{8}
        [IO.File]::WriteAllBytes($path,[byte[]]::new($n))
        $date=if($n -eq 2048){[datetime]::new(2026,12,22)}else{[datetime]::new(2025,12,10)}
        [IO.File]::SetLastWriteTime($path,$date)
    }
    foreach($folder in 'Pasta 2','Pasta 10'){[IO.Directory]::SetLastWriteTime((Join-Path $lab $folder),[datetime]::new(2025,1,1))}
    Write-Output $lab
    return
}
function Read-SettingHash([string]$subkey,[string]$name){
    $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($subkey)
    if(!$key){return 'ausente'}
    try{
        $value=$key.GetValue($name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if($null -eq $value){return 'ausente'}
        $sha=[Security.Cryptography.SHA256]::Create()
        try{return [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($key.GetValueKind($name).ToString()+'|'+$value))).Replace('-','')}
        finally{$sha.Dispose()}
    }finally{$key.Dispose()}
}
$settings=[ordered]@{}
$cv='Software\Microsoft\Windows\CurrentVersion'
foreach($key in 'Directory\shell\open\command','CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command','Folder\shell\open\command','Folder\shell\explore\command','Directory\shell'){
    foreach($name in '','DelegateExecute'){$settings["$key|$name"]=Read-SettingHash "Software\Classes\$key" $name}
}
$settings['Login']=Read-SettingHash "$cv\Run" 'Winjoshzeld'
$settings['WPF']=Read-SettingHash 'Software\Microsoft\Avalon.Graphics' 'DisableHWAcceleration'
$map=@{
    "$cv\Themes\Personalize"='AppsUseLightTheme SystemUsesLightTheme EnableTransparency'
    "$cv\Explorer\Advanced"='TaskbarAl TaskbarDa ShowTaskViewButton Hidden HideFileExt ShowSuperHidden TaskbarAnimations TaskbarGlomLevel DisablePreviewDesktop ShowStatusBar IconsOnly AutoCheckSelect'
    "$cv\Search"='SearchboxTaskbarMode'
    'Software\Microsoft\Windows\DWM'='ColorPrevalence EnableAeroPeek'
    'Control Panel\Desktop\WindowMetrics'='MinAnimate'
}
foreach($key in $map.Keys){foreach($name in $map[$key].Split(' ')){$settings[$name]=Read-SettingHash $key $name}}
$target=Join-Path $env:LOCALAPPDATA 'Programs\Winjoshzeld\Winjoshzeld.exe'
$profileFile=Join-Path $env:LOCALAPPDATA 'Winjoshzeld\App\perfil.ini'
$shortcut=Join-Path ([Environment]::GetFolderPath('Programs')) 'Winjoshzeld.lnk'
$installed=Test-Path -LiteralPath $target -PathType Leaf
$package=Test-Path -LiteralPath $Instalador -PathType Leaf
$hash=if($package){(Get-FileHash -LiteralPath $Instalador -Algorithm SHA256).Hash}
$report=[ordered]@{
    data=(Get-Date -Format o);etapa=$Etapa;versaoEsperada=$version
    windows=[Environment]::OSVersion.Version.ToString();arquitetura=$env:PROCESSOR_ARCHITECTURE
    runtime=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
    instalador=$hash;hashEsperado=$expected;hashConfere=($hash -eq $expected)
    assinatura=$(if($package){(Get-AuthenticodeSignature -LiteralPath $Instalador).Status.ToString()})
    instalado=$installed;atalho=(Test-Path -LiteralPath $shortcut)
    desinstalador=(Test-Path -LiteralPath "HKCU:\$cv\Uninstall\Winjoshzeld")
    versao=$(if($installed){(Get-Item -LiteralPath $target).VersionInfo.FileVersion})
    copiaConfere=$(if($installed){(Get-FileHash -LiteralPath $target).Hash -eq $expected})
    perfil=$(if(Test-Path -LiteralPath $profileFile){(Get-FileHash -LiteralPath $profileFile).Hash})
    explorerAtivo=[bool](Get-Process -Name explorer -ErrorAction SilentlyContinue)
    ajustes=$settings
}
$baseline=Join-Path $out 'Antes.json'
if($Etapa -eq 'Antes' -and !(Test-Path -LiteralPath $baseline)){$file=$baseline}
else{$file=Join-Path $out "$Etapa-$stamp.json"}
if($Etapa -ne 'Antes' -and (Test-Path -LiteralPath $baseline)){
    $old=Get-Content -LiteralPath $baseline -Raw -Encoding UTF8 | ConvertFrom-Json
    $report['diferencas']=@($settings.Keys | Where-Object {
        $oldValue=$old.ajustes.PSObject.Properties[$_].Value
        $settings[$_] -ne $oldValue
    })
}
$report|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $file -Encoding UTF8
Write-Output $file
if(!$package){Write-Warning 'Instalador ausente. Informe o caminho com -Instalador.'}
elseif($hash -ne $expected){throw 'SHA-256 divergente. Não execute este arquivo.'}
if($Etapa -eq 'Antes' -and $installed){Write-Warning 'Já existe uma instalação. Não é um teste limpo.'}
if($Etapa -in 'Instalado','Atualizado' -and (!$report.copiaConfere -or !$report.atalho -or !$report.desinstalador)){throw 'Instalação incompleta ou cópia divergente.'}
if($Etapa -eq 'Removido' -and ($installed -or $report.atalho -or $report.desinstalador -or $report.diferencas.Count)){Write-Warning 'Há diferenças após a remoção. Confira o JSON.'}
