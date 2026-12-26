# Exercise real WPF buttons with a private registry subtree and temporary profile.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$base=Split-Path $PSScriptRoot -Parent
$id='Winjoshzeld-Test-'+[guid]::NewGuid().ToString('N')
$work=Join-Path ([IO.Path]::GetTempPath()) $id
$registry="HKCU:\Software\$id"
New-Item -ItemType Directory -Path $work|Out-Null
foreach($part in 'src','Assets','app.manifest','Build.ps1'){Copy-Item -LiteralPath (Join-Path $base $part) -Destination $work -Recurse}
function Edit-TestSource($name,$find,$replace){
    $file=Join-Path $work "src\$name.cs"
    $code=[IO.File]::ReadAllText($file)
    if(!$code.Contains($find)){throw "Missing test substitution in $name"}
    [IO.File]::WriteAllText($file,$code.Replace($find,$replace),[Text.UTF8Encoding]::new($true))
}
Edit-TestSource 'Install' '#if SANDBOX' '#if true'
Edit-TestSource 'Install' '"Winjoshzeld-Test-"+Guid.NewGuid().ToString("N")' ('"'+$id+'"')
Edit-TestSource 'Install' '#if !SANDBOX' '#if false'
Edit-TestSource 'Integration' '#if !SANDBOX' '#if false'
Edit-TestSource 'App' 'id="Winjoshzeld."' ('id="'+$id+'."')
Edit-TestSource 'Setup' 'Path.GetTempPath(),"Winjoshzeld-"' 'Machine.Local,"Winjoshzeld-"'
& "$work\Build.ps1" -Setup |Out-Null
$setup=Join-Path $work 'bin\Winjoshzeld-Setup.exe'
$local=Join-Path $work ("Usu"+[char]0xe1+"rio teste")
$target=Join-Path $local 'Programs\Winjoshzeld\Winjoshzeld.exe'
$profilePath=Join-Path $local 'Winjoshzeld\App\perfil.ini'
$el=[Windows.Automation.AutomationElement]
function Invoke-TestButton($process,$label){
    $matchProcess=[Windows.Automation.PropertyCondition]::new($el::ProcessIdProperty,[int]$process.Id)
    $matchLabel=[Windows.Automation.PropertyCondition]::new($el::NameProperty,$label)
    for($i=0;$i -lt 75;$i++){
        Start-Sleep -Milliseconds 200
        foreach($win in $el::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$matchProcess)){
            $button=$win.FindFirst([Windows.Automation.TreeScope]::Descendants,$matchLabel)
            if($button -and $button.Current.IsEnabled){
                $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
                Write-Output "OK $label"
                Start-Sleep -Milliseconds 400
                return
            }
        }
    }
    throw "Button not found: $label"
}
function Assert-Exit($process){
    if(!$process.WaitForExit(18000)){throw "Process timed out $($process.Id)"}
    if($process.ExitCode -ne 0){throw "Unexpected exit $($process.Id) code [$($process.ExitCode)]"}
}
function Confirm-TestPage($process,$action){
    $matchProcess=[Windows.Automation.PropertyCondition]::new($el::ProcessIdProperty,[int]$process.Id)
    $win=$el::RootElement.FindFirst([Windows.Automation.TreeScope]::Children,$matchProcess)
    $button=$win.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new($el::NameProperty,$action))
    $items=$win.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new($el::ControlTypeProperty,[Windows.Automation.ControlType]::CheckBox))
    if($items.Count -lt 2 -or $button.Current.IsEnabled){throw 'Consent missing'}
    foreach($box in $items){
        if($box.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -ne 'Off'){throw 'Consent preselected'}
    }
    foreach($i in 0,1){
        if($button.Current.IsEnabled){throw 'Consent incomplete'}
        $items[$i].GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
        Start-Sleep -Milliseconds 150
    }
    if(!$button.Current.IsEnabled){throw 'Should allow install without certificate trust'}
    Write-Output 'OK explicit consent'
}
foreach($theme in 'Sheikah','Zonai'){
    $p=Start-Process -FilePath $setup -WindowStyle Hidden -PassThru
    Invoke-TestButton $p $theme
    Invoke-TestButton $p 'Continuar'
    $action=if($theme -eq 'Sheikah'){'Instalar'}else{'Atualizar'}
    Confirm-TestPage $p $action
    Invoke-TestButton $p $action
    Invoke-TestButton $p 'Fechar'
    Assert-Exit $p
    if(!(Test-Path -LiteralPath $target) -or (Get-Content -LiteralPath $profilePath -First 1) -ne "Theme=$theme"){throw 'Wrong profile'}
    $p=Start-Process -FilePath $target -ArgumentList "--test validate settings $theme" -WindowStyle Hidden -PassThru
    Assert-Exit $p
    if(Test-Path -LiteralPath (Join-Path $local 'Winjoshzeld\App\erros.log')){throw 'App reported a failure'}
    Write-Output "OK $theme installed executable and artwork"
}
$p=Start-Process -FilePath $target -ArgumentList '--uninstall' -WindowStyle Hidden -PassThru
Assert-Exit $p
Start-Sleep -Seconds 1
$child=Get-Process -Name 'Winjoshzeld-*'|Where-Object {$_.Path -and (Split-Path $_.Path -Parent) -eq $local}|Select-Object -First 1
if(!$child){throw 'Uninstaller not found'}
$null=$child.Handle
Invoke-TestButton $child 'Desinstalar'
Invoke-TestButton $child 'Concluir'
Assert-Exit $child
if((Test-Path -LiteralPath $target) -or (Test-Path -LiteralPath "$registry\Software\Microsoft\Windows\CurrentVersion\Uninstall\Winjoshzeld")){throw 'Uninstall incomplete'}
if($id -match '^Winjoshzeld-Test-[a-f0-9]{32}$' -and (Resolve-Path -LiteralPath $work).ProviderPath -eq [IO.Path]::GetFullPath([IO.Path]::Combine([IO.Path]::GetTempPath(),$id))){
    Remove-Item -LiteralPath $registry -Recurse -Force
    Remove-Item -LiteralPath $work -Recurse -Force
}
Write-Output 'OK installer lifecycle'
