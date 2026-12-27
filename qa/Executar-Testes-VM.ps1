[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$CodigoFonte,
    [string]$Instalador=(Join-Path $PSScriptRoot 'Winjoshzeld-Setup.exe'),
    [string]$Portatil=(Join-Path $PSScriptRoot 'Winjoshzeld-portatil.zip')
)

$ErrorActionPreference='Stop'
$expected='9B92192C2496D5D17B34C72C1EC5B21E456F76A67006419F2B8AC1DA4536E9C8'
$expectedPortable='A52702BCEE32636C09501A0F788535A5E0A3A386A0C30C47EF4A96BCA19C0FD6'
$source=(Resolve-Path -LiteralPath $CodigoFonte).Path
$setup=(Resolve-Path -LiteralPath $Instalador).Path
$portable=(Resolve-Path -LiteralPath $Portatil).Path
if((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash -ne $expected){throw 'SHA-256 do instalador divergente.'}
if((Get-FileHash -LiteralPath $portable -Algorithm SHA256).Hash -ne $expectedPortable){throw 'SHA-256 do portátil divergente.'}
foreach($file in 'Build.ps1','qa\Run.ps1','qa\DragDrop.ps1','qa\Recovery.ps1','qa\Installer.ps1','qa\FirstRow.ps1','qa\Perf.ps1','qa\VerifyPackage.ps1'){
    if(!(Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)){throw "Código incompleto: $file"}
}

$out=Join-Path $PSScriptRoot ('resultados\Agente-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $out -Force|Out-Null
$steps=[Collections.Generic.List[object]]::new()
$failed=$null

function Invoke-AuditStep([string]$Id,[scriptblock]$Action){
    $log=Join-Path $out ($Id+'.log')
    $started=Get-Date
    try{
        & $Action *>&1|Tee-Object -FilePath $log
        $steps.Add([pscustomobject]@{id=$Id;resultado='OK';inicio=$started.ToString('o');duracaoMs=[int]((Get-Date)-$started).TotalMilliseconds;log=$log})
    }catch{
        $_|Out-String|Add-Content -LiteralPath $log -Encoding UTF8
        $steps.Add([pscustomobject]@{id=$Id;resultado='FAIL';inicio=$started.ToString('o');duracaoMs=[int]((Get-Date)-$started).TotalMilliseconds;log=$log;erro=$_.Exception.Message})
        throw
    }
}

$old=(Get-Location).Path
try{
    Set-Location -LiteralPath $source
    $env:WJ_MOUSE='1'
    Invoke-AuditStep '01-interface' {& '.\qa\Run.ps1'}
    Invoke-AuditStep '02-arrastar' {& '.\qa\DragDrop.ps1'}
    Invoke-AuditStep '03-recuperacao' {& '.\qa\Recovery.ps1'}
    Invoke-AuditStep '04-instalador-isolado' {& '.\qa\Installer.ps1'}
    Remove-Item Env:\WJ_MOUSE -ErrorAction SilentlyContinue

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
}catch{
    $failed=$_.Exception.Message
}finally{
    Remove-Item Env:\WJ_MOUSE -ErrorAction SilentlyContinue
    Set-Location -LiteralPath $old
    $summary=[ordered]@{
        schema='winjoshzeld-vm-agent-v1';data=(Get-Date -Format o);versao='1.3.6.4'
        instalador=$setup;sha256=$expected;codigo=$source
        resultado=$(if($failed){'FAIL'}else{'OK'});erro=$failed;etapas=$steps
        observacao='A instalação real, reinício, integração e desinstalação devem ser preenchidos no roteiro.'
    }
    $summary|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $out 'Resumo.json') -Encoding UTF8
}

Write-Output $out
if($failed){throw $failed}
