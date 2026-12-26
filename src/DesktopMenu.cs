using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Input;
using System.Threading;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using Screen=System.Windows.Forms.Screen;

namespace Winjoshzeld {
 internal static class DesktopClick {
    [StructLayout(LayoutKind.Sequential)]struct Pt{public int x,y;}
    delegate IntPtr MouseProc(int code,IntPtr msg,IntPtr data);
    [DllImport("user32")]static extern IntPtr SetWindowsHookEx(int n,MouseProc cb,IntPtr module,uint thread);
    [DllImport("user32")]static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")]static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr m,IntPtr p);
    [DllImport("user32")]static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")]static extern IntPtr WindowFromPoint(Pt p);
    [DllImport("user32")]static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32")]static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32")]static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
    [DllImport("oleacc")]static extern int AccessibleObjectFromPoint(Pt p,[MarshalAs(UnmanagedType.Interface)]out Accessibility.IAccessible a,[MarshalAs(UnmanagedType.Struct)]out object child);
    static string Class(IntPtr h){var b=new StringBuilder(80);GetClassName(h,b,80);return b.ToString();}
    static bool Blank(Pt point){
        var h=WindowFromPoint(point);
        if(Class(h)!="SysListView32"||Class(GetParent(h))!="SHELLDLL_DefView")return false;
        var root=Class(GetParent(GetParent(h)));if(root!="WorkerW"&&root!="Progman")return false;
        Accessibility.IAccessible a;object child;
        if(AccessibleObjectFromPoint(point,out a,out child)!=0||a==null)return false;
        try{return child is int && (int)child==0 && Convert.ToInt32(a.get_accRole(child))==33;}
        finally{Marshal.ReleaseComObject(a);}
    }
    static readonly MouseProc callback=OnMouse;
    static Thread thread;
    static Dispatcher ui,worker;
    static IntPtr hook;
    static bool pending;
    static IntPtr OnMouse(int code,IntPtr msg,IntPtr data){
        // A background app may be denied foreground activation. In that case
        // Deactivated never fires, so dismiss on the next outside click too.
        if(code==0&&DesktopMenu.Showing&&(msg.ToInt32()==0x201||msg.ToInt32()==0x204||msg.ToInt32()==0x207)){
            try{
                var h=WindowFromPoint((Pt)Marshal.PtrToStructure(data,typeof(Pt)));
                ui.BeginInvoke(new Action(delegate{DesktopMenu.DismissExcept(h);}));
            }catch{}
        }
        if(code==0&&(msg.ToInt32()==0x204||msg.ToInt32()==0x205)){
            try{
                var pt=(Pt)Marshal.PtrToStructure(data,typeof(Pt));
                if(msg.ToInt32()==0x204){
                    pending=GetAsyncKeyState(16)>=0 && Blank(pt);
                    if(pending)return new IntPtr(1);
                }else if(pending){
                    pending=false;
                    if(!ui.HasShutdownStarted && Blank(pt)){
                        var h=WindowFromPoint(pt);
                        ui.BeginInvoke(new Action(delegate{
                            if(!App.BarRunning||App.Exiting)return;
                            try{DesktopMenu.Open(pt.x,pt.y);}
                            catch{PostMessage(h,0x7B,h,new IntPtr((pt.x&65535)|(pt.y<<16)));}
                        }));
                    }
                    return new IntPtr(1);
                }
            }catch{pending=false;}
        }
        return CallNextHookEx(IntPtr.Zero,code,msg,data);
    }
    internal static void Set(bool enable){
        if(!enable){
            if(thread!=null){worker.BeginInvokeShutdown(DispatcherPriority.Send);thread.Join(1200);thread=null;}
            return;
        }
        if(thread!=null||App.Test)return;
        ui=Dispatcher.CurrentDispatcher;
        using(var ready=new ManualResetEventSlim()){
            thread=new Thread(delegate(){
                worker=Dispatcher.CurrentDispatcher;pending=false;
                hook=SetWindowsHookEx(14,callback,GetModuleHandle(null),0);
                ready.Set();
                if(hook==IntPtr.Zero)return;
                try{Dispatcher.Run();}finally{UnhookWindowsHookEx(hook);}
            }){IsBackground=true,Name="Winjoshzeld Desktop"};
            thread.SetApartmentState(ApartmentState.STA);thread.Start();ready.Wait();
        }
        if(hook==IntPtr.Zero)thread=null;
    }
 }

 internal sealed class DesktopMenu:Window {
    static DesktopMenu opened;
    internal static volatile bool Showing;
    internal static void DismissExcept(IntPtr h){
        if(opened!=null&&!opened.busy&&new WindowInteropHelper(opened).Handle!=h)opened.Close();
    }
    DesktopVerbs shell;
    readonly StackPanel rows=new StackPanel();
    readonly int x,y;
    bool busy;
    readonly string[] order={"exibir","classificar","atualizar","próxima","desfazer","refazer","colar","novo","configurações de exibição","personalizar","abrir no terminal","view","sort by","refresh","next desktop","undo","redo","paste","new","display settings","personalize","open in terminal"};
    readonly string[] glyphs={"\uECA5","\uE8CB","\uE72C","\uE91B","\uE7A7","\uE7A6","\uE77F","\uE710","\uE7F4","\uE790","\uE756"};
    public static void Open(int x,int y){
        if(opened!=null)opened.Close();
        var window=new DesktopMenu(x,y);
        UI.InitialColor(window);
        opened=window;
        try{window.Show();window.Activate();window.Focus();Showing=true;}
        catch{window.Close();throw;}
    }
    DesktopMenu(int x,int y){
        this.x=x;this.y=y;
        Title="Winjoshzeld • Área de trabalho";WindowStyle=WindowStyle.None;ShowInTaskbar=false;Topmost=true;
        AllowsTransparency=true;ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;
        WindowStartupLocation=WindowStartupLocation.Manual;UseLayoutRounding=true;
        var panel=UI.Panel();panel.Background=UI.Paint(UI.Z?"#FA092B25":"#FB081B2C");panel.BorderBrush=UI.Z?UI.Gold:UI.Accent;Content=panel;
        var layout=new Grid{Margin=new Thickness(5)};
        panel.Child=layout;
        var art=UI.Art("vigilia");art.Opacity=.105;layout.Children.Add(art);
        var flow=new DockPanel();
        var band=UI.Art("filete");band.Height=15;band.Margin=new Thickness(7,0,7,4);band.Opacity=.85;
        DockPanel.SetDock(band,Dock.Top);flow.Children.Add(band);
        flow.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        layout.Children.Add(flow);
        shell=new DesktopVerbs();
        try{Build(null);}catch{shell.Dispose();throw;}
        Closed+=delegate{if(opened==this){opened=null;Showing=false;} if(!busy)DisposeShell();};
        Deactivated+=delegate{Dispatcher.BeginInvoke(new Action(delegate{if(IsVisible&&!IsActive&&!busy)Close();}));};
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){Close();e.Handled=true;}
            else if(e.Key==Key.Down||e.Key==Key.Up){MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));e.Handled=true;}
        };
    }
    void DisposeShell(){if(shell!=null){shell.Dispose();shell=null;}}
    void Sep(){rows.Children.Add(new Border{Height=1,Background=UI.Line,Margin=new Thickness(9,4,9,4)});}
    void Row(string name,string code,bool more,Action act,bool enabled){
        var b=UI.Button("",act);b.Height=34;b.Background=Brushes.Transparent;b.Padding=new Thickness(9,0,8,0);b.IsEnabled=enabled;
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var row=new DockPanel();b.Content=row;
        string[] parts=name.Split('\t');
        System.Windows.Automation.AutomationProperties.SetName(b,parts[0]);
        var icon=UI.Glyph(code,15);icon.Foreground=UI.Accent;icon.Width=28;row.Children.Add(icon);
        var hint=more?UI.Glyph("\uE76C",11):UI.Text(parts.Length>1?parts[1]:"",11);
        hint.Foreground=UI.Muted;hint.Margin=new Thickness(7,0,0,0);DockPanel.SetDock(hint,Dock.Right);row.Children.Add(hint);
        var label=UI.Text(parts[0],13);label.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(label);
        rows.Children.Add(b);
    }
    void Run(uint id){
        if(busy)return;busy=true;
        try{
            if(id==0){
                Opacity=0;IsHitTestVisible=false;
                shell.More(new WindowInteropHelper(this).Handle,x,y);
            }else {Hide();shell.Invoke(id);}
        }catch(Exception e){App.Report(e.GetBaseException().Message);}
        finally{busy=false;Close();}
    }
    void Build(DesktopVerbs.Verb parent){
        var items=shell.Items(parent);
        rows.Children.Clear();
        if(parent==null){
            int prev=-1;
            foreach(string start in order){
                var v=items.FirstOrDefault(a=>a.label.StartsWith(start,StringComparison.CurrentCultureIgnoreCase));
                if(v==null||(!v.enabled&&start=="colar"))continue;
                int i=Array.IndexOf(order,start)%glyphs.Length;
                int group=i<3?0:i<7?1:i==7?2:i<10?3:4;
                if(group!=prev&&prev>=0)Sep();prev=group;
                Add(v,glyphs[i]);items.Remove(v);
            }
            Sep();Row("Mostrar mais opções","\uE712",false,delegate{Run(0);},true);
        }else{
            Row(parent.label,"\uE72B",false,delegate{Build(null);},true);Sep();
            foreach(var v in items)Add(v,v.marked?"\uE73E":"");
        }
        var area=Screen.FromPoint(new System.Drawing.Point(x,y)).WorkingArea;double scale=TaskDock.Scale;
        Width=Math.Min(340,area.Width/scale-14);
        rows.Measure(new Size(Width-14,double.PositiveInfinity));
        Height=Math.Min(rows.DesiredSize.Height+33,area.Height/scale-12);
        Left=Math.Max(area.Left/scale+4,Math.Min(x/scale,area.Right/scale-Width-4));
        Top=Math.Max(area.Top/scale+4,Math.Min(y/scale,area.Bottom/scale-Height-4));
        if(IsLoaded)UI.Enter(rows,6,135);
    }
    void Add(DesktopVerbs.Verb v,string code){
        bool more=v.child!=IntPtr.Zero;
        Row(v.label,code,more,delegate{
            if(!more){Run(v.id);return;}
            try{Build(v);}catch{Run(0);}
        },v.enabled);
    }
 }
}
