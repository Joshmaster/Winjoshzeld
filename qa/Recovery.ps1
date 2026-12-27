# Force-stop only the private test binary, with its own profile, mutex and pipe.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$work=Join-Path $env:TEMP ('wj-recovery-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work|Out-Null
$base=Split-Path $PSScriptRoot -Parent
foreach($part in 'src','Assets','app.manifest','Build.ps1'){Copy-Item -LiteralPath (Join-Path $base $part) -Destination $work -Recurse}
$file=Join-Path $work 'src\App.cs'
$code=[IO.File]::ReadAllText($file)
foreach($edit in @(
    @('Path.Combine(Machine.Local,"Winjoshzeld","App")','AppDomain.CurrentDomain.BaseDirectory'),
    @('id="Winjoshzeld."',('id="'+(Split-Path $work -Leaf)+'."')),
    @('TaskDock.Start();','File.WriteAllText(Path.Combine(Prefs.Dir,"ready"),Process.GetCurrentProcess().Id+" "+Prefs.Theme+" "+BarRecovery.Attempts);'),
    @('DesktopClick.Set(Prefs.DesktopMenuEnabled);','DesktopClick.Set(false);')
)){
    if(!$code.Contains($edit[0])){throw "Test adaptation missing: $($edit[0])"}
    $code=$code.Replace($edit[0],$edit[1])
}
[IO.File]::WriteAllText($file,$code,[Text.UTF8Encoding]::new($true))
& "$work\Build.ps1" | Out-Null
$compiled=Join-Path $work 'bin\Winjoshzeld.exe'
$exe=Join-Path $work 'bin\Winjoshzeld-QA.exe'
Move-Item -LiteralPath $compiled -Destination $exe
$helper=Join-Path $work 'bin\Winjoshzeld-Recovery.exe'
$signal=Join-Path $work 'bin\ready'
function Get-TestProcesses {Get-Process -Name Winjoshzeld-QA,Winjoshzeld-Recovery -ErrorAction SilentlyContinue | Where-Object {$_.Path -in $exe,$helper}}
function Wait-TestReady($theme,$attempt){
    for($i=0;$i -lt 70;$i++){
        Start-Sleep -Milliseconds 120
        if(!(Test-Path -LiteralPath $signal)){continue}
        $value=Get-Content -LiteralPath $signal -Raw
        if($value -match "^(\d+) $theme $attempt$"){
            $ownerId=[int]$Matches[1]
            $processes=@(Get-TestProcesses)
            if($processes.Count -eq 2 -and $ownerId -in $processes.Id -and $helper -in $processes.Path){
                Start-Sleep -Milliseconds 500
                if(@(Get-TestProcesses).Count -eq 2){return $ownerId}
            }
        }
    }
    throw "No ready signal for $theme after attempt $attempt"
}
function Stop-TestOwner($ownerId){
    $owner=Get-Process -Id $ownerId
    if($owner.Path -ne $exe){throw 'Unexpected process'}
    $recovery=Get-Process -Name Winjoshzeld-Recovery -ErrorAction Stop | Where-Object Path -eq $helper | Select-Object -First 1
    if(!$recovery -or $recovery.ProcessName -eq $owner.ProcessName){throw 'Recovery helper does not have an independent process name'}
    # Reproduce `Stop-Process -Name Winjoshzeld -Force` without touching a real app.
    Get-Process -Name Winjoshzeld-QA -ErrorAction Stop | Where-Object Path -eq $exe | Stop-Process -Force
}
function Confirm-TestExit {
    Start-Sleep -Milliseconds 1400
    if(@(Get-TestProcesses).Count -ne 0){throw 'Unexpected restart'}
}
foreach($theme in 'Zonai','Sheikah'){
    @("Theme=$theme",'RecoverBar=True','Resident=True','Replace=False','DesktopMenu=False') | Set-Content -LiteralPath "$work\bin\perfil.ini" -Encoding ASCII
    Start-Process -FilePath $exe -ArgumentList '--dock' -WindowStyle Hidden
    $ownerId=Wait-TestReady $theme 0
    Stop-TestOwner $ownerId
    $newId=Wait-TestReady $theme 1
    if($ownerId -eq $newId){throw 'Same process'}
    "OK $theme resumed"
    Start-Process -FilePath $exe -ArgumentList '--settings' -WindowStyle Hidden -Wait
    $el=[Windows.Automation.AutomationElement]
    $condition=[Windows.Automation.PropertyCondition]::new($el::ProcessIdProperty,$newId)
    $name=[Windows.Automation.PropertyCondition]::new($el::NameProperty,'Encerrar o app')
    $exitButton=$null
    for($i=0;$i -lt 40 -and !$exitButton;$i++){
        Start-Sleep -Milliseconds 160
        foreach($w in $el::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$condition)){
            $exitButton=$w.FindFirst([Windows.Automation.TreeScope]::Descendants,$name)
            if($exitButton){break}
        }
    }
    if(!$exitButton){throw 'Settings unavailable after recovery'}
    $exitButton.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Confirm-TestExit
    "OK $theme clean exit"
}
Start-Process -FilePath $exe -ArgumentList '--dock' -WindowStyle Hidden
foreach($attempt in 0..3){
    $ownerId=Wait-TestReady 'Sheikah' $attempt
    Stop-TestOwner $ownerId
}
Confirm-TestExit
'OK recovery limit'
