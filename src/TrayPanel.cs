using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Screen=System.Windows.Forms.Screen;

namespace Winjoshzeld {
 internal static class TrayPanel {
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string name);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Bounds rect);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    [StructLayout(LayoutKind.Sequential)] struct Bounds{public int l,t,r,b;}
    static IntPtr Overflow(){return FindWindow("TopLevelWindowForOverflowXamlIsland",null);}
    static bool opening;
    static string monitor;
    public static bool On(Screen screen){return monitor==screen.DeviceName&&IsWindowVisible(Overflow());}
    // UI Automation calls into Explorer must stay off the WPF dispatcher.
    static bool Expand(IntPtr tray,CancellationToken token){
        // A hidden Shell_TrayWnd omits the XAML descendants from its automation tree.
        // Query the bridge directly without showing or focusing the taskbar.
        var bridge=FindWindowEx(tray,IntPtr.Zero,"Windows.UI.Composition.DesktopWindowContentBridge",null);
        foreach(var target in new[]{bridge,tray}){
            if(target==IntPtr.Zero||token.IsCancellationRequested)continue;
            if(IsWindowVisible(Overflow()))return true;
            var root=AutomationElement.FromHandle(target);
            var candidates=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.NormalButton"));
            foreach(AutomationElement item in candidates){
                string name=item.Current.Name;
                if(name.IndexOf("ícones ocultos",StringComparison.OrdinalIgnoreCase)<0&&
                   name.IndexOf("hidden icons",StringComparison.OrdinalIgnoreCase)<0&&
                   name.IndexOf("system tray overflow",StringComparison.OrdinalIgnoreCase)<0)continue;
                if(!item.Current.IsEnabled)return false;
                var invoke=(InvokePattern)item.GetCurrentPattern(InvokePattern.Pattern);
                if(token.IsCancellationRequested)return false;
                invoke.Invoke();
                for(int step=0;step<40&&!token.IsCancellationRequested;step++){
                    if(IsWindowVisible(Overflow()))return true;
                    Thread.Sleep(15);
                }
                return false;
            }
        }
        return false;
    }
    public static async void Open(Button button,Screen screen){
        if(opening)return;
        var bar=Window.GetWindow(button);
        if(bar==null)return;
        var tray=FindWindow("Shell_TrayWnd",null);
        if(tray==IntPtr.Zero)return;
        if(On(screen)){
            SetForegroundWindow(new WindowInteropHelper(bar).Handle);
            return;
        }
        opening=true;
        try{
            if(!IsWindowVisible(Overflow())){
                using(var cancel=new CancellationTokenSource()){
                    var token=cancel.Token;
                    var task=Task.Run(()=>Expand(tray,token));
                    if(await Task.WhenAny(task,Task.Delay(1500))!=task){
                        cancel.Cancel();throw new TimeoutException();
                    }
                    if(!await task)throw new InvalidOperationException();
                }
            }
            var h=Overflow();
            button.ToolTip="Ícones ocultos";
            monitor=screen.DeviceName;
            for(int i=0;i<4;i++){
                if(i!=0)await Task.Delay(85);
                Bounds r;
                if(!bar.IsVisible||!IsWindowVisible(h)||!GetWindowRect(h,out r))break;
                var p=button.PointToScreen(new Point(button.ActualWidth/2,0));
                var a=screen.Bounds;
                int x=Math.Max(a.Left+4,Math.Min((int)p.X-(r.r-r.l)/2,a.Right-(r.r-r.l)-4));
                int y=Math.Max(a.Top+4,(int)p.Y-(r.b-r.t)-8);
                if(r.l!=x||r.t!=y)SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x15);
                var color=UI.Accent.Color;
                int rgb=color.R+256*color.G+65536*color.B;
                DwmSetWindowAttribute(h,34,ref rgb,4);
            }
        }catch(Exception){
            button.ToolTip="Ícones indisponíveis. Use o botão direito da barra para mostrar a barra do Windows.";
        }finally{opening=false;}
    }
 }
}
