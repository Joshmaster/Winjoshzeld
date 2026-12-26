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
        current.count++;Source=current.bitmap;
    }
    void Release(){
        if(current==null)return;
        if(--current.count==0)live.Remove(current.id);
        current=null;Source=null;
        if(live.Count==0) CompositionTarget.Rendering-=Render;
    }
    static long next;
    public static int RenderEvents,Frames,Skipped;
    static void Render(object sender,EventArgs e){
        long ms=clock.Elapsed.Ticks;
        RenderEvents++;
        long duration=10000000/Prefs.Fps;
        if(ms+duration/3<next)return;
        next=Math.Max(next+duration,ms+duration-duration/3);
        Frames++;
        foreach(var c in live.Values)c.Draw(ms,UI.Pressing);
    }
    internal sealed class Sequence {
        public readonly WriteableBitmap bitmap;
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
        long lastDraw;
        public unsafe void Draw(long ticks,bool pressing=false) {
            // During the short press, keep the large backdrop out of the critical
            // path. Sample the same clock so the next frame stays in phase.
            if(pressing&&w*h>400000&&ticks-lastDraw<TimeSpan.TicksPerMillisecond*120)return;
            if(!bitmap.TryLock(new Duration(TimeSpan.FromMilliseconds(1)))){Skipped++;return;}
            lastDraw=ticks;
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
