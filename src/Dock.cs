using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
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
    [DllImport("user32",EntryPoint="SetWindowLongW")] static extern int SetWindowLong(IntPtr h,int index,int value);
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
    delegate void EventHandlerWin(IntPtr hook,uint type,IntPtr hwnd,int objectId,int childId,uint thread,uint stamp);
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,EventHandlerWin callback,uint process,uint thread,uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr hook);
    static readonly EventHandlerWin onBarShown=BarShown;
    static IntPtr visibilityHook;
    static void BarShown(IntPtr hook,uint type,IntPtr hwnd,int objectId,int childId,uint thread,uint stamp){
        if(hook!=visibilityHook||!replacing||objectId!=0||childId!=0||hwnd==IntPtr.Zero)return;
        string name=Class(hwnd);
        if(Tray(name)&&(Prefs.Multi||name=="Shell_TrayWnd")&&IsWindowVisible(hwnd)){
            hidden.Add(hwnd);ShowWindowAsync(hwnd,0);
        }
    }
    static readonly DispatcherTimer timer=new DispatcherTimer{ Interval=TimeSpan.FromMilliseconds(480) };
    static string monitors;
    static IntPtr active;
    static bool replacing,clearing;
    static TaskDock(){timer.Tick+=delegate{Update();};}
    public static double Scale{get{using(var g=System.Drawing.Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96.0;}}
    static string LayoutKey(){return string.Join(";",Screen.AllScreens.Select(m=>m.DeviceName+m.Bounds.ToString()));}
    public static void Start(){
        bool keepHidden=replacing&&Prefs.Replace;
        var previous=keepHidden?bars.ToArray():new TaskDock[0];
        if(keepHidden){
            foreach(var b in previous) b.HideShortcuts();
            bars.Clear();
        }else Clear(true);
        monitors=LayoutKey();replacing=Prefs.Replace;
        // A recovered session inherits taskbars hidden by its predecessor.
        if(replacing && BarRecovery.Attempts>0 && !keepHidden){
            EnumWindows(delegate(IntPtr h,IntPtr unused){
                string name=Class(h);
                if(Tray(name)&&(Prefs.Multi||name=="Shell_TrayWnd"))hidden.Add(h);
                return true;
            },IntPtr.Zero);
        }
        if(replacing){
            if(!Prefs.Multi)foreach(var h in hidden.Where(h=>Class(h)=="Shell_SecondaryTrayWnd").ToArray()){
                hidden.Remove(h);ShowWindowAsync(h,8);
            }
            if(visibilityHook==IntPtr.Zero)visibilityHook=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,onBarShown,0,0,2);
            if(visibilityHook==IntPtr.Zero){
                replacing=false;Restore();
                App.Report("A integração da barra falhou. A barra do Windows continuará disponível.");
            }
        }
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
        timer.Stop();replacing=false;
        if(visibilityHook!=IntPtr.Zero){UnhookWinEvent(visibilityHook);visibilityHook=IntPtr.Zero;}
        if(restore)Restore();
        clearing=true;
        try{foreach(var b in bars.ToArray())b.Close();}finally{bars.Clear();clearing=false;}
    }
    static bool Tray(string c){return c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd";}
    static string Class(IntPtr h){var s=new StringBuilder(128);GetClassName(h,s,128);return s.ToString();}
    static void Update(){
        if(monitors!=LayoutKey()){Start();return;}
        var windows=new Dictionary<IntPtr,string>(); active=GetForegroundWindow();
        bool selecting=false;
        EnumWindows(delegate(IntPtr h,IntPtr ignored){
            if(!IsWindowVisible(h))return true;
            string c=Class(h);
            if(c=="SnipOverlayRootWindow"){
                selecting=true;
                return true;
            }
            if(Tray(c)){
                if(replacing&&(Prefs.Multi||c=="Shell_TrayWnd")){hidden.Add(h);ShowWindowAsync(h,0);}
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
        Bounds r;GetWindowRect(active,out r);
        var cls=Class(active);
        foreach(var w in bars){
            var b=w.screen.Bounds;
            bool game=r.l<=b.Left&&r.t<=b.Top&&r.r>=b.Right&&r.b>=b.Bottom&&cls!="Progman"&&cls!="WorkerW"&&!Tray(cls)&&cls!="Windows.UI.Core.CoreWindow";
            if(selecting||game){if(w.IsVisible)w.Hide();continue;}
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

    readonly Dictionary<IntPtr,BarPin> identities=new Dictionary<IntPtr,BarPin>();
    readonly Dictionary<IntPtr,int> owners=new Dictionary<IntPtr,int>();
    readonly Dictionary<IntPtr,BarPin> idle=new Dictionary<IntPtr,BarPin>();
    bool menuOpen;
    BarPin ResolvePin(IntPtr h){
        BarPin result;
        if(idle.TryGetValue(h,out result))return result;
        return identities.TryGetValue(h,out result)?Launcher.MatchPin(result):null;
    }
    void ActivateItem(IntPtr h){
        BarPin pin;
        if(idle.TryGetValue(h,out pin))pin.Open();
        else Pick(h);
    }
    void BindFileTarget(Control item,IntPtr handle){
        item.AllowDrop=true;
        var dwell=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
        bool tracking=false,canOpen=false;
        int expected=0;
        BarPin target=null;
        Action reset=delegate{
            dwell.Stop();
            if(!tracking)return;
            tracking=canOpen=false;
            target=null;
            item.ClearValue(BorderBrushProperty);
            if(item is Button)item.BorderThickness=new Thickness(0);
        };
        dwell.Tick+=delegate{
            dwell.Stop();
            int pid;
            if(!tracking||!item.IsVisible||!owners.ContainsKey(handle)||
                GetWindowThreadProcessId(handle,out pid)==0||pid!=expected)return;
            // Pick toggles an active window. Hover must never minimize it.
            if(IsIconic(handle))ShowWindowAsync(handle,9);
            if(GetForegroundWindow()!=handle)SetForegroundWindow(handle);
        };
        DragEventHandler over=delegate(object sender,DragEventArgs e){
            e.Handled=true;e.Effects=DragDropEffects.None;
            if(!tracking)try{
                if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
                tracking=true;
                item.BorderBrush=UI.Accent;
                if(item is Button)item.BorderThickness=new Thickness(1);
                if(owners.TryGetValue(handle,out expected))dwell.Start();
                target=ResolvePin(handle);
                if(target!=null && (e.AllowedEffects&DragDropEffects.Copy)!=0)
                    canOpen=FileDrag.OpenWith(target,e.Data.GetData(DataFormats.FileDrop) as string[],false);
            }catch(COMException){canOpen=false;}
             catch(System.IO.IOException){canOpen=false;}
             catch(ArgumentException){canOpen=false;}
            if(canOpen)e.Effects=e.AllowedEffects&DragDropEffects.Copy;
        };
        item.DragEnter+=over;item.DragOver+=over;
        item.DragLeave+=delegate{reset();};
        item.Unloaded+=delegate{reset();};
        item.Drop+=delegate(object sender,DragEventArgs e){
            e.Handled=true;e.Effects=DragDropEffects.None;
            var app=target;
            bool open=canOpen&&(e.AllowedEffects&DragDropEffects.Copy)!=0;
            reset();
            if(!open)return;
            try{
                if(FileDrag.OpenWith(app,e.Data.GetData(DataFormats.FileDrop) as string[],true))
                    e.Effects=DragDropEffects.Copy;
            }catch(Exception error){App.Report(error.Message);}
        };
    }
    internal TaskMenu BackgroundMenu(){
        var menu=new TaskMenu();
        menu.Add("Gerenciador de Tarefas","\uE9D9",delegate{Process.Start(System.IO.Path.Combine(Environment.SystemDirectory,"taskmgr.exe"));});
        menu.Add("Configurações da barra de tarefas","\uE713",delegate{Process.Start("ms-settings:taskbar");});
        return menu;
    }
    internal TaskMenu AppMenu(IntPtr h){
        var menu=new TaskMenu();
        bool open=!idle.ContainsKey(h);
        var pin=ResolvePin(h);
        if(pin!=null){
            var current=BarPins.Find(pin);
            var app=current??pin;
            if(String.IsNullOrEmpty(app.Id)&&BarPin.LocalExe(app.Exe)){
                try{
                    var title=FileVersionInfo.GetVersionInfo(app.Exe).ProductName;
                    if(!String.IsNullOrWhiteSpace(title))app.Name=title;
                }catch{}
            }
            menu.Add(app.Name,"\uE8A5",app.Open,app.Image());
            menu.Add(current==null?"Fixar na barra de tarefas":"Desafixar da barra de tarefas",
                current==null?"\uE718":"\uE77A",delegate{BarPins.Toggle(app);});
            if(open)menu.Separator();
        }
        if(open){
            menu.Add("Fechar janela","\uE711",delegate{
                int pid,expected;
                if(owners.TryGetValue(h,out expected)&&GetWindowThreadProcessId(h,out pid)!=0&&pid==expected)
                    TaskMenu.CloseWindow(h);
            });
        }
        return menu;
    }
    void ShowMenu(TaskMenu menu,FrameworkElement anchor,IntPtr handle){
        if(menuOpen)return;
        try{menuOpen=true;menu.Show(this,anchor,handle);}
        finally{menuOpen=false;}
    }
    void Refresh(Dictionary<IntPtr,string> windows){
        if(menuOpen)return;
        foreach(var h in owners.Keys.Where(h=>!windows.ContainsKey(h)).ToArray()){
            owners.Remove(h);identities.Remove(h);
        }
        foreach(var h in windows.Keys){
            int pid,old;GetWindowThreadProcessId(h,out pid);
            if(!owners.TryGetValue(h,out old)||old!=pid){
                owners[h]=pid;identities[h]=BarPin.FromWindow(h);
                Button stale;
                if(buttons.TryGetValue(h,out stale)){tasks.Children.Remove(stale);buttons.Remove(h);}
            }
        }
        var order=new List<IntPtr>();
        var next=new Dictionary<IntPtr,BarPin>();
        int index=0;
        foreach(var pin in BarPins.Items){
            var found=windows.Keys.FirstOrDefault(h=>!order.Contains(h)&&pin.Matches(identities[h]));
            if(found==IntPtr.Zero){
                found=new IntPtr(-100000-index);
                next.Add(found,pin);
            }
            order.Add(found);index++;
        }
        foreach(var h in buttons.Keys.Where(h=>windows.ContainsKey(h)&&!order.Contains(h)))order.Add(h);
        foreach(var h in windows.Keys)if(!order.Contains(h))order.Add(h);
        int max=Math.Max(1,(int)((screen.Bounds.Width/scale-baseWidth-10)/42));
        bool more=order.Count>max;
        if(more)max=Math.Max(1,max-1);
        overflow.Visibility=more?Visibility.Visible:Visibility.Collapsed;
        extra.Clear();
        var visible=new HashSet<IntPtr>(order.Take(max));
        foreach(var h in buttons.Keys.Where(h=>!visible.Contains(h)||(idle.ContainsKey(h)&&idle[h]!=next[h])).ToArray()){
            tasks.Children.Remove(buttons[h]);buttons.Remove(h);
        }
        idle.Clear();foreach(var pair in next)idle.Add(pair.Key,pair.Value);
        int position=0;
        foreach(var h in order){
            bool closed=idle.ContainsKey(h);
            string title=closed?idle[h].Name:windows[h];
            if(!visible.Contains(h)){extra[h]=title;continue;}
            Button item;
            if(!buttons.TryGetValue(h,out item)){
                ImageSource icon=null;
                try{icon=closed?idle[h].Image():WindowIcon(h);}catch{}
                FrameworkElement view=icon==null?(FrameworkElement)UI.Glyph("\uE737",20):new Image{Source=icon,Height=24,Width=24};
                item=AppItem(view,title,delegate{ActivateItem(h);},42,true);
                BindFileTarget(item,h);
                item.MouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
                    e.Handled=true;ShowMenu(AppMenu(h),(Button)sender,closed?IntPtr.Zero:h);
                };
                buttons.Add(h,item);
            }
            if(tasks.Children.IndexOf(item)!=position){
                tasks.Children.Remove(item);tasks.Children.Insert(position,item);
            }
            position++;
            if((string)item.ToolTip!=title){
                item.ToolTip=title;
                System.Windows.Automation.AutomationProperties.SetName(item,title);
            }
            item.Background=active==h?UI.Selection:Brushes.Transparent;
            var mark=(Border)((Grid)item.Content).Children[2];
            mark.Visibility=closed?Visibility.Collapsed:Visibility.Visible;
            mark.Width=active==h?23:6;mark.Background=active==h?UI.Accent:UI.Gold;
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
        var b=Item(visual,label,delegate{App.TogglePanel(screen,kind,open);},width);
        b.Focusable=false;panelButtons.Add(b);return b;
    }
    Button Item(FrameworkElement visual,string label,Action click,double width){
        var b=UI.Button("",click,false);b.Width=width;b.Height=54;b.Padding=new Thickness(0);b.Background=Brushes.Transparent;
        b.ToolTip=label;b.BorderThickness=new Thickness(0);
        System.Windows.Automation.AutomationProperties.SetName(b,label);
        visual.HorizontalAlignment=HorizontalAlignment.Center;visual.VerticalAlignment=VerticalAlignment.Center;
        b.Content=visual;return b;
    }
    // Only app shortcuts and window icons get the rune and lift animation.
    Button AppItem(FrameworkElement visual,string label,Action click,double width,bool dot){
        var g=new Grid{Width=width,Height=52,Background=Brushes.Transparent};
        var b=Item(g,label,click,width);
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
        return b;
    }
    TaskDock(Screen m){
        // Alt+F4 on a focused bar must not leave a closed Window in Update().
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args){
            if(!clearing && !Dispatcher.HasShutdownStarted && !App.Exiting)args.Cancel=true;
        };
        screen=m;scale=Scale;Height=76;Width=460;Left=(m.Bounds.Left+m.Bounds.Width*.5)/scale-230;Top=m.WorkingArea.Bottom/scale-Height;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        System.Windows.Automation.AutomationProperties.SetName(this,"Winjoshzeld • Barra");
        var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var edge=new Border{CornerRadius=UI.Z?new CornerRadius(29):new CornerRadius(12,24,12,24),BorderBrush=UI.Gold,BorderThickness=new Thickness(1),Height=58,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,3),Background=UI.Paint(UI.Z?"#F1092923":"#F1081723"),Child=row};
        Content=edge;
        var left=UI.Art("aurora");left.Width=76;left.Height=56;row.Children.Add(left);
        var eye=UI.Art("pulso");eye.Width=40;eye.Height=40;
        var holder=new Grid{Width=49,Height=49,Background=Brushes.Transparent};
        var halo=new Ellipse{Width=47,Height=47,Opacity=.22,IsHitTestVisible=false};
        halo.Fill=new RadialGradientBrush(UI.Accent.Color,Colors.Transparent){RadiusX=.58,RadiusY=.58};
        holder.Children.Add(halo);
        var outerRing=new Ellipse{Width=47,Height=47,Stroke=UI.Gold,StrokeThickness=1,Opacity=.72,IsHitTestVisible=false};
        outerRing.StrokeDashArray=new DoubleCollection(new[]{7d,2d,1d,2d});holder.Children.Add(outerRing);
        var innerRing=new Ellipse{Width=42,Height=42,Stroke=UI.Accent,StrokeThickness=1.15,Opacity=.48,IsHitTestVisible=false};
        innerRing.StrokeDashArray=new DoubleCollection(new[]{2d,2d,5d,2d});holder.Children.Add(innerRing);
        var sigils=new Grid{Width=49,Height=49,Opacity=.58,IsHitTestVisible=false};
        foreach(double angle in new[]{0d,90d,180d,270d}){
            var mark=new Border{Width=5,Height=5,Background=UI.Z?UI.Gold:UI.Accent,CornerRadius=new CornerRadius(1),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,RenderTransformOrigin=new Point(.5,.5),
                RenderTransform=new RotateTransform(45),Margin=new Thickness(0,-1,0,0)};
            var orbit=new Grid{RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(angle)};orbit.Children.Add(mark);sigils.Children.Add(orbit);
        }
        holder.Children.Add(sigils);holder.Children.Add(eye);
        Button start=null;
        start=PanelItem(holder,"Iniciar   Ctrl + Alt + Espaço",typeof(Launcher),delegate{App.Menu(false,screen,start);},52);
        // Keep a semantic border value for UI Automation while the custom
        // template deliberately does not paint the generic rectangular border.
        start.Focusable=true;start.IsTabStop=true;start.BorderThickness=new Thickness(1);start.FocusVisualStyle=null;
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentSourceProperty,"Content");
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        start.Template=new ControlTemplate(typeof(Button)){VisualTree=presenter};
        System.Windows.Automation.AutomationProperties.SetAutomationId(start,"Dock.Start");
        start.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
            if(e.IsRepeat&&(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Space))e.Handled=true;
        };
        // Avoid ButtonBase.Focus on the second press: the popup would close on
        // mouse-down and be reopened by the normal mouse-up Click.
        bool dismissPress=false;
        start.PreviewMouseLeftButtonDown+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
            if(!App.PopupOn(screen)&&!TrayPanel.On(screen))return;
            e.Handled=true;dismissPress=start.CaptureMouse();
        };
        start.LostMouseCapture+=delegate{dismissPress=false;};
        start.PreviewMouseLeftButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
            if(!dismissPress)return;
            e.Handled=true;
            bool inside=start.InputHitTest(e.GetPosition(start))!=null;
            start.ReleaseMouseCapture();
            if(inside)start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        // Keep the active popup through mouse-down so Click can toggle it on release.
        // ShowActivated=false alone only affects the initial Show().
        SourceInitialized+=delegate{
            // Floating toolbars are auxiliary surfaces. Files and Dashboard stay normal windows.
            const int GWL_EXSTYLE=-20, WS_EX_TOOLWINDOW=0x80, WS_EX_APPWINDOW=0x40000;
            var handle=new WindowInteropHelper(this).Handle;
            SetWindowLong(handle,GWL_EXSTYLE,(GetWindowLong(handle,GWL_EXSTYLE)|WS_EX_TOOLWINDOW)&~WS_EX_APPWINDOW);
            HwndSource.FromHwnd(handle).AddHook(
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
            var ringTurn=new RotateTransform();innerRing.RenderTransformOrigin=new Point(.5,.5);innerRing.RenderTransform=ringTurn;
            ringTurn.BeginAnimation(RotateTransform.AngleProperty,UI.Timed(new DoubleAnimation(0,360,TimeSpan.FromSeconds(14)){RepeatBehavior=RepeatBehavior.Forever}));
            var ringScale=new ScaleTransform(1,1);outerRing.RenderTransformOrigin=new Point(.5,.5);outerRing.RenderTransform=ringScale;
            Action<bool> highlight=delegate(bool active){
                var ease=new SineEase{EasingMode=EasingMode.EaseInOut};var duration=TimeSpan.FromMilliseconds(active?210:320);
                halo.BeginAnimation(OpacityProperty,UI.Timed(new DoubleAnimation(active?.62:.22,duration){EasingFunction=ease}));
                innerRing.BeginAnimation(OpacityProperty,UI.Timed(new DoubleAnimation(active?.96:.48,duration){EasingFunction=ease}));
                sigils.BeginAnimation(OpacityProperty,UI.Timed(new DoubleAnimation(active?1:.58,duration){EasingFunction=ease}));
                var zoom=UI.Timed(new DoubleAnimation(active?1.075:1,duration){EasingFunction=ease});
                ringScale.BeginAnimation(ScaleTransform.ScaleXProperty,zoom);ringScale.BeginAnimation(ScaleTransform.ScaleYProperty,zoom);
            };
            start.MouseEnter+=delegate{highlight(true);};start.MouseLeave+=delegate{if(!start.IsKeyboardFocusWithin)highlight(false);};
            start.GotKeyboardFocus+=delegate{highlight(true);};start.LostKeyboardFocus+=delegate{if(!start.IsMouseOver)highlight(false);};
            start.PreviewMouseLeftButtonUp+=delegate{
                var recoil=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(290)};
                recoil.KeyFrames.Add(new LinearDoubleKeyFrame(UI.Z?-18:-9,KeyTime.FromPercent(0)));
                recoil.KeyFrames.Add(new LinearDoubleKeyFrame(4,KeyTime.FromPercent(.56)));
                recoil.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(1)));
                turn.BeginAnimation(RotateTransform.AngleProperty,UI.Timed(recoil));
            };
        }
        var find=UI.Glyph("\uE721",20);find.Foreground=UI.Accent;
        row.Children.Add(PanelItem(find,"Pesquisar",typeof(Launcher),delegate{App.Menu(true,screen);},40));
        row.Children.Add(AppItem(new Image{Source=UI.Emblem(),Width=28,Height=28},"Arquivos   Ctrl + Alt + E",delegate{App.OpenFolder(null);},44,false));
        row.Children.Add(tasks);
        overflow=Item(UI.Glyph("\uE712",17),"Outras janelas",delegate{
            var list=UI.Menu();list.PlacementTarget=overflow;list.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;
            foreach(var kv in extra){
                var h=kv.Key;var item=new MenuItem{Header=kv.Value};
                BindFileTarget(item,h);
                item.Click+=delegate{ActivateItem(h);};
                item.PreviewMouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
                    e.Handled=true;list.IsOpen=false;
                    if(idle.ContainsKey(h)||owners.ContainsKey(h))ShowMenu(AppMenu(h),overflow,idle.ContainsKey(h)?IntPtr.Zero:h);
                };
                list.Items.Add(item);
            }
            list.IsOpen=true;
        },38);
        row.Children.Add(overflow);
        var arrow=UI.Glyph("\uE70E",14);arrow.Foreground=UI.Accent;
        Button trayButton=null;

        trayButton=Item(arrow,"Ícones ocultos",delegate{TrayPanel.Open(trayButton,screen);},32);
        trayButton.Focusable=false;panelButtons.Add(trayButton);
        row.Children.Add(trayButton);
        var audio=UI.Glyph("\uE701  \uE767",17);audio.Foreground=UI.Accent;
        row.Children.Add(PanelItem(audio,"Rede e volume",typeof(Quick),delegate{App.Popup(new Quick());},65));
        clock.TextAlignment=TextAlignment.Center;clock.Foreground=UI.Fg;
        row.Children.Add(PanelItem(clock,"Calendário",typeof(CalendarPanel),delegate{App.Popup(new CalendarPanel());},84));
        row.Children.Add(Item(UI.Glyph("\uE713",18),"Configurações",App.Settings,38));
        var right=UI.Art("ocaso");right.Width=76;right.Height=56;row.Children.Add(right);
        baseWidth=2+76*2+52+40+44+32+65+84+38;
        MouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
            e.Handled=true;ShowMenu(BackgroundMenu(),edge,IntPtr.Zero);
        };
    }
 }
}
