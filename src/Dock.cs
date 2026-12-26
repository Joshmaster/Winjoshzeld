using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;
namespace Winjoshzeld {
 internal class TaskDock:Window {
    delegate bool Visitor(IntPtr h,IntPtr state);
    [DllImport("user32")] static extern bool EnumWindows(Visitor callback,IntPtr state);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int count);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder id);
    [DllImport("user32",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32",EntryPoint="GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr h,int index);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Bounds r);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,uint key,out int value,int size);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,int mods,int key);
    [StructLayout(LayoutKind.Sequential)] struct Bounds{public int l,t,r,b;}
    static readonly List<TaskDock> bars=new List<TaskDock>();
    static readonly HashSet<IntPtr> hidden=new HashSet<IntPtr>();
    static readonly DispatcherTimer timer=new DispatcherTimer{ Interval=TimeSpan.FromMilliseconds(480) };
    static string monitors;
    static IntPtr active;
    static DateTime reveal;
    static bool replacing,clearing;
    static TaskDock(){timer.Tick+=delegate{Update();};}
    public static double Scale{get{using(var g=System.Drawing.Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96.0;}}
    static string LayoutKey(){return string.Join(";",Screen.AllScreens.Select(m=>m.DeviceName+m.Bounds.ToString()));}
    public static void Start(){
        bool keepHidden=replacing&&Prefs.Replace&&monitors==LayoutKey()&&
            bars.Count==Screen.AllScreens.Count(m=>Prefs.Multi||m.Primary);
        var previous=keepHidden?bars.ToArray():new TaskDock[0];
        if(keepHidden){
            foreach(var b in previous) b.HideShortcuts();
            bars.Clear();
        }else Clear(true);
        monitors=LayoutKey();replacing=Prefs.Replace;
        reveal=DateTime.MinValue;
        foreach(var m in Screen.AllScreens){
            if(!Prefs.Multi&&!m.Primary)continue;
            var w=new TaskDock(m);bars.Add(w);w.Show();
            if(m.Primary&&!App.Test){
                var h=new WindowInteropHelper(w).Handle;
                HwndSource.FromHwnd(h).AddHook(Shortcut);
                RegisterHotKey(h,90,0x4003,0x20); RegisterHotKey(h,91,0x4003,0x45);
            }
        }
        Update();timer.Start();
        if(previous.Length!=0)App.Current.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{
            clearing=true;
            try{foreach(var b in previous)b.Close();}finally{clearing=false;}
        }));
    }
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    void HideShortcuts(){
        var h=new WindowInteropHelper(this).Handle;
        if(screen.Primary){UnregisterHotKey(h,90);UnregisterHotKey(h,91);}
    }
    static IntPtr Shortcut(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x312){
            if((int)w==90)App.ToggleMenu(Screen.FromPoint(System.Windows.Forms.Cursor.Position));if((int)w==91)App.OpenFolder(null);handled=true;
        }
        return IntPtr.Zero;
    }
    static void Restore(){foreach(IntPtr h in hidden)if(Tray(Class(h)))ShowWindowAsync(h,8);hidden.Clear();}
    public static void Recover(){
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(Tray(Class(h))&&!IsWindowVisible(h)) ShowWindowAsync(h,8);
            return true;
        },IntPtr.Zero);
    }
    public static void Stop(){Clear(true);}
    static void Clear(bool restore){
        timer.Stop();if(restore)Restore();
        clearing=true;
        try{foreach(var b in bars.ToArray())b.Close();}finally{bars.Clear();clearing=false;}
    }
    static bool Tray(string c){return c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd";}
    static string Class(IntPtr h){var s=new StringBuilder(128);GetClassName(h,s,128);return s.ToString();}
    static void Update(){
        if(monitors!=LayoutKey()){Start();return;}
        var windows=new Dictionary<IntPtr,string>(); active=GetForegroundWindow();
        bool native=DateTime.UtcNow<reveal,selecting=false;
        EnumWindows(delegate(IntPtr h,IntPtr ignored){
            if(!IsWindowVisible(h))return true;
            string c=Class(h);
            if(c=="SnipOverlayRootWindow"){
                selecting=true;
                return true;
            }
            if(Tray(c)){
                if(replacing&&(!native||selecting)&&(Prefs.Multi||c=="Shell_TrayWnd")){hidden.Add(h);ShowWindowAsync(h,0);}
                return true;
            }
            if(c=="Progman"||c=="WorkerW"||c=="Windows.UI.Core.CoreWindow"||c=="XamlExplorerHostIslandWindow")return true;
            Bounds bounds;
            if(!IsIconic(h)&&GetWindowRect(h,out bounds)&&(bounds.r-bounds.l<8||bounds.b-bounds.t<8))return true;
            int style=GetWindowLong(h,-20);
            if((style&0x80)!=0||(GetWindow(h,4)!=IntPtr.Zero&&(style&0x40000)==0))return true;
            int cloaked;DwmGetWindowAttribute(h,14,out cloaked,4);if(cloaked!=0)return true;
            var s=new StringBuilder(220);
            if(GetWindowText(h,s,220)>0)windows[h]=s.ToString();
            return true;
        },IntPtr.Zero);
        // The selection overlay spans the desktop. It isn't a full-screen game
        // on just the foreground monitor. Leave both screens to Windows until
        // the user has selected a region or dismissed the overlay.
        if(selecting)reveal=DateTime.MinValue;
        else if(native)Restore();
        Bounds r;GetWindowRect(active,out r);
        var cls=Class(active);
        foreach(var w in bars){
            var b=w.screen.Bounds;
            bool game=r.l<=b.Left&&r.t<=b.Top&&r.r>=b.Right&&r.b>=b.Bottom&&cls!="Progman"&&cls!="WorkerW"&&!Tray(cls)&&cls!="Windows.UI.Core.CoreWindow";
            if(selecting||game||native){if(w.IsVisible)w.Hide();continue;}
            if(!w.IsVisible)w.Show();
            w.Refresh(windows);
        }
    }
    readonly Screen screen;
    readonly StackPanel tasks=new StackPanel{Orientation=Orientation.Horizontal};
    readonly Dictionary<IntPtr,Button> buttons=new Dictionary<IntPtr,Button>();
    Button overflow;
    Dictionary<IntPtr,string> extra=new Dictionary<IntPtr,string>();
    readonly TextBlock clock=UI.Text("",12);
    readonly double scale;
    static void Pick(IntPtr h){
        if(active==h&&!IsIconic(h)){ShowWindowAsync(h,6);return;}
        if(IsIconic(h))ShowWindowAsync(h,9);SetForegroundWindow(h);
    }
    static ImageSource WindowIcon(IntPtr h){
        int pid;
        if(GetWindowThreadProcessId(h,out pid)==0||pid==0)return null;
        // Packaged apps often have only the generic executable icon. Resolve
        // their registered shell identity first, just like the Start menu.
        var process=OpenProcess(0x1000,false,pid);
        if(process!=IntPtr.Zero){
            try{
                var id=new StringBuilder(256);
                uint n=(uint)id.Capacity;
                if(GetApplicationUserModelId(process,ref n,id)==0&&id.Length>0){
                    var registered=Launcher.GetIcon(id.ToString());
                    if(registered!=null)return registered;
                }
            }finally{CloseHandle(process);}
        }
        IntPtr icon;
        // WM_GETICON returns a borrowed HICON, so never destroy it here.
        if(SendMessageTimeout(h,0x7f,new IntPtr(1),IntPtr.Zero,2,35,out icon)==IntPtr.Zero||icon==IntPtr.Zero)
            icon=GetClassLongPtr(h,-14);
        if(icon!=IntPtr.Zero){
            var bitmap=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();return bitmap;
        }
        using(var p=Process.GetProcessById(pid))return UI.Icon(p.MainModule.FileName,32);
    }
    void Refresh(Dictionary<IntPtr,string> windows){
        int max=Math.Max(1, (int)((screen.Bounds.Width/scale-baseWidth-10)/42));
        bool more=windows.Count>max;
        if(more)max=Math.Max(1,max-1);
        overflow.Visibility=more?Visibility.Visible:Visibility.Collapsed;
        extra.Clear();
        foreach(var h in buttons.Keys.Where(h=>!windows.ContainsKey(h)).Concat(buttons.Keys.Skip(max)).Distinct().ToArray()){
            tasks.Children.Remove(buttons[h]);buttons.Remove(h);
        }
        foreach(var kv in windows){
            var h=kv.Key;
            if(!buttons.ContainsKey(h)){
                if(buttons.Count>=max){extra[h]=kv.Value;continue;}
                ImageSource icon=null;
                try{icon=WindowIcon(h);}catch{}
                FrameworkElement view= icon==null?(FrameworkElement)UI.Glyph("\uE737",20):new Image{Source=icon,Height=24,Width=24};
                var b=Item(view,kv.Value,delegate{Pick(h);},42,true);
                tasks.Children.Add(b);buttons.Add(h,b);
            }
            var item=buttons[h];
            if((string)item.ToolTip!=kv.Value){
                item.ToolTip=kv.Value;
                System.Windows.Automation.AutomationProperties.SetName(item,kv.Value);
            }
            item.Background=active==h?UI.Selection:Brushes.Transparent;
            var mark=(Border)((Grid)item.Content).Children[2];mark.Width=active==h?23:6;mark.Background=active==h?UI.Accent:UI.Gold;
        }
        string date=DateTime.Now.ToString("HH:mm\ndd/MM/yyyy");if(clock.Text!=date)clock.Text=date;
        double width=baseWidth+buttons.Count*42+(more?38:0);
        if(Width!=width){Width=width;Left=(screen.Bounds.Left+screen.Bounds.Width*.5)/scale-width*.5;}
        double bottom=(replacing?screen.Bounds.Bottom:screen.WorkingArea.Bottom)/scale;
        if(Math.Abs(Top-(bottom-Height))>.1||double.IsNaN(Top))Top=bottom-Height;
    }
    double baseWidth;
    readonly List<Button> panelButtons=new List<Button>();
    Button PanelItem(FrameworkElement visual,string label,Type kind,Action open,double width){
        var b=Item(visual,label,delegate{App.TogglePanel(screen,kind,open);},width,false);
        b.Focusable=false;panelButtons.Add(b);return b;
    }
    Button Item(FrameworkElement visual,string label,Action click,double width,bool dot){
        var b=UI.Button("",click,false);b.Width=width;b.Height=54;b.Padding=new Thickness(0);b.Background=Brushes.Transparent;
        b.ToolTip=label;b.BorderThickness=new Thickness(0);
        System.Windows.Automation.AutomationProperties.SetName(b,label);
        var g=new Grid{Width=width,Height=52,Background=Brushes.Transparent};
        var aura=UI.Art("aura");aura.Width=42;aura.Height=42;aura.Visibility=Visibility.Collapsed;g.Children.Add(aura);
        var mover=new TranslateTransform();var zoom=new ScaleTransform();
        var group=new TransformGroup();group.Children.Add(zoom);group.Children.Add(mover);
        visual.RenderTransformOrigin=new Point(.5,.5);visual.RenderTransform=group;visual.HorizontalAlignment=HorizontalAlignment.Center;visual.VerticalAlignment=VerticalAlignment.Center;g.Children.Add(visual);
        if(dot)g.Children.Add(new Border{Height=3,VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new CornerRadius(2)});
        Action<bool,bool> animate=delegate(bool over,bool press){
            aura.Visibility=over?Visibility.Visible:Visibility.Collapsed;
            if(!Prefs.Motion||!SystemParameters.ClientAreaAnimation)return;
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            var duration=TimeSpan.FromMilliseconds(press?76:180);
            double dy=over&&Prefs.Lift?(press?0:-7):0;
            mover.BeginAnimation(TranslateTransform.YProperty,UI.Timed(new DoubleAnimation(dy,duration){EasingFunction=ease}));
            var a=UI.Timed(new DoubleAnimation(press?.78:over?1.15:1,duration){EasingFunction=ease});
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty,a);zoom.BeginAnimation(ScaleTransform.ScaleYProperty,a);
        };
        b.MouseEnter+=delegate{animate(true,false);};b.MouseLeave+=delegate{animate(false,false);};
        b.PreviewMouseLeftButtonDown+=delegate{animate(true,true);};b.PreviewMouseLeftButtonUp+=delegate{animate(b.IsMouseOver,false);};
        b.Content=g;return b;
    }
    TaskDock(Screen m){
        // Alt+F4 on a focused bar must not leave a closed Window in Update().
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args){
            if(!clearing && !Dispatcher.HasShutdownStarted && !App.Exiting)args.Cancel=true;
        };
        screen=m;scale=Scale;Height=76;Width=460;Left=(m.Bounds.Left+m.Bounds.Width*.5)/scale-230;Top=m.WorkingArea.Bottom/scale-Height;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;Title="Winjoshzeld • Barra";
        var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var edge=new Border{CornerRadius=UI.Z?new CornerRadius(29):new CornerRadius(12,24,12,24),BorderBrush=UI.Gold,BorderThickness=new Thickness(1),Height=58,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,3),Background=UI.Paint(UI.Z?"#F1092923":"#F1081723"),Child=row};
        Content=edge;
        var left=UI.Art("aurora");left.Width=76;left.Height=56;row.Children.Add(left);
        var eye=UI.Art("pulso");eye.Width=44;eye.Height=44;
        var holder=new Grid{Width=45,Height=45};holder.Children.Add(eye);
        var start=PanelItem(holder,"Iniciar   Ctrl + Alt + Espaço",typeof(Launcher),delegate{App.Menu(false);},52);
        // Keep the active popup through mouse-down so Click can toggle it on release.
        // ShowActivated=false alone only affects the initial Show().
        SourceInitialized+=delegate{
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(
                delegate(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
                    const int WM_MOUSEACTIVATE=0x21, WM_LBUTTONDOWN=0x201, WM_LBUTTONDBLCLK=0x203, MA_NOACTIVATE=3;
                    if(msg!=WM_MOUSEACTIVATE)return IntPtr.Zero;
                    int button=(int)(lp.ToInt64()>>16)&0xffff;
                    if((button==WM_LBUTTONDOWN||button==WM_LBUTTONDBLCLK)&&(App.PopupOn(screen)||TrayPanel.On(screen))){
                        var p=System.Windows.Forms.Cursor.Position;
                        if(panelButtons.Any(b=>b.InputHitTest(b.PointFromScreen(new Point(p.X,p.Y)))!=null)){
                            handled=true;
                            return new IntPtr(MA_NOACTIVATE);
                        }
                    }
                    return IntPtr.Zero;
                });
        };
        row.Children.Add(start);
        if(Prefs.Motion && SystemParameters.ClientAreaAnimation){
            var scaleEye=new ScaleTransform();var turn=new RotateTransform();
            var movement=new TransformGroup();movement.Children.Add(scaleEye);movement.Children.Add(turn);
            eye.RenderTransform=movement;eye.RenderTransformOrigin=new Point(.5,.5);
            Action<bool> pulse=delegate(bool hover){
                int length=hover?1900:3450;
                foreach(var axis in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty}){
                    var beat=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(length),RepeatBehavior=RepeatBehavior.Forever};
                    Action<double,double> point=delegate(double time,double value){
                        beat.KeyFrames.Add(new SplineDoubleKeyFrame(value,KeyTime.FromPercent(time),new KeySpline(.35,0,.65,1)));
                    };
                    point(0,.95);point(.46,1.045);point(.72,UI.Z?.90:.95);
                    if(UI.Z)point(.86,.985);
                    else {point(.762,axis==ScaleTransform.ScaleYProperty?(hover?.68:.32):.95);point(.82,.95);}
                    point(1,.95);scaleEye.BeginAnimation(axis,UI.Timed(beat));
                }
            };
            pulse(false);
            start.MouseEnter+=delegate{pulse(true);};start.MouseLeave+=delegate{pulse(false);};
            start.PreviewMouseLeftButtonUp+=delegate{
                var recoil=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(290)};
                recoil.KeyFrames.Add(new LinearDoubleKeyFrame(UI.Z?-18:-9,KeyTime.FromPercent(0)));
                recoil.KeyFrames.Add(new LinearDoubleKeyFrame(4,KeyTime.FromPercent(.56)));
                recoil.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(1)));
                turn.BeginAnimation(RotateTransform.AngleProperty,UI.Timed(recoil));
            };
        }
        var find=UI.Glyph("\uE721",20);find.Foreground=UI.Accent;
        row.Children.Add(PanelItem(find,"Pesquisar",typeof(Launcher),delegate{App.Menu(true);},40));
        row.Children.Add(Item(new Image{Source=UI.Emblem(),Width=28,Height=28},"Arquivos   Ctrl + Alt + E",delegate{App.OpenFolder(null);},44,false));
        row.Children.Add(tasks);
        overflow=Item(UI.Glyph("\uE712",17),"Outras janelas",delegate{
            var list=UI.Menu();list.PlacementTarget=overflow;list.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;
            foreach(var kv in extra){
                var h=kv.Key;var item=new MenuItem{Header=kv.Value};item.Click+=delegate{Pick(h);};list.Items.Add(item);
            }
            list.IsOpen=true;
        },38,false);
        row.Children.Add(overflow);
        var arrow=UI.Glyph("\uE70E",14);arrow.Foreground=UI.Accent;
        Button trayButton=null;
        Action revealTray=delegate{reveal=DateTime.UtcNow.AddSeconds(8);Update();};
        trayButton=Item(arrow,"Ícones ocultos",delegate{TrayPanel.Open(trayButton,screen);},32,false);
        trayButton.Focusable=false;panelButtons.Add(trayButton);
        row.Children.Add(trayButton);
        var audio=UI.Glyph("\uE701  \uE767",17);audio.Foreground=UI.Accent;
        row.Children.Add(PanelItem(audio,"Rede e volume",typeof(Quick),delegate{App.Popup(new Quick());},65));
        clock.TextAlignment=TextAlignment.Center;clock.Foreground=UI.Fg;
        row.Children.Add(PanelItem(clock,"Calendário",typeof(CalendarPanel),delegate{App.Popup(new CalendarPanel());},84));
        row.Children.Add(Item(UI.Glyph("\uE713",18),"Configurações",App.Settings,38,false));
        var right=UI.Art("ocaso");right.Width=76;right.Height=56;row.Children.Add(right);
        baseWidth=2+76*2+52+40+44+32+65+84+38;
        var menu=UI.Menu();
        Action<string,Action> add=delegate(string title,Action action){
            var i=new MenuItem{Header=title};i.Click+=delegate{action();};menu.Items.Add(i);
        };
        add("Configurações do Winjoshzeld",App.Settings);add("Abrir arquivos",delegate{App.OpenFolder(null);});
        add("Mostrar barra do Windows por 8 segundos",revealTray);
        add("Gerenciador de Tarefas",delegate{Process.Start("taskmgr.exe");});
        add("Encerrar e restaurar a barra",App.Quit);
        ContextMenu=menu;
    }
 }
}
