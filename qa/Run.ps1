$ErrorActionPreference='Stop'
$base=Split-Path $PSScriptRoot -Parent
$work=Join-Path $env:TEMP ('wj-qa-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work|Out-Null
foreach($part in 'src','Assets','app.manifest','Build.ps1'){Copy-Item -LiteralPath (Join-Path $base $part) -Destination $work -Recurse}
$utf=[Text.UTF8Encoding]::new($true)
function Edit-Sandbox([string]$name,[string]$find,[string]$replace){
 $file=Join-Path $work $name
 $data=[IO.File]::ReadAllText($file)
 if(!$data.Contains($find)){throw "Faltou adaptar $name / $find"}
 [IO.File]::WriteAllText($file,$data.Replace($find,$replace),$utf)
}
Edit-Sandbox 'Build.ps1' "'UIAutomationTypes'" "'UIAutomationTypes','UIAutomationProvider'"
Edit-Sandbox 'Build.ps1' '/target:winexe' '/target:exe /main:Winjoshzeld.Audit'
Edit-Sandbox 'src\App.cs' 'Path.Combine(Machine.Local,"Winjoshzeld","App")' 'Audit.Root'
Edit-Sandbox 'src\App.cs' 'Forms.Screen.FromPoint(Forms.Cursor.Position)' 'Audit.Display'
Edit-Sandbox 'src\App.cs' 'Forms.Cursor.Position.X/TaskDock.Scale' '(Audit.Display.Bounds.Left+Audit.Display.Bounds.Width*.75)/TaskDock.Scale'
if($env:WJ_MOUSE -eq '1'){Edit-Sandbox 'src\App.cs' 'if(!w.IsActive&&w.IsVisible&&!Test)' 'if(!w.IsActive&&w.IsVisible)'}
Edit-Sandbox 'src\Dashboard.cs' 'if(App.Test)return;' ''
Edit-Sandbox 'src\Dashboard.cs' 'Integration.Set(' 'Audit.Set('
Edit-Sandbox 'src\Dashboard.cs' 'App.Apply();' 'Prefs.Save();'
Edit-Sandbox 'src\Dashboard.cs' 'App.Quit)' 'Audit.Exit)'
Edit-Sandbox 'src\Dock.cs' 'Process.Start(System.IO.Path.Combine(Environment.SystemDirectory,"taskmgr.exe"))' 'Audit.Cmd("taskmgr")'
Edit-Sandbox 'src\Dock.cs' 'Process.Start("ms-settings:taskbar")' 'Audit.Cmd("settings")'
Edit-Sandbox 'src\BarPins.cs' 'Launcher.StartPinned(Id);' 'Audit.Cmd("pin:"+Id);'
Edit-Sandbox 'src\Dock.cs' 'Pick(h);' 'Audit.Cmd("pick");'
Edit-Sandbox 'src\Dock.cs' 'list.IsOpen=true;' 'Audit.Overflow=list;'
Edit-Sandbox 'src\Launcher.cs' 'else Apps(entry);' 'else Audit.Cmd("launch");'
Edit-Sandbox 'src\Launcher.cs' 'if (!LockWorkStation())' 'if (!Audit.Cmd(op))'
Edit-Sandbox 'src\Launcher.cs' 'if (!SetSuspendState(0,0,0))' 'if (!Audit.Cmd(op))'
Edit-Sandbox 'src\Launcher.cs' 'Process.Start(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),' 'Audit.Cmd('
Edit-Sandbox 'src\Quick.cs' 'Process.Start(url)' 'Audit.Cmd(url)'
Edit-Sandbox 'src\Quick.cs' 'var volume=(Volume)obj;' 'var volume=new Audit.Audio();'
Edit-Sandbox 'src\Files.cs' 'var result=new List<Entry>();' 'Audit.ReadGate.Wait(token);var result=new List<Entry>();'
Edit-Sandbox 'src\Files.cs' 'Clipboard.' 'Audit.Clip.'
Edit-Sandbox 'src\Files.cs' 'int error=SHFileOperation(ref op);' 'int error=Audit.Transfer(action,files,destination,op.flags);'
Edit-Sandbox 'src\Files.cs' 'CreateZip(files,target);' 'Audit.ZipGate.Wait();CreateZip(files,target);'
Edit-Sandbox 'src\Files.cs' 'SHObjectProperties(owner,2,path,null)' 'Audit.Cmd("properties:"+path)'
Edit-Sandbox 'src\Files.cs' 'Process.Start(System.IO.Path.Combine(Environment.SystemDirectory,"SystemPropertiesAdvanced.exe"))' 'Audit.Cmd("advanced")'
Edit-Sandbox 'src\Files.cs' 'try{Process.Start(new ProcessStartInfo("ms-settings:about"){UseShellExecute=true});}' 'try{Audit.Cmd("ms-settings:about");}'
Edit-Sandbox 'src\DesktopMenu.cs' 'shell.More(new WindowInteropHelper(this).Handle,x,y);' 'Audit.Cmd("more");'
Edit-Sandbox 'src\DesktopMenu.cs' 'shell.Invoke(id);' 'Audit.Cmd("verb"+id);'
Copy-Item -LiteralPath "$PSScriptRoot\Audit.cs","$PSScriptRoot\FocusAudit.cs","$PSScriptRoot\FilterAudit.cs" -Destination "$work\src"
& "$work\Build.ps1"|Out-Null
Write-Output $work
if($env:WJ_COMPILE_ONLY -eq '1'){return}
& "$work\bin\Winjoshzeld.exe"
if($LASTEXITCODE){throw "Falhas na auditoria"}
