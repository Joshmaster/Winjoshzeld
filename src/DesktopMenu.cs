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
    [DllImport("user32")]static extern bool ScreenToClient(IntPtr h,ref Pt p);
    [DllImport("user32",CharSet=CharSet.Auto)]static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,ref HitTest l);
    [StructLayout(LayoutKind.Sequential)]struct HitTest{public Pt point;public uint flags;public int item,subItem,group;}
    static string Class(IntPtr h){var b=new StringBuilder(80);GetClassName(h,b,80);return b.ToString();}
    // 0 = outside the desktop, 1 = desktop background, 2 = desktop icon.
    // LVM_HITTEST avoids accessibility-provider differences between Windows builds.
    static int Target(Pt point){
        var h=WindowFromPoint(point);
        if(Class(h)!="SysListView32"||Class(GetParent(h))!="SHELLDLL_DefView")return 0;
        var root=Class(GetParent(GetParent(h)));if(root!="WorkerW"&&root!="Progman")return 0;
        var client=point;if(!ScreenToClient(h,ref client))return 0;
        var hit=new HitTest{point=client,item=-1,subItem=-1,group=-1};
        SendMessage(h,0x1012,IntPtr.Zero,ref hit); // LVM_HITTEST
        return hit.item>=0?2:1;
    }
    static readonly MouseProc callback=OnMouse;
    static Thread thread;
    static Dispatcher ui,worker;
    static IntPtr hook;
    static int pending;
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
                    pending=GetAsyncKeyState(16)>=0?Target(pt):0;
                    // Suppress the background press. For an icon, let Explorer
                    // process only the press so its normal selection is retained.
                    if(pending==1)return new IntPtr(1);
                }else if(pending!=0){
                    int expected=pending,current=Target(pt);pending=0;
                    if(!ui.HasShutdownStarted && current==expected){
                        var h=WindowFromPoint(pt);
                        ui.BeginInvoke(new Action(delegate{
                            if(!App.BarRunning||App.Exiting)return;
                            try{DesktopMenu.Open(pt.x,pt.y,expected==2);}
                            catch{PostMessage(h,0x7B,h,new IntPtr((pt.x&65535)|(pt.y<<16)));}
                        }));
                    }
                    return new IntPtr(1);
                }
            }catch{pending=0;}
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
                worker=Dispatcher.CurrentDispatcher;pending=0;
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
    readonly bool selection;
    bool busy;
    readonly string[] order={"exibir","classificar","atualizar","próxima","desfazer","refazer","colar","novo","configurações de exibição","personalizar","abrir no terminal","view","sort by","refresh","next desktop","undo","redo","paste","new","display settings","personalize","open in terminal"};
    readonly string[] glyphs={"\uECA5","\uE8CB","\uE72C","\uE91B","\uE7A7","\uE7A6","\uE77F","\uE710","\uE7F4","\uE790","\uE756"};
    public static void Open(int x,int y,bool selection=false){
        if(opened!=null)opened.Close();
        var window=new DesktopMenu(x,y,selection);
        UI.InitialColor(window);
        opened=window;
        try{window.Show();window.Activate();window.Focus();Showing=true;}
        catch{window.Close();throw;}
    }
    DesktopMenu(int x,int y,bool selection){
        this.x=x;this.y=y;this.selection=selection;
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
        shell=new DesktopVerbs(selection);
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
        if(parent==null&&!selection){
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
            if(parent!=null){Row(parent.label,"\uE72B",false,delegate{Build(null);},true);Sep();}
            bool separated=true;
            foreach(var v in items){
                if(v.separator){if(!separated){Sep();separated=true;}continue;}
                Add(v,v.marked?"\uE73E":Glyph(v.label));separated=false;
            }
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
    static string Glyph(string label){
        string value=(label??"").ToLowerInvariant();
        if(value.StartsWith("abrir")||value.StartsWith("open"))return "\uE8E5";
        if(value.StartsWith("recortar")||value.StartsWith("cut"))return "\uE8C6";
        if(value.StartsWith("copiar")||value.StartsWith("copy"))return "\uE8C8";
        if(value.StartsWith("colar")||value.StartsWith("paste"))return "\uE77F";
        if(value.StartsWith("renomear")||value.StartsWith("rename"))return "\uE8AC";
        if(value.StartsWith("excluir")||value.StartsWith("delete"))return "\uE74D";
        if(value.StartsWith("compartilhar")||value.StartsWith("share"))return "\uE72D";
        if(value.Contains("compact")||value.Contains("zip")||value.Contains("rar"))return "\uF012";
        if(value.StartsWith("propriedades")||value.StartsWith("properties"))return "\uE946";
        if(value.Contains("favorit")||value.Contains("quick access"))return "\uE734";
        if(value.Contains("terminal"))return "\uE756";
        return "\uE7C3";
    }
 }
}
