using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Media.Animation;

namespace Winjoshzeld {
 internal static class UI {
    public static SolidColorBrush Bg,Surface,Accent,Gold,Fg,Muted,Line,Hover,Selection;
    public static bool Z {get{return Prefs.Theme=="Zonai";}}
    public static SolidColorBrush Paint(string code) {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();return b;
    }
    public static void Apply(bool hybrid=false){
        Bg=Paint(Z?"#071F1C":"#071421"); Surface=Paint(Z?"#10372F":"#10283D");
        Accent=Paint(Z?"#71FFD1":"#52DFFF"); Gold=Paint(Z?"#E6C77E":"#FFAC53");
        Fg=Paint(Z?"#FFF4D9":"#EFF8FF"); Muted=Paint(Z?"#AFD2C5":"#A9C8DB");
        Line=Paint(Z?"#485F56":"#355269");Hover=Paint(Z?"#1C5045":"#194566"); Selection=Paint(Z?"#276455":"#215D80");
        string styles=@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
        <SolidColorBrush x:Key='{x:Static SystemColors.MenuBrushKey}' Color='@bg'/>
        <SolidColorBrush x:Key='{x:Static SystemColors.MenuTextBrushKey}' Color='@fg'/>
        <SolidColorBrush x:Key='{x:Static SystemColors.HighlightBrushKey}' Color='@sel'/>
        <SolidColorBrush x:Key='{x:Static SystemColors.ControlBrushKey}' Color='@surface'/>
        <Style TargetType='CheckBox'>
          <Setter Property='Cursor' Value='Hand'/>
          <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
            <DockPanel LastChildFill='True'>
              <Border x:Name='track' DockPanel.Dock='Right' CornerRadius='10' Width='36' Height='19' Background='@surface' BorderThickness='1' BorderBrush='@line'>
                <Ellipse x:Name='knob' Width='11' Height='11' Margin='3,0' HorizontalAlignment='Left' Fill='@fg'/>
              </Border>
              <ContentPresenter VerticalAlignment='Center'/>
            </DockPanel>
            <ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='knob' Property='Fill' Value='@bg'/><Setter TargetName='track' Property='Background' Value='@accent'/></Trigger>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='track' Property='BorderBrush' Value='@gold'/></Trigger>
              <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='track' Property='BorderBrush' Value='@fg'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        <Style TargetType='ScrollBar'>
          <Style.Triggers><Trigger Property='Orientation' Value='Vertical'>
            <Setter Property='Width' Value='11'/><Setter Property='Template'><Setter.Value>
              <ControlTemplate TargetType='ScrollBar'>
                <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
                  <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
                  <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='@line' Margin='2,1'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                  <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
                </Track>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Trigger></Style.Triggers>
        </Style>
        <Style TargetType='ToolTip'><Setter Property='Background' Value='@surface'/><Setter Property='Foreground' Value='@fg'/><Setter Property='BorderBrush' Value='@line'/><Setter Property='Padding' Value='8,5'/></Style>
        <Style TargetType='Button'>
        <Setter Property='Foreground' Value='@fg'/><Setter Property='Background' Value='@surface'/>
        <Setter Property='Padding' Value='12,8'/><Setter Property='Cursor' Value='Hand'/>
        <Setter Property='BorderBrush' Value='Transparent'/><Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7'>
          <Grid>
            <Border x:Name='wave' CornerRadius='6' IsHitTestVisible='False'/>
            <ContentPresenter x:Name='face' Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' RecognizesAccessKey='True'/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='@hover'/><Setter TargetName='b' Property='BorderBrush' Value='@accent'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='@accent'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='@sel'/><Setter TargetName='b' Property='Opacity' Value='.72'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.42'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
        <Style TargetType='TextBox'><Setter Property='Background' Value='@bg'/><Setter Property='Foreground' Value='@fg'/><Setter Property='CaretBrush' Value='@accent'/><Setter Property='BorderBrush' Value='@line'/><Setter Property='SelectionBrush' Value='@accent'/><Setter Property='Padding' Value='9,6'/></Style>
        <Style TargetType='ListBox'><Setter Property='Foreground' Value='@fg'/><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/></Style>
        <Style TargetType='ListBoxItem'><Setter Property='Foreground' Value='@fg'/><Setter Property='Padding' Value='6,4'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Border x:Name='b' CornerRadius='5' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='@hover'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='@sel'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
        <Style TargetType='ContextMenu'><Setter Property='Background' Value='@bg'/><Setter Property='Foreground' Value='@fg'/><Setter Property='BorderBrush' Value='@gold'/><Setter Property='Padding' Value='5'/></Style>
        <Style TargetType='MenuItem'><Setter Property='Foreground' Value='@fg'/><Setter Property='Background' Value='@bg'/><Setter Property='Padding' Value='8,5'/><Style.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter Property='Foreground' Value='#061A24'/></Trigger></Style.Triggers></Style>
        </ResourceDictionary>";
        if(hybrid)styles=styles.Replace("@accent","#63E4FF");
        Application.Current.Resources=(ResourceDictionary)XamlReader.Parse(styles.Replace("@bg",Bg.ToString()).Replace("@fg",Fg.ToString()).Replace("@line",Line.ToString()).Replace("@surface",Surface.ToString()).Replace("@hover",Hover.ToString()).Replace("@sel",Selection.ToString()).Replace("@accent",Accent.ToString()).Replace("@gold",Gold.ToString()));
    }
    public static T Timed<T>(T animation) where T:Timeline{
        Timeline.SetDesiredFrameRate(animation,Prefs.Fps);
        return animation;
    }
    public static void Enter(FrameworkElement target,double rise=9,int ms=165,double zoom=1,double start=.48,double anchor=.5){
        if(target==null||!Prefs.Motion||!SystemParameters.ClientAreaAnimation)return;
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        Func<double,double,int,DoubleAnimation> tween=(from,to,length)=>Timed(new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(length)){
            EasingFunction=ease,FillBehavior=FillBehavior.Stop
        });
        var shift=new TranslateTransform();
        var transforms=new TransformGroup();
        if(zoom!=1){
            target.RenderTransformOrigin=new Point(anchor,1);
            var scale=new ScaleTransform();
            transforms.Children.Add(scale);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,tween(zoom,1,ms));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,tween(zoom,1,ms));
        }
        transforms.Children.Add(shift);
        target.RenderTransform=transforms;
        shift.BeginAnimation(TranslateTransform.YProperty,tween(rise,0,ms));
        target.BeginAnimation(UIElement.OpacityProperty,tween(start,1,ms*3/4));
    }
    public static ContextMenu Menu(){
        var menu=new ContextMenu();
        menu.Opened+=delegate{Enter(menu,6,135,1,.28);};
        return menu;
    }
    // Advance short presses from the compositor clock. Avoid quantizing a short
    // gesture twice (once by a WPF timeline and again by the display).
    sealed class Pulse {
        public ScaleTransform scale;
        public Border wave;
        public LinearGradientBrush light;
        public double start,depth,from,next;
    }
    static readonly List<Pulse> pulses=new List<Pulse>();
    public static bool Pressing {get{return pulses.Count>0;}}
    static readonly System.Diagnostics.Stopwatch motionClock=System.Diagnostics.Stopwatch.StartNew();
    static void DrawPress(object sender,EventArgs args){
        double now=motionClock.Elapsed.TotalMilliseconds,step=1000.0/Prefs.Fps;
        for(int i=pulses.Count-1;i>=0;--i){
            var p=pulses[i];double t=(now-p.start)/265;
            if(t>=1||!Prefs.Motion){
                if(p.wave!=null)p.wave.Background=null;
                p.scale.ScaleX=p.scale.ScaleY=1;pulses.RemoveAt(i);continue;
            }
            if(now+step*.33<p.next)continue;
            p.next=Math.Max(p.next+step,now+step*.67);
            double u=t<.28?t/.28:(t-.28)/.72;
            double value=t<.28?p.from+(1-p.depth-p.from)*Math.Sin(u*Math.PI*.5)
                :1-p.depth*Math.Cos(u*Math.PI*1.45)*(1-u)*(1-u);
            p.scale.ScaleX=p.scale.ScaleY=value;
            if(p.light!=null){
                double x=1.7*t-.35;
                p.light.StartPoint=new Point(x-.36,.45);
                p.light.EndPoint=new Point(x+.36,.55);
                p.light.Opacity=.26*(1-t*t);
            }
        }
        if(pulses.Count==0)CompositionTarget.Rendering-=DrawPress;
    }
    // Animate only the content. Hit boxes, focus and layout stay fixed.
    public static void Press(Control control){
        if(!Prefs.Motion||!SystemParameters.ClientAreaAnimation||!control.IsEnabled||
           VisualTreeHelper.GetChildrenCount(control)==0)return;
        var border=VisualTreeHelper.GetChild(control,0) as Border;
        var content=control.Template.FindName("face",control) as UIElement;
        if(content==null&&border!=null)content=border.Child;
        if(content==null)return;
        var scale=content.RenderTransform as ScaleTransform;
        if(scale==null||scale.IsFrozen){
            scale=new ScaleTransform();
            content.RenderTransformOrigin=new Point(.5,.5);content.RenderTransform=scale;
        }
        double depth=Math.Min(.105,6/Math.Max(1,control.ActualWidth));
        if(pulses.Count==0)CompositionTarget.Rendering+=DrawPress;
        pulses.RemoveAll(p=>p.scale==scale);
        double now=motionClock.Elapsed.TotalMilliseconds;
        var pulse=new Pulse{scale=scale,depth=depth,from=scale.ScaleX,start=now,next=now};
        pulse.wave=control.Template.FindName("wave",control) as Border;
        if(pulse.wave!=null){
            var color=Accent.Color;
            var clear=Color.FromArgb(0,color.R,color.G,color.B);
            pulse.light=new LinearGradientBrush{Opacity=0};
            pulse.light.GradientStops.Add(new GradientStop(clear,0));
            pulse.light.GradientStops.Add(new GradientStop(color,.47));
            pulse.light.GradientStops.Add(new GradientStop(clear,1));
            pulse.wave.Background=pulse.light;
        }
        pulses.Add(pulse);
    }
    public static Button Button(string text,Action action,bool pulse=true){
        Button b=new Button{ Content=text, FontSize=13, VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center };
        if(pulse){
            b.PreviewMouseLeftButtonDown+=delegate{Press(b);};
            b.PreviewKeyDown+=delegate(object o,System.Windows.Input.KeyEventArgs e){
                if(!e.IsRepeat&&(e.Key==System.Windows.Input.Key.Space||e.Key==System.Windows.Input.Key.Enter))Press(b);
            };
        }
        b.Click+=delegate{if(action!=null)action();};return b;
    }
    public static TextBlock Text(string text,double size){return new TextBlock{Text=text,Foreground=Fg,FontSize=size,VerticalAlignment=VerticalAlignment.Center};}
    public static Border Panel(){return new Border{CornerRadius=new CornerRadius(12),BorderBrush=Line,BorderThickness=new Thickness(1),Background=Surface};}
    public static FrameworkElement Art(string name){return new Art(name);}
    public static TextBlock Glyph(string code,double size){var t=Text(code,size);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;}
    public static void Motion(UIElement target, DependencyProperty prop,double to,int ms){
        if(Prefs.Motion && SystemParameters.ClientAreaAnimation)target.BeginAnimation(prop,Timed(new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}}));
        else target.SetValue(prop,to);
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Info{
        public IntPtr icon;public int index;public uint attr;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;
    }
    [DllImport("shell32",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attr,out Info info,uint size,uint flags);
    [DllImport("user32")]static extern bool DestroyIcon(IntPtr h);
    public static ImageSource Icon(string path,int size){
        Info f=new Info();
        try {
            if(string.IsNullOrEmpty(path))return null;
            SHGetFileInfo(path,0,out f,(uint)Marshal.SizeOf(typeof(Info)),size<=16?257u:256u);
            if(f.icon==IntPtr.Zero)return null;
            var icon=Imaging.CreateBitmapSourceFromHIcon(f.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());icon.Freeze();return icon;
        }catch{return null;}finally{if(f.icon!=IntPtr.Zero)DestroyIcon(f.icon);}
    }
    public static BitmapFrame Emblem(){
        using(var s=typeof(UI).Assembly.GetManifestResourceStream(Prefs.Theme+".ico")){
            var frames=new IconBitmapDecoder(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames;
            var best=frames[0];
            foreach(var f in frames)if(Math.Abs(f.PixelWidth-48)<Math.Abs(best.PixelWidth-48))best=f;
            best.Freeze();return best;
        }
    }
    [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(IntPtr handle,int key,ref int value,int size);
    public static SolidColorBrush[] Palette(){
        return new[]{Bg,Surface,Accent,Gold,Fg,Muted,Line,Hover,Selection};
    }
    public static void UpdateWindow(Window w,SolidColorBrush[] old){
        var palette=Palette();
        var nodes=new Stack<DependencyObject>();nodes.Push(w);
        while(nodes.Count>0){
            var node=nodes.Pop();
            if(node is Art)((Art)node).Retheme();
            foreach(var prop in new[]{Control.ForegroundProperty,Control.BackgroundProperty,Control.BorderBrushProperty,Border.BackgroundProperty,Border.BorderBrushProperty}){
                var value=node.ReadLocalValue(prop) as SolidColorBrush;
                if(value==null)continue;
                int i=Array.IndexOf(old,value);
                if(i>=0)node.SetCurrentValue(prop,palette[i]);
            }
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)nodes.Push(VisualTreeHelper.GetChild(node,i));
        }
        w.Icon=Emblem();Frame(w);
    }
    static void Frame(Window w){
            var h=new WindowInteropHelper(w).Handle;int dark=1;DwmSetWindowAttribute(h,20,ref dark,4);
            var c=Bg.Color;int bg=c.R+256*c.G+65536*c.B;DwmSetWindowAttribute(h,35,ref bg,4);
            c=Gold.Color;int border=c.R+256*c.G+65536*c.B;DwmSetWindowAttribute(h,34,ref border,4);
    }
    public static void Reframe(Window w){w.Icon=Emblem();Frame(w);}
    public static void InitialColor(Window w){
        if(w.AllowsTransparency){
            w.Loaded+=delegate{
                var surface=w.Content as FrameworkElement;
                if(w is Launcher){
                    double x=System.Windows.Forms.Cursor.Position.X/TaskDock.Scale-w.Left;
                    Enter(surface,40,265,.92,.06,Math.Max(.05,Math.Min(.95,x/w.Width)));
                }else if(w is DesktopMenu)Enter(surface,9,155,.985,.15);
                else Enter(surface,24,215,.955,.12);
            };
            return;
        }
        w.SourceInitialized+=delegate{
            var hwnd=new WindowInteropHelper(w).Handle;
            var source=HwndSource.FromHwnd(hwnd);
            if(source!=null&&source.CompositionTarget!=null)source.CompositionTarget.BackgroundColor=Bg.Color;
            // DWM can present the window before WPF sends the first themed frame.
            // Keep the surface off screen until that frame is ready.
            const int DWMWA_CLOAK=13;
            int cloak=1;
            if(DwmSetWindowAttribute(hwnd,DWMWA_CLOAK,ref cloak,4)!=0){
                w.Loaded+=delegate{Enter(w.Content as FrameworkElement);};
                return;
            }
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
            EventHandler reveal=null,rendered=null;
            rendered=delegate{
                w.ContentRendered-=rendered;
                // WPF may signal ContentRendered while DWM still has a blank
                // surface for a newly created folder. Allow the next presents.
                if(w is Files){
                    timer.Stop();timer.Interval=TimeSpan.FromMilliseconds(50);timer.Start();
                }else reveal(null,EventArgs.Empty);
            };
            reveal=delegate{
                timer.Stop();timer.Tick-=reveal;w.ContentRendered-=rendered;
                if(source!=null&&!source.IsDisposed){
                    Enter(w.Content as FrameworkElement,12,185,1,.58);
                    int show=0;DwmSetWindowAttribute(hwnd,DWMWA_CLOAK,ref show,4);
                }
            };
            timer.Tick+=reveal;w.ContentRendered+=rendered;
            w.Closed+=delegate{timer.Stop();};
            timer.Start();
        };
    }
    public static void Chrome(Window w){
        InitialColor(w);
        w.Icon=Emblem();w.FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
        w.SourceInitialized+=delegate{Frame(w);};
    }
 }
}
