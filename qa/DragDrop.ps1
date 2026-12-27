# Interactive desktop test. Uses only temporary sample files and a local drop receiver.
$ErrorActionPreference='Stop'
$work=Join-Path $env:TEMP ('wj-drag-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$base=Split-Path $PSScriptRoot -Parent
foreach($part in 'src','Assets','app.manifest','Build.ps1'){Copy-Item -LiteralPath (Join-Path $base $part) -Destination $work -Recurse}
$build=Join-Path $work 'Build.ps1'
$path=Join-Path $work 'src\App.cs'
[IO.File]::WriteAllText($build,[IO.File]::ReadAllText($build).Replace('/target:winexe','/target:exe /main:Winjoshzeld.DragAudit'))
[IO.File]::WriteAllText($path,[IO.File]::ReadAllText($path).Replace('Path.Combine(Machine.Local,"Winjoshzeld","App")','AppDomain.CurrentDomain.BaseDirectory'))
Copy-Item -LiteralPath "$PSScriptRoot\DragAudit.cs" -Destination "$work\src"
& $build|Out-Null
& "$work\bin\Winjoshzeld.exe" @args
if($LASTEXITCODE){throw 'Drag test failed'}
