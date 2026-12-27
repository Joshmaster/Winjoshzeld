using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
using System.Collections.Generic;
namespace Winjoshzeld {
 internal class PerfAudit {
    static void Wait(int ms){
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
    }
    [System.Runtime.InteropServices.DllImport("user32")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
    static volatile bool stop;
    static void Sample(IntPtr handle,System.Drawing.Point pos){
        // Compare one small patch of the test window in memory. No frame is saved.
        using(var bitmap=new System.Drawing.Bitmap(64,32))
        using(var g=System.Drawing.Graphics.FromImage(bitmap)){
            int samples=0,changes=0,covered=0;
            long previous=0;var sw=Stopwatch.StartNew();
            while(!stop){
                if(WindowFromPoint(pos)!=handle||WindowFromPoint(new System.Drawing.Point(pos.X+63,pos.Y+31))!=handle){
                    covered++;Thread.Sleep(15);continue;
                }
                g.CopyFromScreen(pos.X,pos.Y,0,0,bitmap.Size);
                var data=bitmap.LockBits(new System.Drawing.Rectangle(0,0,64,32),
                    System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                long sum=0;
                try{unsafe{
                    for(int y=0;y<32;y++){
                        var p=(uint*)((byte*)data.Scan0+y*data.Stride);
                        for(int x=0;x<64;x++)sum=unchecked(sum*31+p[x]);
                    }
                }}finally{bitmap.UnlockBits(data);}
                if(samples>0&&previous!=sum)changes++;
                previous=sum;samples++;Thread.Sleep(1);
            }
            Console.WriteLine("samples={0} changes={1} covered={2} observed/s={3:F2} seconds={4:F2}",samples,changes,covered,changes/sw.Elapsed.TotalSeconds,sw.Elapsed.TotalSeconds);
        }
    }
    [STAThread] static int Main(string[] args){
        App.Test=true;
        var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        Directory.CreateDirectory(Prefs.Dir);Prefs.Fps=int.Parse(args[1]);Prefs.Theme=args[0];UI.Apply();
        var screens=System.Windows.Forms.Screen.AllScreens.OrderBy(s=>(long)s.Bounds.Width*s.Bounds.Height).ToArray();
        var screen=args.Contains("big")?screens.Last():screens.First();
        var rect=screen.WorkingArea;
        Window win=args.Contains("files")?(Window)new Files(Prefs.Dir):new Launcher(false);
        if(args.Contains("opaque")){win.AllowsTransparency=false;win.Background=UI.Bg;}
        win.WindowStartupLocation=WindowStartupLocation.Manual;
        win.Width=Math.Min(win.Width,rect.Width/TaskDock.Scale-16);win.Height=Math.Min(win.Height,rect.Height/TaskDock.Scale-20);
        win.Top=rect.Top/TaskDock.Scale+8;win.Left=rect.Left/TaskDock.Scale+8;
        UI.InitialColor(win);win.Topmost=true;win.Show();win.Activate();Wait(2300);
        Thread observer=null;
        if(args.Contains("sample")){
            var handle=new System.Windows.Interop.WindowInteropHelper(win).Handle;
            var pt=win.PointToScreen(new Point(win.ActualWidth*.5-32,win.ActualHeight*.5+2));
            observer=new Thread(new ThreadStart(delegate{Sample(handle,new System.Drawing.Point((int)pt.X,(int)pt.Y));}));
            observer.Start();
        }
        var gap=new List<double>();var clock=Stopwatch.StartNew();double last=0;
        int n=Art.Frames,ev=Art.RenderEvents,sk=Art.Skipped;
        var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;
        EventHandler handler=delegate{
            if(Art.Frames==n+gap.Count)return;
            double now=clock.Elapsed.TotalMilliseconds;gap.Add(now-last);last=now;
        };
        CompositionTarget.Rendering+=handler;Wait(int.Parse(args[2]));CompositionTarget.Rendering-=handler;
        clock.Stop();gap.Sort();double secs=clock.Elapsed.TotalSeconds;
        Console.WriteLine("theme={0} fpsLimit={1} transparent={2} tier={3} screen={4} calls={5:F2} draws={6:F2} p95ms={7:F2} skipped={8} CPUcore={9:F2}% workingMB={10:F1}",Prefs.Theme,Prefs.Fps,win.AllowsTransparency,RenderCapability.Tier>>16,screen.DeviceName,(Art.RenderEvents-ev)/secs,(Art.Frames-n)/secs,gap.Count>0?gap[(int)(gap.Count*.95)]:0,Art.Skipped-sk,(proc.TotalProcessorTime-cpu).TotalSeconds*100/secs,proc.WorkingSet64/1048576.0);
        stop=true;if(observer!=null)observer.Join();
        win.Close();app.Shutdown();return gap.Count==0?1:0;
    }
 }
}