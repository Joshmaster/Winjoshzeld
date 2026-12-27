using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Winjoshzeld {
 // Each visible instance shares a clock and an image with its matching peers.
 internal sealed class Art : Image {
    static readonly Dictionary<string, Sequence> live = new Dictionary<string, Sequence>();
    static readonly Stopwatch clock = Stopwatch.StartNew();
    public static void Refresh(){
        CompositionTarget.Rendering-=Render;
        next=0;
        if(live.Count>0&&Prefs.Motion&&SystemParameters.ClientAreaAnimation)CompositionTarget.Rendering+=Render;
    }
    readonly string name,fixedTheme;
    Sequence current;
    Window host;
    public Art(string name,string theme=null) {
        this.name=name;fixedTheme=theme;
        Stretch=Stretch.Fill; IsHitTestVisible=false;
        Loaded+=delegate{host=Window.GetWindow(this);if(host!=null)host.StateChanged+=StateChanged;Track();};
        Unloaded+=delegate{if(host!=null)host.StateChanged-=StateChanged;host=null;Release();};
        IsVisibleChanged+=delegate{Track();};
    }
    void StateChanged(object sender,EventArgs e){Track();}
    internal void Retheme(){
        if(current!=null && current.id!=(fixedTheme??Prefs.Theme)+"."+name){Release();Track();}
    }
    void Track(){
        if (!IsVisible || !IsLoaded || (host!=null&&host.WindowState==WindowState.Minimized)) { Release(); return; }
        if(current!=null) return;
        string id=(fixedTheme??Prefs.Theme)+"."+name;
        if(!live.TryGetValue(id,out current)){
            current=new Sequence(id);live.Add(id,current);
            if(live.Count==1 && Prefs.Motion && SystemParameters.ClientAreaAnimation)
                CompositionTarget.Rendering+=Render;
        }
        views.Add(this);current.count++;
        if(current.count==1)current.Draw(clock.Elapsed.Ticks);
        Source=current.bitmap;
        if(changed!=null)changed();
    }
    void Release(){
        if(current==null)return;
        views.Remove(this);
        if(--current.count==0)live.Remove(current.id);
        current=null;Source=null;if(changed!=null)changed();
        if(live.Count==0)CompositionTarget.Rendering-=Render;
    }
    // With WPF software rendering a full animated surface also repaints the controls
    // above it. Keep the outer artwork and invalidate only the moving seal.
    internal static bool Software(){
        int tier=RenderCapability.Tier>>16;
        if(tier==0)return true;
        try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Avalon.Graphics","DisableHWAcceleration",0))!=0;}
        catch(System.Security.SecurityException){return false;}
        catch(UnauthorizedAccessException){return false;}
        catch(FormatException){return false;}
        catch(IOException){return false;}
    }
    internal static FrameworkElement Backdrop(){
        var center=new Art("vigilia");
        if(!Software())return center;
        var grid=new Grid{IsHitTestVisible=false};
        var still=new Image{Stretch=Stretch.Fill};
        grid.Children.Add(still);grid.Children.Add(center);
        RenderOptions.SetBitmapScalingMode(center,BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetBitmapScalingMode(still,BitmapScalingMode.NearestNeighbor);
        center.changed=delegate{
            still.Source=center.current==null?null:center.current.Still;
        };
        grid.Loaded+=delegate{
            if(grid.Opacity!=1){
                still.Opacity=center.Opacity=grid.Opacity;
                grid.Opacity=1;
            }
        };
        grid.SizeChanged+=delegate{
            double w=grid.ActualWidth,h=grid.ActualHeight;
            if(w<2||h<2)return;
            double left=Math.Round(w*.175),top=Math.Round(h*.14);
            var seal=new RectangleGeometry(new Rect(left,top,w-2*left,h-2*top));
            seal.Freeze();
            var outside=new GeometryGroup{FillRule=FillRule.EvenOdd};
            outside.Children.Add(new RectangleGeometry(new Rect(0,0,w,h)));
            outside.Children.Add(seal);outside.Freeze();
            still.Clip=outside;center.Clip=seal;
        };
        return grid;
    }
    Action changed;
    static readonly HashSet<Art> views=new HashSet<Art>();
    static long next;
    public static int RenderEvents,Frames,Skipped;
    static void Render(object sender,EventArgs e){
        RenderEvents++;
        long now=clock.Elapsed.Ticks;
        long duration=TimeSpan.TicksPerSecond/Prefs.Fps;
        // Keep the phase through irregular WPF callbacks. Allow at most one
        // late frame of debt, and never issue more than one draw per callback.
        if(now+duration/3<next){
            // Keep the composition cadence through a held frame. Only resubmit
            // the smallest visible view, with the existing pixels and phase.
            Art smallest=null;
            foreach(var v in views)
                if(smallest==null||v.ActualWidth*v.ActualHeight<smallest.ActualWidth*smallest.ActualHeight)smallest=v;
            if(smallest!=null)smallest.InvalidateVisual();
            return;
        }
        next=next==0?now+duration:Math.Max(next+duration,now);
        Frames++;
        foreach(var c in live.Values)c.Draw(now);
    }
    internal sealed class Sequence {
        public readonly WriteableBitmap bitmap;
        BitmapSource still;
        public BitmapSource Still{
            get{
                if(still==null){var first=bitmap.Clone();first.Freeze();still=first;}
                return still;
            }
        }
        public readonly string id;
        public int count;
        readonly int frames,w,h,n;
        readonly int[] indices;
        readonly uint[] colors;
        readonly byte[] samples;
        readonly Int32Rect rect;
        public Sequence(string key){
            id=key;
            using(var r=new BinaryReader(new DeflateStream(Assembly.GetExecutingAssembly().GetManifestResourceStream(key),CompressionMode.Decompress))){
                if(r.ReadUInt32()!=0x31464A57) throw new InvalidDataException(key);
                w=r.ReadInt32();h=r.ReadInt32();frames=r.ReadInt32();n=r.ReadInt32();r.ReadUInt32();
                if(w<1||w>2048||h<1||h>1080||frames<2||frames>300||n<1||n>w*h)throw new InvalidDataException(key);
                bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
                rect=new Int32Rect(0,0,w,h);
                bitmap.WritePixels(rect,r.ReadBytes(w*h*4),w*4,0);
                indices=new int[n]; colors=new uint[frames*256];samples=new byte[frames*n];
                for(int i=0;i<n;i++){
                    int index=r.ReadInt32();if(index<0||index>=w*h)throw new InvalidDataException(key);
                    indices[i]=(index/w)*(bitmap.BackBufferStride/4)+index%w;
                }
                for(int j=0;j<frames;j++){
                    Buffer.BlockCopy(r.ReadBytes(1024),0,colors,1024*j,1024);
                    Buffer.BlockCopy(r.ReadBytes(n),0,samples,n*j,n);
                }
            }
        }
        static uint Mix(uint a,uint b,uint f){
            return (((a&0xff00ff)*(256-f)+(b&0xff00ff)*f+0x800080)>>8)&0xff00ff;
        }
        public unsafe void Draw(long ticks) {
            if(!bitmap.TryLock(new Duration(TimeSpan.FromMilliseconds(1)))){Skipped++;return;}
            try{
                long phase=ticks*60*256/10000000;
                int a=(int)((phase>>8)%frames), b=(a+1)%frames;
                uint f=(uint)phase&255;
                uint* dest=(uint*)bitmap.BackBuffer;
                int p=a*n,q=b*n;
                for(int i=0;i<n;i++){
                    uint x=colors[a*256+samples[p+i]], y=colors[b*256+samples[q+i]];
                    dest[indices[i]]=x==y?x:Mix(x,y,f)|(Mix(x>>8,y>>8,f)<<8);
                }
                bitmap.AddDirtyRect(rect);
            } finally { bitmap.Unlock(); }
        }
    }
 }
}
