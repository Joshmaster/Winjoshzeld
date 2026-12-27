param([string]$RunName='bench',[string[]]$Modes=@('Sheikah 75 6500','Zonai 75 6500'),[switch]$Measure)
$ErrorActionPreference='Stop'
$base=Split-Path $PSScriptRoot -Parent
$work=Join-Path $env:TEMP ('wj-perf-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work|Out-Null
foreach($part in 'src','Assets','app.manifest','Build.ps1'){Copy-Item -LiteralPath (Join-Path $base $part) -Destination $work -Recurse}
$build="$work\Build.ps1"
[IO.File]::WriteAllText($build,[IO.File]::ReadAllText($build).Replace('/target:winexe','/target:exe /main:Winjoshzeld.PerfAudit'))
$file="$work\src\App.cs"
[IO.File]::WriteAllText($file,[IO.File]::ReadAllText($file).Replace('Path.Combine(Machine.Local,"Winjoshzeld","App")','AppDomain.CurrentDomain.BaseDirectory'))
Copy-Item -LiteralPath "$PSScriptRoot\PerfAudit.cs" -Destination "$work\src"
& $build | Out-Null
$exe="$work\bin\Winjoshzeld.exe"
$index=0
foreach($mode in $Modes){
 $name="$RunName-$index"
 $prefix=if([IO.Path]::IsPathRooted($name)){[IO.Path]::GetFullPath($name)}else{Join-Path $pwd $name}
 $p=Start-Process -FilePath $exe -ArgumentList $mode -WindowStyle Hidden -PassThru -RedirectStandardOutput "$prefix.txt" -RedirectStandardError "$prefix.err"
 if($Measure){
    $seconds=[Math]::Floor([int]($mode.Split(' ')[2])/1000)-1
    $pm=Start-Process -FilePath (Get-Command PresentMon.exe).Source -ArgumentList ('--session_name WJBench'+$p.Id+' --process_id '+$p.Id+' --delay 3 --timed '+$seconds+' --terminate_after_timed --no_track_input --no_console_stats --v1_metrics --output_file "'+$prefix+'.csv"') -WindowStyle Hidden -PassThru -RedirectStandardError "$prefix.pm.err" -RedirectStandardOutput "$prefix.pm.out"
 }
 if(!$p.WaitForExit(30000)){throw 'test timeout'}
 if($Measure){$null=$pm.WaitForExit(8000);Get-Content "$prefix.pm.err" -First 3}
 Get-Content "$prefix.txt","$prefix.err"
 if($p.ExitCode){throw "test exit $($p.ExitCode)"}
 $index++
}
