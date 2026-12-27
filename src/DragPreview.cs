using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Winjoshzeld {
 [ComVisible(true),Guid("00000121-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface IDragSource {
    [PreserveSig]int QueryContinueDrag([MarshalAs(UnmanagedType.Bool)]bool escape,uint keys);
    [PreserveSig]int GiveFeedback(uint effect);
 }

 // The OLE drag loop drives this surface, including over windows in other processes.
 [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
 internal sealed class DragPreview:IDragSource,IDisposable {
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    readonly HwndSource surface;
    readonly int width,height,gap;
    System.Drawing.Point last;
    bool shown;

    internal DragPreview(string path,int count){
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var icon=UI.Icon(path,32);
        if(icon!=null)row.Children.Add(new Image{Source=icon,Width=28,Height=28,Margin=new Thickness(0,0,9,0)});
        var title=UI.Text(Path.GetFileName(path),13);
        title.TextTrimming=TextTrimming.CharacterEllipsis;
        title.MaxWidth=182;title.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(title);
        if(count>1){
            var n=UI.Text(count.ToString(),12);n.Foreground=UI.Bg;n.FontWeight=FontWeights.Bold;
            row.Children.Add(new Border{Child=n,Background=UI.Accent,CornerRadius=new CornerRadius(11),
                Margin=new Thickness(9,0,0,0),Padding=new Thickness(7,2,7,2),VerticalAlignment=VerticalAlignment.Center});
        }
        var card=new Border{Child=row,CornerRadius=new CornerRadius(10),Padding=new Thickness(9,6,11,6),
            BorderThickness=new Thickness(1),BorderBrush=UI.Gold,Background=UI.Surface,Opacity=.94,
            SnapsToDevicePixels=true,IsHitTestVisible=false};
        card.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        double scale=TaskDock.Scale;
        width=(int)Math.Ceiling(card.DesiredSize.Width*scale);
        height=(int)Math.Ceiling(card.DesiredSize.Height*scale);
        gap=(int)Math.Ceiling(18*scale);
        // Non-activating and click-through so this can never take the drop.
        var args=new HwndSourceParameters("",width,height){
            WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000000|0x80|0x20|8,
            UsesPerPixelOpacity=true
        };
        surface=new HwndSource(args);
        try{
            surface.CompositionTarget.BackgroundColor=Colors.Transparent;
            surface.RootVisual=card;
            Follow();
        }catch{surface.Dispose();throw;}
    }
    void Follow(){
        var p=Forms.Cursor.Position;
        if(shown&&last==p)return;
        var bounds=Forms.Screen.FromPoint(p).Bounds;
        int x=p.X+gap,y=p.Y+gap;
        if(x+width>bounds.Right)x=p.X-width-gap;
        if(y+height>bounds.Bottom)y=p.Y-height-gap;
        SetWindowPos(surface.Handle,new IntPtr(-1),x,y,width,height,0x10|0x40|1);
        shown=true;last=p;
    }
    public int GiveFeedback(uint effect){
        Follow();
        return 0x40102; // DRAGDROP_S_USEDEFAULTCURSORS
    }
    public int QueryContinueDrag(bool escape,uint keys){
        if(escape||(keys&2)!=0)return 0x40101;
        return (keys&1)==0?0x40100:0;
    }
    public void Dispose(){surface.Dispose();}
 }
}
