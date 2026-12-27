param([Parameter(Mandatory=$true)][string]$Exe,[Parameter(Mandatory=$true)][string]$ExpectedHash)
if((Get-FileHash -LiteralPath $Exe).Hash -ne $ExpectedHash){throw 'SHA-256'}
$ErrorActionPreference='Stop'
if((Get-AuthenticodeSignature $Exe).SignerCertificate.Thumbprint -ne '8FF7E287B3D50695BFD63DA7C6E45B175CE19E13'){throw 'editor'}
if((Get-Item $Exe).VersionInfo.FileVersion -ne '1.3.6.7'){throw 'version'}
(Get-FileHash $Exe).Hash
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase,System.Xaml,System.Windows.Forms,UIAutomationTypes,UIAutomationClient
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class TrialNative{
 [DllImport("user32.dll")]public static extern bool GetKeyboardState(byte[] arr);
 [DllImport("user32.dll")]public static extern bool SetKeyboardState(byte[] arr);
}
"@
$ass=[Reflection.Assembly]::LoadFrom($exe)
$ta=$ass.GetType('Winjoshzeld.App')
$tf=$ass.GetType('Winjoshzeld.Files')
$tu=$ass.GetType('Winjoshzeld.UI')
$tp=$ass.GetType('Winjoshzeld.Prefs')
$ta::Test=$true
$tp::NewWindow=$false
$app=[Activator]::CreateInstance($ta)
$app.ShutdownMode='OnExplicitShutdown'
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($app.Dispatcher))
function Wait-Wpf([int]$ms=100){
 $frame=[Windows.Threading.DispatcherFrame]::new()
 $timer=[Windows.Threading.DispatcherTimer]::new([Windows.Threading.DispatcherPriority]::Background);$timer.Interval=[TimeSpan]::FromMilliseconds($ms)
 $timer.add_Tick({$timer.Stop();$frame.Continue=$false});$timer.Start()
 [Windows.Threading.Dispatcher]::PushFrame($frame)
}
function FieldW($field){$tf.GetField($field,[Reflection.BindingFlags]'Instance,NonPublic,Public').GetValue($script:win)}
function Wait-Ready {Wait-Wpf 110;for($i=0;$i -lt 60 -and (FieldW 'loading');$i++){Wait-Wpf 50};if(FieldW 'loading'){throw 'timeout'}}
function Open-Wpf([string]$theme,[string]$path,[bool]$active=$false){
 $tp::Theme=$theme;$tu::Apply($false)
 $script:win=[Activator]::CreateInstance($tf,@($path))
 $win.WindowStartupLocation='Manual';$win.Width=1220;$win.Height=665;$display=[Windows.Forms.Screen]::AllScreens|Sort-Object {$_.Bounds.Width*$_.Bounds.Height}|Select-Object -First 1
 $win.Left=$display.WorkingArea.Left+12;$win.Top=$display.WorkingArea.Top+12;$win.ShowActivated=$active
 $tu::Chrome($win)
 $win.Show();Wait-Ready;Wait-Wpf 530
 $script:list=FieldW 'list';$script:filter=FieldW 'filter'
 if((FieldW 'current') -ne $path){throw 'wrong folder'}
 "theme=$theme win=$($win.Left),$($win.Top),$($win.ActualWidth),$($win.ActualHeight) visible=$($win.IsVisible)"
}
function Close-Wpf {$win.Close();Wait-Wpf 120}
function Key-Wpf($target,$key,$mod='None'){
 $old=[byte[]]::new(256);$new=[byte[]]::new(256)
 if(![TrialNative]::GetKeyboardState($old)){throw 'key state'}
 if($mod -eq 'Control'){$new[17]=$new[162]=128}
 if($mod -eq 'Alt'){$new[18]=$new[164]=128}
 try{
 if(![TrialNative]::SetKeyboardState($new) -or [Windows.Input.Keyboard]::Modifiers.ToString() -ne $mod){throw 'modifier'}
 $e=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($win),0,[Windows.Input.Key]$key)
 $e.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent;$target.RaiseEvent($e)
 if(!$e.Handled){$e.RoutedEvent=[Windows.Input.Keyboard]::KeyDownEvent;$target.RaiseEvent($e)}
 "key=$mod+$key handled=$($e.Handled)"
 }finally{[void][TrialNative]::SetKeyboardState($old)}
 Wait-Ready
}
Get-Date -Format o

$lab=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('wj-edge-'+[guid]::NewGuid().ToString('N')))
$fail=0
foreach($theme in 'Sheikah','Zonai'){
 $dir=(New-Item -ItemType Directory -Path (Join-Path $lab.FullName $theme)).FullName
 foreach($i in 1..80){[IO.File]::WriteAllText((Join-Path $dir ("item-{0:d3}.txt" -f $i)),'test')}
 Open-Wpf $theme $dir $true
 $viewer=$tf.GetMethod('FindScroll',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($list))
 $first=$list.Items[0].Name
 [IO.File]::WriteAllText("$dir\000.txt",'watch')
 for($k=0;$k -lt 40 -and $list.Items.Count -eq 80;$k++){Wait-Wpf 75}
 Wait-Ready
 $name=$list.Items[[int]$viewer.VerticalOffset].Name
 if($list.Items.Count -ne 81 -or $first -ne $name){$fail++;"FAIL $theme anchor $first -> $name"}else{"OK $theme anchor $first -> $name"}
 $filter.Focus()|Out-Null;$filter.Text='item'; $filter.Select(1,2);$before=FieldW 'request'
 Key-Wpf $filter 'F5'
 if((FieldW 'request') -ne $before+1 -or !$filter.IsKeyboardFocused -or $filter.SelectionLength -ne 2){throw 'F5'}
 "OK $theme F5"
 Close-Wpf
}
$app.Shutdown()
if($fail){throw 'anchor'}
