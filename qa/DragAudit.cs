using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms=System.Windows.Forms;

namespace Winjoshzeld {
 internal static class DragAudit {
    [DllImport("user32")]static extern bool SetCursorPos(int x,int y);
    [DllImport("user32")]static extern IntPtr WindowFromPoint(System.Drawing.Point p);
    [DllImport("user32")]static extern IntPtr GetAncestor(IntPtr h,int flag);
    [DllImport("user32")]static extern void mouse_event(uint flags,int x,int y,int data,UIntPtr extra);
    [DllImport("user32")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32")]static extern bool IsIconic(IntPtr h);
    [DllImport("user32")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    static string receipt=Path.Combine(Prefs.Dir,"receipt");
    static readonly Forms.Screen display=SelectDisplay();
    static Forms.Screen SelectDisplay(){
        string requested=Environment.GetEnvironmentVariable("WJ_SCREEN");
        if(!String.IsNullOrWhiteSpace(requested)){
            var exact=Forms.Screen.AllScreens.FirstOrDefault(s=>String.Equals(s.DeviceName,requested,StringComparison.OrdinalIgnoreCase));
            if(exact==null)throw new InvalidOperationException("Monitor de teste ausente: "+requested);
            return exact;
        }
        return Forms.Screen.AllScreens.OrderBy(s=>(long)s.Bounds.Width*s.Bounds.Height).First();
    }
    static int right=display.WorkingArea.Right;
    static int top=display.WorkingArea.Top;
    static void Receiver(){
        var w=new Forms.Form{Text="Winjoshzeld · Drop test",AllowDrop=true,TopMost=true,Width=320,Height=300,
            StartPosition=Forms.FormStartPosition.Manual,Left=right-360,Top=top+140};
        w.DragEnter+=delegate(object sender,Forms.DragEventArgs e){
            if(e.Data.GetDataPresent(Forms.DataFormats.FileDrop))e.Effect=Forms.DragDropEffects.Copy;
        };
        w.DragDrop+=delegate(object sender,Forms.DragEventArgs e){
            File.WriteAllLines(receipt,(string[])e.Data.GetData(Forms.DataFormats.FileDrop));
            e.Effect=Forms.DragDropEffects.Copy;
        };
        var timer=new Forms.Timer{Interval=45000};timer.Tick+=delegate{w.Close();};timer.Start();
        Forms.Application.Run(w);
    }
    static void Wait(int ms){
        var loop=new DispatcherFrame();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();loop.Continue=false;};timer.Start();Dispatcher.PushFrame(loop);
    }
    static T Field<T>(object o,string name){return (T)o.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);}
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
    static System.Drawing.Point At(FrameworkElement element){
        var pt=element.PointToScreen(new Point(Math.Min(58,element.ActualWidth*.5),element.ActualHeight*.5));
        return new System.Drawing.Point((int)pt.X,(int)pt.Y);
    }
    static bool StableTarget(System.Drawing.Point point,IntPtr expected){
        int consecutive=0;
        for(int attempt=0;attempt<12;attempt++){
            if(GetAncestor(WindowFromPoint(point),2)==expected){if(++consecutive>=3)return true;}
            else consecutive=0;
            Thread.Sleep(35);
        }
        return false;
    }
    static void Test(IntPtr target,string theme){
        Prefs.Theme=theme;UI.Apply();
        var folder=Directory.CreateDirectory(Path.Combine(Prefs.Dir,theme)).FullName;
        var names=new[]{"a b.txt","ação 2.txt"}.Select(n=>Path.Combine(folder,n)).ToArray();
        foreach(string p in names)File.WriteAllText(p,"test");
        var w=new Files(folder){Left=display.WorkingArea.Left/TaskDock.Scale+10,Top=top/TaskDock.Scale+50,Width=850,Height=500,WindowStartupLocation=WindowStartupLocation.Manual};
        UI.Chrome(w);w.Topmost=true;w.Show();
        var dock=(TaskDock)Activator.CreateInstance(typeof(TaskDock),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{display},null);
        dock.Show();
        typeof(TaskDock).GetMethod("Refresh",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(dock,new object[]{new Dictionary<IntPtr,string>{{target,"Test receiver"}}});
        dock.Left=display.WorkingArea.Left/TaskDock.Scale+220;dock.Top=top/TaskDock.Scale+556;
        w.Activate();Wait(650);
        var list=Field<ListBox>(w,"list");
        var row=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
        var button=Field<Dictionary<IntPtr,Button>>(dock,"buttons")[target];
        var start=At(row);var icon=At(button);
        var source=new WindowInteropHelper(w).Handle;
        var bar=new WindowInteropHelper(dock).Handle;
        Func<int> previews=()=>PresentationSource.CurrentSources.OfType<HwndSource>().Count(s=>s.RootVisual is Border&&!((Border)s.RootVisual).IsHitTestVisible);
        int initial=previews();
        bool open=BarPins.Items.Count>0;
        if(open)icon=At(Field<Dictionary<IntPtr,Button>>(dock,"buttons")[new IntPtr(-100000)]);
        for(int i=0;i<(open?1:3);i++){
            bool via=i==1;
            bool cancel=i==2;
            if(via){list.SelectAll();ShowWindowAsync(target,6);Wait(300);Check(IsIconic(target),"minimized");}
            w.Activate();Wait(200);
            var result=open?icon:new System.Drawing.Point(right-260,top+230);
            var destination=open?bar:target;
            if(File.Exists(receipt))File.Delete(receipt);
            Exception failure=null;
            var worker=new Thread(delegate(){
                try{
                    SetCursorPos(start.X,start.Y);Thread.Sleep(120);
                    if(Forms.Cursor.Position!=start||!StableTarget(start,source))throw new Exception("source covered "+start+" "+source+" "+GetAncestor(WindowFromPoint(start),2));
                    if(!via&&!StableTarget(result,destination))throw new Exception("receiver covered");
                    mouse_event(2,0,0,0,UIntPtr.Zero);
                    try{
                        Thread.Sleep(130);SetCursorPos(start.X+16,start.Y+1);Thread.Sleep(250);
                        if(via){
                            if(!StableTarget(icon,bar))throw new Exception("bar covered");
                            SetCursorPos(icon.X,icon.Y);Thread.Sleep(950);
                            Check(!IsIconic(target)&&GetForegroundWindow()==target,"hover restores and activates");
                        }
                        SetCursorPos(result.X,result.Y);Thread.Sleep(340);
                        if(!StableTarget(Forms.Cursor.Position,destination))throw new Exception("receiver covered");
                        int count=(int)w.Dispatcher.Invoke(new Func<int>(previews));
                        Check(count==initial+1,theme+" preview active");
                        if(cancel){
                            keybd_event(27,0,0,UIntPtr.Zero);keybd_event(27,0,2,UIntPtr.Zero);
                            Thread.Sleep(140);
                        }
                    }catch{
                        keybd_event(27,0,0,UIntPtr.Zero);keybd_event(27,0,2,UIntPtr.Zero);
                        Thread.Sleep(100);throw;
                    }finally{mouse_event(4,0,0,0,UIntPtr.Zero);}
                }catch(Exception ex){failure=ex;}
            });
            worker.Start();while(worker.IsAlive)Wait(60);Wait(300);
            if(failure!=null)throw failure;
            Check(previews()==initial,theme+" preview released");
            if(cancel)Check(!File.Exists(receipt),theme+" Esc");
            else if(open){
                for(int j=0;j<40&&!Process.GetProcessesByName("notepad").Any(p=>p.MainWindowTitle.Contains("a b"));j++)Wait(100);
                Check(Process.GetProcessesByName("notepad").Any(p=>p.MainWindowTitle.Contains("a b")),theme+" icon");
            }else Check(File.Exists(receipt)&&File.ReadAllLines(receipt).OrderBy(n=>n).SequenceEqual(names.Take(i+1).OrderBy(n=>n)),theme+(via?" taskbar multi":" direct"));
            Check(names.All(File.Exists),"sources preserved");
        }
        App.Exiting=true;dock.Close();w.Close();App.Exiting=false;
    }
    [STAThread]public static int Main(string[] args){
        if(args.Length>0&&args[0]=="receiver"){Receiver();return 0;}
        if(args.Length>0){
            if(Process.GetProcessesByName("notepad").Length!=0||!File.Exists(args[0])||!String.Equals(Path.GetFileName(args[0]),"Notepad.exe",StringComparison.OrdinalIgnoreCase))return 2;
            BarPins.Items.Add(new BarPin{Exe=args[0],Name="Notepad"});
        }
        var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};App.Test=true;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        Console.WriteLine(display.DeviceName+" "+display.WorkingArea);
        if(display.WorkingArea.Width/TaskDock.Scale<1240 || display.WorkingArea.Height/TaskDock.Scale<635){
            Console.WriteLine("Área insuficiente para testar o arraste sem sobreposição.");return 2;
        }
        var original=Forms.Cursor.Position;
        using(var child=Process.Start(new ProcessStartInfo(Prefs.Exe,"receiver"){UseShellExecute=false,CreateNoWindow=true})){
            try{
                for(int i=0;i<50&&child.MainWindowHandle==IntPtr.Zero;i++){Thread.Sleep(100);child.Refresh();}
                foreach(var theme in args.Length>0?new[]{"Zonai"}:new[]{"Zonai","Sheikah"})Test(child.MainWindowHandle,theme);
                return 0;
            }catch(Exception error){Console.WriteLine(error);return 1;}
            finally{Forms.Cursor.Position=original;child.CloseMainWindow();App.Exiting=true;app.Shutdown();}
        }
    }
 }
}
