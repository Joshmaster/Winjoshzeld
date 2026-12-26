using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Net.NetworkInformation;
namespace Winjoshzeld{
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Devices{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Enumerator{void Skip();void GetDefaultAudioEndpoint(int flow,int role,out Device d);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Device{void Activate(ref Guid iid,int ctx,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object v);}
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Volume{
    void Skip1();void Skip2();void Skip3();void Skip4();
    void SetMasterVolumeLevelScalar(float level,ref Guid guid);void Skip5();
    void GetMasterVolumeLevelScalar(out float level);
    void Skip6();void Skip7();void Skip8();void Skip9();
    void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid guid);
    void GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
 }
 internal class PopupBase:Window {
    protected StackPanel stack=new StackPanel{Margin=new Thickness(22,20,22,18)};
    protected PopupBase(string title,double height){
        Title=title; Width=390;Height=height;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;
        var panel=UI.Panel();panel.Background=UI.Bg;panel.BorderBrush=UI.Gold;Content=panel;
        var grid=new Grid();panel.Child=grid;
        var mural=UI.Art("vigilia");mural.Opacity=.18;grid.Children.Add(mural);grid.Children.Add(stack);
        var head=new DockPanel{Margin=new Thickness(0,0,0,14)};
        var close=UI.Button("✕",Close);close.Padding=new Thickness(8,4,8,4);DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        var label=UI.Text(title,19);label.Foreground=UI.Gold;label.FontWeight=FontWeights.SemiBold;
        head.Children.Add(label);stack.Children.Add(head);
    }
 }
 internal sealed class CalendarPanel:PopupBase{
    public CalendarPanel():base("Calendário",338){
        var d=DateTime.Today;var title=UI.Text("",16);var days=new System.Windows.Controls.Primitives.UniformGrid{Columns=7,Rows=7};
        var header=new DockPanel();stack.Children.Add(header);
        title.TextAlignment=TextAlignment.Center;Action fill=delegate{
            days.Children.Clear();title.Text=d.ToString("MMMM yyyy",new System.Globalization.CultureInfo("pt-BR"));
            foreach(string name in new[]{"D","S","T","Q","Q","S","S"}){var t=UI.Text(name,12);t.Foreground=UI.Muted;t.TextAlignment=TextAlignment.Center;days.Children.Add(t);}
            var start=new DateTime(d.Year,d.Month,1);start=start.AddDays(-(int)start.DayOfWeek);
            for(int i=0;i<42;i++){var day=start.AddDays(i);var t=UI.Text(day.Day.ToString(),13);t.TextAlignment=TextAlignment.Center;
                t.Foreground=day==DateTime.Today?UI.Bg:day.Month==d.Month?UI.Fg:UI.Muted;
                days.Children.Add(new Border{Child=t,Background=day==DateTime.Today?UI.Accent:Brushes.Transparent,CornerRadius=new CornerRadius(8),Margin=new Thickness(1)});}
        };
        var next=UI.Button("›",delegate{d=d.AddMonths(1);fill();});DockPanel.SetDock(next,Dock.Right);
        header.Children.Add(next);header.Children.Add(UI.Button("‹",delegate{d=d.AddMonths(-1);fill();}));header.Children.Add(title);days.Height=205;stack.Children.Add(days);fill();
    }
 }
 internal sealed class Quick:PopupBase {
    public Quick():base("Controles rápidos",345){
        var tiles=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=2,Height=108};stack.Children.Add(tiles);
        Action<string,string,string> tile=delegate(string icon,string label,string url){
            var b=UI.Button("",delegate{try{Process.Start(url);}catch(Exception e){App.Report(e.Message);}});
            System.Windows.Automation.AutomationProperties.SetName(b,label);
            var row=new StackPanel{Orientation=Orientation.Horizontal};var g=UI.Glyph(icon,17);g.Foreground=UI.Accent;g.Margin=new Thickness(0,0,10,0);
            row.Children.Add(g);row.Children.Add(UI.Text(label,13));b.Content=row;b.Margin=new Thickness(3);tiles.Children.Add(b);
        };
        tile("\uE701","Rede","ms-settings:network-status");tile("\uE702","Bluetooth","ms-settings:bluetooth");
        tile("\uE7F4","Tela","ms-settings:display");tile("\uE767","Saída de áudio","ms-settings:sound");
        var status=UI.Text(NetworkInterface.GetIsNetworkAvailable()?"Rede disponível":"Sem conexão de rede",12);
        status.Foreground=UI.Muted;status.Margin=new Thickness(4,10,0,16);stack.Children.Add(status);
        try {
            Device d;((Enumerator)new Devices()).GetDefaultAudioEndpoint(0,1,out d);
            object obj;Guid id=typeof(Volume).GUID,ctx=Guid.Empty;
            d.Activate(ref id,23,IntPtr.Zero,out obj);
            var volume=(Volume)obj;float level;bool mute;volume.GetMasterVolumeLevelScalar(out level);volume.GetMute(out mute);
            var bar=new DockPanel();var label=UI.Text("",13);label.Width=48;label.TextAlignment=TextAlignment.Right;
            var muteBtn=UI.Button("",null);var slider=new Slider{Minimum=0,Maximum=100,Value=100*level,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
            Action refresh=delegate{label.Text=Math.Round(slider.Value)+"%";muteBtn.Content=UI.Glyph(mute?"\uE74F":"\uE767",18);};
            System.Windows.Automation.AutomationProperties.SetName(slider,"Volume");
            System.Windows.Automation.AutomationProperties.SetName(muteBtn,"Ativar ou silenciar o som");
            bool reading=false;
            muteBtn.ToolTip="Ativar ou silenciar o som";muteBtn.Click+=delegate{try{volume.GetMute(out mute);volume.SetMute(!mute,ref ctx);mute=!mute;refresh();}catch{Close();}};
            slider.ValueChanged+=delegate{if(reading)return;try{volume.SetMasterVolumeLevelScalar((float)(slider.Value/100),ref ctx);refresh();}catch{Close();}};
            var sync=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
            sync.Tick+=delegate{
                if(!IsVisible||slider.IsMouseCaptureWithin)return;
                try{
                    bool now;volume.GetMute(out now);volume.GetMasterVolumeLevelScalar(out level);
                    if(mute==now&&Math.Abs(slider.Value-level*100)<.05)return;
                    reading=true;mute=now;slider.Value=level*100;refresh();
                }catch{sync.Stop();Close();}finally{reading=false;}
            };
            Loaded+=delegate{sync.Start();};Closed+=delegate{sync.Stop();};
            DockPanel.SetDock(label,Dock.Right);bar.Children.Add(label);bar.Children.Add(muteBtn);bar.Children.Add(slider);stack.Children.Add(bar);refresh();
        }catch {stack.Children.Add(UI.Text("Nenhuma saída de áudio disponível",13));}
        var btn=UI.Button("Configurações do Winjoshzeld",delegate{Close();App.Settings();});btn.Margin=new Thickness(2,15,2,0);stack.Children.Add(btn);
    }
 }
}
