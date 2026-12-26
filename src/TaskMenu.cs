using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;

namespace Winjoshzeld {
 // Use the operating system's popup menu, including keyboard tracking and dismissal.
 internal sealed class TaskMenu {
    // On Windows 11 the classic menu renderer needs a process theme preference.
    // Keep the OS defaults on high contrast or when the optional theme exports are missing.
    [DllImport("uxtheme.dll",EntryPoint="#135")] static extern int SetPreferredAppMode(int mode);
    [DllImport("uxtheme.dll",EntryPoint="#136")] static extern void FlushMenuThemes();
    static bool dark;
    internal static void FollowWindows(){
        if(Environment.OSVersion.Version.Build<22000)return;
        try{
            bool requested=!SystemParameters.HighContrast&&Equals(Machine.Read(Machine.Cv+@"Themes\Personalize","AppsUseLightTheme"),0);
            if(requested==dark)return;
            SetPreferredAppMode(requested?2:0);
            FlushMenuThemes();dark=requested;
        }catch(EntryPointNotFoundException){}
    }
    [DllImport("user32")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32")] static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool AppendMenu(IntPtr menu,uint flags,UIntPtr id,string text);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern IntPtr GetSystemMenu(IntPtr h,bool reset);
    [DllImport("user32")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("user32")] static extern int TrackPopupMenuEx(IntPtr menu,uint flags,int x,int y,IntPtr owner,IntPtr parameters);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool SetMenuItemInfo(IntPtr menu,uint id,bool byPosition,ref Info info);
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header header,uint usage,out IntPtr pixels,IntPtr section,uint offset);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr value);
    [StructLayout(LayoutKind.Sequential)]struct Info{
        public uint size,mask,type,state,id;
        public IntPtr submenu,check,uncheck,data,text;
        public uint length;
        public IntPtr bitmap;
    }
    [StructLayout(LayoutKind.Sequential)]struct Header{
        public int size,width,height;public ushort planes,bits;
        public int compression,imageSize,x,y,used,important;
    }
    internal sealed class Command{
        public string Name,Glyph;
        public ImageSource Icon;
        public Action Run;
    }
    internal readonly List<Command> Actions=new List<Command>();
    public void Add(string name,string glyph,Action action,ImageSource icon=null){
        Actions.Add(new Command{Name=name,Glyph=glyph,Run=action,Icon=icon});
    }
    public void Separator(){Actions.Add(null);}
    static IntPtr Bitmap(Command command,double scale){
        int s=(int)Math.Ceiling(28*scale);
        var target=new RenderTargetBitmap(s,s,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var d=visual.RenderOpen()){
            if(command.Icon!=null)d.DrawImage(command.Icon,new Rect(s*.15,s*.15,s*.70,s*.70));
            else{
                var label=UI.Glyph(command.Glyph,s*.56);label.Foreground=dark?Brushes.White:SystemColors.MenuTextBrush;
                label.Measure(new Size(s,s));label.Arrange(new Rect(label.DesiredSize));
                d.DrawRectangle(new VisualBrush(label),null,new Rect((s-label.ActualWidth)/2,(s-label.ActualHeight)/2,label.ActualWidth,label.ActualHeight));
            }
        }
        target.Render(visual);
        var h=new Header{size=40,width=s,height=-s,planes=1,bits=32};IntPtr bits;
        var bmp=CreateDIBSection(IntPtr.Zero,ref h,0,out bits,IntPtr.Zero,0);
        if(bmp!=IntPtr.Zero)try{target.CopyPixels(Int32Rect.Empty,bits,s*s*4,s*4);}
        catch{DeleteObject(bmp);throw;}
        return bmp;
    }
    public void Show(Window window,FrameworkElement origin,IntPtr target){
        var p=origin.PointToScreen(new Point(origin.ActualWidth/2,0));
        ShowCore(window,(int)Math.Round(p.X),(int)Math.Round(p.Y-6*TaskDock.Scale),target,true);
    }
    public void ShowAtPointer(Window window){
        var p=System.Windows.Forms.Cursor.Position;
        ShowCore(window,p.X,p.Y,IntPtr.Zero,false);
    }
    public void ShowAt(Window window,FrameworkElement origin){
        var p=origin.PointToScreen(new Point(12,Math.Min(origin.ActualHeight,24)));
        ShowCore(window,(int)Math.Round(p.X),(int)Math.Round(p.Y),IntPtr.Zero,false);
    }
    void ShowCore(Window window,int x,int y,IntPtr target,bool taskbar){
        FollowWindows();
        var owner=new WindowInteropHelper(window).Handle;
        if(target!=IntPtr.Zero && (Keyboard.Modifiers&ModifierKeys.Shift)!=0){
            var system=GetSystemMenu(target,false);
            if(system!=IntPtr.Zero){
                SetForegroundWindow(owner);
                int verb=TrackPopupMenuEx(system,0x126,x,y,owner,IntPtr.Zero);
                if(verb!=0)PostMessage(target,0x112,new IntPtr(verb),IntPtr.Zero);
                return;
            }
        }
        IntPtr menu=CreatePopupMenu();
        if(menu==IntPtr.Zero)return;
        var images=new List<IntPtr>();
        try{
            for(int i=0;i<Actions.Count;i++){
                var command=Actions[i];
                if(command==null){AppendMenu(menu,0x800,UIntPtr.Zero,null);continue;}
                uint id=(uint)i+1;
                AppendMenu(menu,0,(UIntPtr)id,command.Name.Replace("&","&&"));
                var bmp=Bitmap(command,TaskDock.Scale);
                if(bmp!=IntPtr.Zero){
                    images.Add(bmp);
                    var info=new Info{size=(uint)Marshal.SizeOf(typeof(Info)),mask=0x80,bitmap=bmp};
                    SetMenuItemInfo(menu,id,false,ref info);
                }
            }
            SetForegroundWindow(owner);
            int chosen=TrackPopupMenuEx(menu,taskbar?0x126u:0x102u,x,y,owner,IntPtr.Zero);
            if(chosen>0&&chosen<=Actions.Count)Actions[chosen-1].Run();
        }catch(Exception error){App.Report(error.Message);}
        finally{
            DestroyMenu(menu);foreach(var image in images)DeleteObject(image);
        }
    }
    public static void CloseWindow(IntPtr handle){PostMessage(handle,0x10,IntPtr.Zero,IntPtr.Zero);}
 }
}
