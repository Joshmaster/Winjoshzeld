[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$CodigoFonte,
    [string]$Instalador=(Join-Path $PSScriptRoot 'Winjoshzeld-Setup.exe'),
    [string]$Portatil=(Join-Path $PSScriptRoot 'Winjoshzeld-portatil.zip'),
    [string]$Casos=(Join-Path $PSScriptRoot 'Casos-Paridade-Windows.json')
)

$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
$expected='AB15753A1EE2A3DEE337263DEFE86EF9EB6AEB136AE676CAB49E143F54B7CCD1'
$expectedPortable='FCCCE728316A92F68E0719BBC200B23FA6754E18BD4E14B971266FB6E88B5C9D'
$source=(Resolve-Path -LiteralPath $CodigoFonte).Path
$setup=(Resolve-Path -LiteralPath $Instalador).Path
$portable=(Resolve-Path -LiteralPath $Portatil).Path
$cases=(Resolve-Path -LiteralPath $Casos).Path
$foreign=@(Get-CimInstance Win32_Process -Filter "Name='Winjoshzeld.exe'" -ErrorAction SilentlyContinue|Where-Object {
    $_.ExecutablePath -and !$_.ExecutablePath.StartsWith($env:TEMP,[StringComparison]::OrdinalIgnoreCase)
})
if($foreign.Count){throw 'Feche o Winjoshzeld instalado antes da auditoria automatizada. O executor não encerra nem testa por cima da sessão pessoal.'}
if((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash -ne $expected){throw 'SHA-256 do instalador divergente.'}
if((Get-FileHash -LiteralPath $portable -Algorithm SHA256).Hash -ne $expectedPortable){throw 'SHA-256 do portátil divergente.'}
foreach($file in 'Build.ps1','qa\Run.ps1','qa\Run-PrivateDesktop.ps1','qa\PrivateDesktop.cs','qa\DragDrop.ps1','qa\Recovery.ps1','qa\Installer.ps1','qa\FirstRow.ps1','qa\Perf.ps1','qa\VerifyPackage.ps1'){
    if(!(Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)){throw "Código incompleto: $file"}
}

$out=Join-Path $PSScriptRoot ('resultados\Agente-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $out -Force|Out-Null
$steps=[Collections.Generic.List[object]]::new()
$failures=[Collections.Generic.List[string]]::new()

$inventory=[ordered]@{
    schema='winjoshzeld-vm-inventory-v1';data=(Get-Date -Format o)
    windows=(Get-CimInstance Win32_OperatingSystem|Select-Object Caption,Version,BuildNumber,OSArchitecture)
    computer=(Get-CimInstance Win32_ComputerSystem|Select-Object Manufacturer,Model,TotalPhysicalMemory,NumberOfLogicalProcessors)
    user=[ordered]@{name=$env:USERNAME;administrator=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)}
    screens=@([Windows.Forms.Screen]::AllScreens|ForEach-Object {[ordered]@{device=$_.DeviceName;primary=$_.Primary;bounds=$_.Bounds.ToString();workingArea=$_.WorkingArea.ToString()}})
    drives=@(Get-CimInstance Win32_LogicalDisk|Select-Object DeviceID,VolumeName,DriveType,Size,FreeSpace)
    tools=[ordered]@{
        winrar=[bool](Get-Command Rar.exe -ErrorAction SilentlyContinue)
        sevenZip=[bool](Get-Command 7z.exe -ErrorAction SilentlyContinue)
        phoneLink=[bool](Get-AppxPackage Microsoft.YourPhone -ErrorAction SilentlyContinue)
        oneDrive=[bool](Get-Process OneDrive -ErrorAction SilentlyContinue)
    }
}
$inventory|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $out '00-inventario.json') -Encoding UTF8
$catalog=Get-Content -LiteralPath $cases -Raw -Encoding UTF8|ConvertFrom-Json
$manual=[ordered]@{schema='winjoshzeld-manual-results-v1';versao=$catalog.versao;gerado=(Get-Date -Format o);casos=@($catalog.casos|ForEach-Object {
    [ordered]@{id=$_.id;area=$_.area;titulo=$_.titulo;modo=$_.modo;esperado=$_.esperado;resultado='Pendente';evidencias=@();observacao=''}
})}
$manual|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $out 'Casos-manuais.json') -Encoding UTF8
Copy-Item -LiteralPath $cases -Destination (Join-Path $out 'Catalogo-de-casos.json')

function Invoke-AuditStep([string]$Id,[scriptblock]$Action){
    $log=Join-Path $out ($Id+'.log')
    $started=Get-Date
    try{
        & $Action *>&1|Tee-Object -FilePath $log
        $steps.Add([pscustomobject]@{id=$Id;resultado='OK';inicio=$started.ToString('o');duracaoMs=[int]((Get-Date)-$started).TotalMilliseconds;log=$log})
    }catch{
        $_|Out-String|Add-Content -LiteralPath $log -Encoding UTF8
        $steps.Add([pscustomobject]@{id=$Id;resultado='FAIL';inicio=$started.ToString('o');duracaoMs=[int]((Get-Date)-$started).TotalMilliseconds;log=$log;erro=$_.Exception.Message})
        $failures.Add($Id+': '+$_.Exception.Message)
    }finally{
        # Uma suíte com falha não pode contaminar a próxima. Encerre somente
        # binários Winjoshzeld criados dentro do Temp pelos próprios ensaios.
        $tempRoot=[IO.Path]::GetFullPath($env:TEMP).TrimEnd('\')+'\'
        Get-CimInstance Win32_Process -ErrorAction SilentlyContinue|Where-Object {
            $_.Name -like 'Winjoshzeld*' -and $_.ExecutablePath -and
            [IO.Path]::GetFullPath($_.ExecutablePath).StartsWith($tempRoot,[StringComparison]::OrdinalIgnoreCase)
        }|ForEach-Object {Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue}
    }
}

$old=(Get-Location).Path
try{
    Set-Location -LiteralPath $source
    $qaScreen=([Windows.Forms.Screen]::AllScreens|Sort-Object {$_.Bounds.Width*$_.Bounds.Height}|Select-Object -First 1).DeviceName
    Invoke-AuditStep '01-interface-privada' {
        $private=& '.\qa\Run-PrivateDesktop.ps1' -Suite full -Screen $qaScreen -Log (Join-Path $out '01-interface-privada-interna.log')
        $private|ConvertTo-Json -Depth 5
        if($private.exitCode){throw "Interface privada falhou: $($private.exitCode)"}
    }
    Invoke-AuditStep '02-arrastar' {& '.\qa\DragDrop.ps1'}
    Invoke-AuditStep '03-recuperacao' {& '.\qa\Recovery.ps1'}
    Invoke-AuditStep '04-instalador-isolado' {& '.\qa\Installer.ps1'}
    Invoke-AuditStep '05-f5-primeira-linha' {& '.\qa\FirstRow.ps1' -Exe $setup -ExpectedHash $expected}
    Invoke-AuditStep '06-desempenho' {
        & '.\qa\Perf.ps1' -RunName (Join-Path $out 'desempenho') -Modes @(
            'Sheikah 30 6500','Zonai 30 6500',
            'Sheikah 60 6500','Zonai 60 6500',
            'Sheikah 75 6500','Zonai 75 6500'
        )
    }
    Invoke-AuditStep '07-setup-audit' {
        & '.\Build.ps1' -Sandbox
        $process=Start-Process '.\bin\Winjoshzeld-Test.exe' -WindowStyle Hidden -PassThru -Wait
        if($process.ExitCode){throw "SetupAudit falhou: $($process.ExitCode)"}
        Get-Content '.\bin\setup-test.log'
    }
    Invoke-AuditStep '08-assinatura' {
        $verify=Join-Path $out 'pacote-verificacao'
        Expand-Archive -LiteralPath $portable -DestinationPath $verify
        Copy-Item -LiteralPath $setup -Destination $verify
        $blocked=$false
        try{& '.\qa\VerifyPackage.ps1' -Bin $verify -Output (Join-Path $out 'trust.json')}
        catch{if($_.Exception.Message -match 'Public distribution blocked'){$blocked=$true;Write-Output $_}else{throw}}
        if(!$blocked){throw 'A assinatura autoassinada não foi bloqueada como distribuição pública.'}
    }
}finally{
    Remove-Item Env:\WJ_MOUSE -ErrorAction SilentlyContinue
    Set-Location -LiteralPath $old
    $assertions=@()
    foreach($step in $steps){
        if(!(Test-Path -LiteralPath $step.log)){continue}
        $lineNumber=0
        foreach($line in Get-Content -LiteralPath $step.log){
            $lineNumber++
            if($line -match '^(OK|FAIL)\s+(.+)$'){
                $assertions+=[ordered]@{suite=$step.id;linha=$lineNumber;resultado=$(if($Matches[1]-eq 'OK'){'OK'}else{'Falhou'});teste=$Matches[2]}
            }
        }
    }
    [ordered]@{schema='winjoshzeld-assertions-v1';versao='1.3.6.7';gerado=(Get-Date -Format o);total=$assertions.Count;falhas=@($assertions|Where-Object resultado -eq 'Falhou').Count;assercoes=$assertions}|
        ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $out 'Assercoes-automaticas.json') -Encoding UTF8
    $failed=if($failures.Count){$failures -join [Environment]::NewLine}else{$null}
    $summary=[ordered]@{
        schema='winjoshzeld-vm-agent-v1';data=(Get-Date -Format o);versao='1.3.6.7'
        instalador=$setup;sha256=$expected;codigo=$source
        resultado=$(if($failed){'FAIL'}else{'OK'});erro=$failed;etapas=$steps
        casosManuais=(Join-Path $out 'Casos-manuais.json');inventario=(Join-Path $out '00-inventario.json')
        observacao='Automação concluída. Instalação real, reinício, integração, paridade dos menus e desinstalação continuam no arquivo Casos-manuais.json.'
    }
    $summary|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $out 'Resumo.json') -Encoding UTF8
}

Write-Output $out
if($failed){throw $failed}
