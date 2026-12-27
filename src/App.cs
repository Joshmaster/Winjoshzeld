using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Diagnostics;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("Winjoshzeld")]
[assembly:AssemblyProduct("Winjoshzeld")]
[assembly:AssemblyCompany("Josh")]
[assembly:AssemblyVersion("1.3.6.3")]
namespace Winjoshzeld {
 internal static class Prefs {
    public static readonly string Dir=Environment.GetCommandLineArgs().Skip(1).FirstOrDefault()=="--test"&&!String.Equals(Assembly.GetExecutingAssembly().Location,Machine.Target,StringComparison.OrdinalIgnoreCase)
        ?Path.Combine(Path.GetTempPath(),"wj-smoke-"+Guid.NewGuid().ToString("N"))
        :Path.Combine(Machine.Local,"Winjoshzeld","App");
    public static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    static string FileName {get{return Path.Combine(Dir,"perfil.ini");}}
    public static string Theme="Zonai";
    public static bool Motion=true,NewWindow=false,Multi=true,Lift=true,Replace=false,Resident=false;
    public static int Fps=75;
    public static bool DesktopMenuEnabled=true,RecoverBar;
    public static void Read(){
        Directory.CreateDirectory(Dir);
        if(!File.Exists(FileName))return;
        var cfg=File.ReadAllLines(FileName);
        Theme=cfg.Contains("Theme=Sheikah")?"Sheikah":"Zonai";
        Motion=!cfg.Contains("Motion=False"); Multi=!cfg.Contains("Multi=False");
        NewWindow=cfg.Contains("NewWindow=True"); Lift=!cfg.Contains("Lift=False");
        Replace=cfg.Contains("Replace=True"); Resident=cfg.Contains("Resident=True");
        RecoverBar=cfg.Contains("RecoverBar=True");
        DesktopMenuEnabled=!cfg.Contains("DesktopMenu=False");
        Fps=cfg.Contains("Fps=60")?60:cfg.Contains("Fps=30")?30:75;
    }
    public static void Save(){
        File.WriteAllLines(FileName+".tmp",new[]{"Theme="+Theme,"Motion="+Motion,"NewWindow="+NewWindow,"Multi="+Multi,"Lift="+Lift,"Replace="+Replace,"Resident="+Resident,"Fps="+Fps,"DesktopMenu="+DesktopMenuEnabled,"RecoverBar="+RecoverBar});
        if(File.Exists(FileName))File.Replace(FileName+".tmp",FileName,FileName+".bak");else File.Move(FileName+".tmp",FileName);
    }
 }
 internal class App:Application {
    static Dashboard settings;
    static Window popup;
    static Forms.NotifyIcon tray;
    static bool running;
    public static bool BarRunning {get{return running;}}
    public static bool Exiting;
    public static void Quit(){
        Exiting=true;BarRecovery.Stop();TaskDock.Stop();Current.Shutdown();
    }
    internal static readonly string id="Winjoshzeld."+WindowsIdentity.GetCurrent().User.Value+"."+Process.GetCurrentProcess().SessionId;
    static Mutex mutex;
    [DllImport("kernel32")]static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle h,out uint pid);
    [DllImport("user32")]static extern bool AllowSetForegroundWindow(uint pid);
    static string log {get{return Path.Combine(Prefs.Dir,"erros.log");}}
    public static bool Test;
    public static void Report(string message){
        if(Test){File.AppendAllText(log,message+Environment.NewLine);return;}
        MessageBox.Show(message,"Winjoshzeld",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    static void MainError(Exception ex){
        try {File.AppendAllText(log,DateTime.Now+" "+ex+Environment.NewLine);}catch{}
        if(!Test&&!BarRecovery.Active)Report(ex.Message);
    }
    [STAThread] public static int Main(string[] args){
        if(args.Length>0&&args[0]=="--bar-recovery")return BarRecovery.Watch(args);
        if(SetupWindow.Handles(args))return SetupWindow.Run(args);
        Test=args.Contains("--test");
        try {
            Prefs.Read();
            string arg=args.Length>0?args[0]:"--settings";
            bool resuming=arg=="--resume-bar";
            if(resuming){
                if(args.Length!=2||!int.TryParse(args[1],out BarRecovery.Attempts)||BarRecovery.Attempts<1||
                    BarRecovery.Attempts>3||!Prefs.RecoverBar||!Prefs.Resident)return 2;
                arg="--dock";
            }
            if(arg=="--folder"&&args.Length>1){
                arg=args[1].TrimEnd('"');
                if(arg.Length==2 && arg[1]==':')arg+="\\";
            }
            bool recovery=arg=="--restore" || arg=="--integrate";
            if(!Test){
                bool first;mutex=new Mutex(true,@"Local\"+id,out first);
                if(!first){
                    if(resuming)return 0;
                    if(recovery){Report("Encerre o Winjoshzeld antes de mudar a integração.");return 2;}
                    using(var client=new NamedPipeClientStream(".",id,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)){
                        client.Connect(2500);
                        uint pid;
                        if(GetNamedPipeServerProcessId(client.SafePipeHandle,out pid))AllowSetForegroundWindow(pid);
                        using(var writer=new BinaryWriter(client)) writer.Write(arg);
                    }
                    return 0;
                }
            }else {Prefs.Replace=false;Prefs.Resident=false;Prefs.Theme=args.Contains("Zonai")?"Zonai":"Sheikah";}
            if(recovery){
                bool enable=arg=="--integrate";
                if(enable&&args.Contains("Zonai"))Prefs.Theme="Zonai";
                if(enable&&args.Contains("Sheikah"))Prefs.Theme="Sheikah";
                if(!enable)TaskDock.Recover();
                Integration.Set(enable,enable);
                Prefs.Replace=Prefs.Resident=enable;Prefs.Save();
                return 0;
            }
            var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            UI.Apply();
            app.SessionEnding+=delegate{Exiting=true;BarRecovery.Stop();TaskDock.Stop();};
            app.Exit+=delegate { DesktopClick.Set(false);FolderShortcut.Set(false);if(Exiting||!BarRecovery.Active)TaskDock.Stop();if(tray!=null)tray.Dispose(); };
            app.DispatcherUnhandledException+=delegate(object s,DispatcherUnhandledExceptionEventArgs e){
                if(!BarRecovery.Active)TaskDock.Stop();
                MainError(e.Exception);e.Handled=true;app.Shutdown(1);
            };
            app.Startup+=delegate{
                if(Test) { Smoke(args); return; }
                FolderShortcut.Set(Integration.Folders);
                var t=new Thread(Listen){IsBackground=true}; t.Start();
                if(Prefs.Resident && arg!="--dock")RunDock();
                Dispatch(arg);
            };
            return app.Run();
        }catch(Exception ex){if(!BarRecovery.Active)TaskDock.Stop();MainError(ex);return 1;}
        finally{GC.KeepAlive(mutex);}
    }
    static void Listen(){
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
        while(true){
            try{
                using(var p=new NamedPipeServerStream(id,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.None,4096,4096,acl)){
                    p.WaitForConnection();
                    using(var reader=new BinaryReader(p)){
                        string arg=reader.ReadString();
                        var app=Current;
                        if(app==null||app.Dispatcher.HasShutdownStarted)return;
                        app.Dispatcher.BeginInvoke(new Action(delegate{if(!Exiting)Dispatch(arg);}));
                    }
                }
            }catch(IOException){Thread.Sleep(100);}
        }
    }
    static void Dispatch(string arg){
        if(arg.StartsWith("--",StringComparison.Ordinal))arg=arg.ToLowerInvariant();
        if(arg=="--dock")RunDock();
        else if(arg=="--zonai"||arg=="--sheikah"){
            Prefs.Theme=arg=="--zonai"?"Zonai":"Sheikah";
            if(!running){Prefs.Resident=Prefs.Replace=true;}
            Apply();
        }
        else if(arg=="--settings")Settings();
        else if(arg=="--files")OpenFolder(null);
        else if(arg=="--start")Menu(false);
        else if(arg=="--search")Menu(true);
        else if(Path.IsPathRooted(arg)&&Directory.Exists(arg))OpenFolder(arg);
        else {OpenFolder(null);}
    }
    static void ClosedCheck(object sender,EventArgs e){
        Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
            if(!running&&!Test&&!Current.Windows.OfType<Window>().Any(w=>w.IsVisible))Current.Shutdown();
        }));
    }
    static Rect AvailableArea(Forms.Screen target=null){
        var m=target??Forms.Screen.FromPoint(Forms.Cursor.Position);
        var a=m.WorkingArea;
        double s=TaskDock.Scale;
        double bottom=a.Bottom/s;
        if(running&&(Prefs.Multi||m.Primary))
            bottom=Prefs.Replace?Math.Min(bottom,m.Bounds.Bottom/s-65):bottom-76;
        return new Rect(a.Left/s,a.Top/s,a.Width/s,Math.Max(1,bottom-a.Top/s));
    }
    static void Place(Window w,int offset){
        Rect area=AvailableArea();
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Width=Math.Min(w.Width,area.Width-12);w.Height=Math.Min(w.Height,area.Height-12);
        w.Left=area.Left+Math.Min((area.Width-w.Width)*.5+offset*20,area.Width-w.Width-6);
        w.Top=area.Top+Math.Min((area.Height-w.Height)*.5+offset*16,area.Height-w.Height-6);
    }
    static Files lastFiles;
    public static void OpenFolder(string path){
        if(!Prefs.NewWindow){
            var existing=lastFiles??Current.Windows.OfType<Files>().FirstOrDefault(f=>f.IsVisible);
            if(existing!=null){
                if(existing.WindowState==WindowState.Minimized)existing.WindowState=WindowState.Normal;
                existing.Activate();
                if(path!=null)existing.OpenHere(path);
                return;
            }
        }
        NewFolderWindow(path);
    }
    public static void NewFolderWindow(string path){
        int offset=Current.Windows.OfType<Files>().Count()%5;
        var w=new Files(path);UI.Chrome(w);w.Closed+=ClosedCheck;
        w.Activated+=delegate{lastFiles=w;};
        w.Closed+=delegate{if(lastFiles==w)lastFiles=null;};
        Place(w,offset);
        w.Show();w.Activate();
    }
    public static void Settings(){
        if(settings==null){
            settings=new Dashboard();UI.Chrome(settings);Place(settings,0);
            settings.Closed+=delegate{settings=null;};settings.Closed+=ClosedCheck;
            settings.Show();
        }
        if(settings.WindowState==WindowState.Minimized) settings.WindowState=WindowState.Normal;
        settings.Activate();
    }
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    public static void Menu(bool search,Forms.Screen screen=null,System.Windows.Controls.Button origin=null){
        var previous=GetForegroundWindow();
        uint previousPid;
        uint thread=GetWindowThreadProcessId(previous,out previousPid);
        var launcher=new Launcher(search);
        // Restore only on explicit dismissal, never on launch or external deactivation.
        launcher.ReturnFocus=delegate{
            if(!launcher.IsActive||GetForegroundWindow()!=new WindowInteropHelper(launcher).Handle)return;
            if(origin!=null){
                var dock=Window.GetWindow(origin);
                if(dock!=null&&dock.IsVisible&&origin.IsVisible&&dock.Activate()&&dock.IsActive)origin.Focus();
            }else if(screen!=null&&thread!=0){
                uint pid;
                if(GetWindowThreadProcessId(previous,out pid)==thread&&pid==previousPid)SetForegroundWindow(previous);
            }
        };
        Popup(launcher,screen);
    }
    public static bool PopupOn(Forms.Screen screen){
        return popup!=null && popup.IsVisible &&
            Forms.Screen.FromHandle(new WindowInteropHelper(popup).Handle).DeviceName==screen.DeviceName;
    }
    public static void TogglePanel(Forms.Screen screen,Type kind,Action open){
        if(PopupOn(screen)&&popup.GetType()==kind){
            if(popup is Launcher)((Launcher)popup).Dismiss();else popup.Close();
        }
        else open();
    }
    public static void ToggleMenu(Forms.Screen screen){
        TogglePanel(screen,typeof(Launcher),delegate{Menu(false,screen);});
    }
    public static void Popup(Window w,Forms.Screen screen=null){
        if(popup!=null)popup.Close();
        UI.InitialColor(w);
        var area=AvailableArea(screen);
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Width=Math.Min(w.Width,area.Width-16);
        w.Height=Math.Min(w.Height,area.Height-16);
        double center=w is Launcher?area.Left+area.Width*.5:Forms.Cursor.Position.X/TaskDock.Scale;
        w.Left=Math.Max(area.Left+8,Math.Min(area.Right-w.Width-8,center-w.Width*.5));
        w.Top=area.Bottom-w.Height-8;
        w.Topmost=true;w.ShowInTaskbar=false;popup=w;
        w.Closed+=delegate{if(popup==w)popup=null;};w.Closed+=ClosedCheck;
        w.Deactivated+=delegate{w.Dispatcher.BeginInvoke(new Action(delegate{if(!w.IsActive&&w.IsVisible&&!Test)w.Close();}));};
        w.PreviewKeyDown+=delegate(object o,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Escape&&!e.Handled)w.Close();};
        w.Show();w.Activate();
    }
    public static void RunDock(){
        BarRecovery.Configure(Prefs.RecoverBar&&Prefs.Resident);
        if(!running){
            running=true;
            tray=new Forms.NotifyIcon{Text="Winjoshzeld",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Prefs.Exe),Visible=true};
            tray.DoubleClick+=delegate{Settings();};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Winjoshzeld",null,delegate{Settings();});
            menu.Items.Add("Arquivos",null,delegate{OpenFolder(null);});
            menu.Items.Add("Encerrar",null,delegate{Quit();});
            tray.ContextMenuStrip=menu;
        }
        TaskDock.Start();
        DesktopClick.Set(Prefs.DesktopMenuEnabled);
    }
    public static void Apply(){
        DesktopMenu.DismissExcept(IntPtr.Zero);
        Prefs.Save();FolderShortcut.Set(Integration.Folders);
        var before=UI.Palette();
        UI.Apply();
        foreach(var folder in Current.Windows.OfType<Files>().ToArray())UI.UpdateWindow(folder,before);
        Art.Refresh();
        if(popup!=null)popup.Close();
        if(Prefs.Resident)RunDock();
        else if(running){BarRecovery.Stop();DesktopClick.Set(false);TaskDock.Stop();tray.Dispose();tray=null;running=false;}
        if(settings!=null){settings.Rebuild();UI.Reframe(settings);}
        Settings();
    }
    static void Smoke(string[] args){
        if(args.Contains("validate")) foreach(string n in new[]{"vigilia","pulso","aurora","ocaso","selo","aura","busca","filete"}){
            var c=new Art.Sequence(Prefs.Theme+"."+n);
            c.Draw(0);c.Draw(12345678);
        }
        if(args.Contains("dock"))TaskDock.Start();
        if(args.Contains("files"))OpenFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        if(args.Contains("start"))Menu(false);
        if(args.Contains("search"))Menu(true);
        if(args.Contains("quick"))Popup(new Quick());
        if(args.Contains("calendar"))Popup(new CalendarPanel());
        if(args.Contains("settings"))Settings();
        var stop=new DispatcherTimer{Interval=TimeSpan.FromSeconds(args.Contains("long")?30:7)};
        stop.Tick+=delegate{File.WriteAllText(Path.Combine(Prefs.Dir,"teste.txt"),Art.RenderEvents+" eventos, "+Art.Frames+" quadros, "+Art.Skipped+" atrasos");Quit();};stop.Start();
    }
 }
}
