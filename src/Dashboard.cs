using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Linq;
namespace Winjoshzeld{
 internal sealed class Dashboard:Window{
    string theme=Prefs.Theme;int fps=Prefs.Fps;
    Button z,s,apply,onlyApp;
    WrapPanel rates;
    CheckBox motion,lift,folders,resident,replace,multi,login,newWindow,desktopMenu,recover;
    StackPanel options;
    public Dashboard(){
        Title="Winjoshzeld";Width=930;Height=Math.Min(692,SystemParameters.WorkArea.Height-18);
        MinWidth=810;MinHeight=490;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Rebuild();
    }
    public void Rebuild(){
        theme=Prefs.Theme;fps=Prefs.Fps;Background=UI.Bg;Foreground=UI.Fg;
        var layout=new Grid();Content=layout;
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(302)});
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        var rail=new Grid{Background=UI.Paint(UI.Z?"#082923":"#081C2C")};layout.Children.Add(rail);
        var art=UI.Art("vigilia");art.Opacity=.55;art.Width=470;art.Height=480;art.VerticalAlignment=VerticalAlignment.Center;art.HorizontalAlignment=HorizontalAlignment.Center;
        var crop=new Grid{ClipToBounds=true};crop.Children.Add(art);rail.Children.Add(crop);
        var gradient=new LinearGradientBrush();gradient.StartPoint=new Point(0,0);gradient.EndPoint=new Point(0,1);
        var fade=UI.Bg.Color;fade.A=0;
        gradient.GradientStops.Add(new GradientStop(UI.Bg.Color,0));gradient.GradientStops.Add(new GradientStop(fade,.45));gradient.GradientStops.Add(new GradientStop(UI.Bg.Color,1));
        rail.Children.Add(new Border{Background=gradient});
        var title=new StackPanel{Margin=new Thickness(27,27,24,0),VerticalAlignment=VerticalAlignment.Top};
        var word=UI.Text("Winjoshzeld",31);word.FontWeight=FontWeights.SemiBold;word.Foreground=UI.Fg;title.Children.Add(word);
        var sub=UI.Text(Prefs.Theme.ToUpperInvariant()+(App.BarRunning?"    ·    APP E BARRA":"    ·    SOMENTE NO APP"),11);sub.Foreground=UI.Accent;sub.Margin=new Thickness(2,7,0,0);title.Children.Add(sub);rail.Children.Add(title);
        var sigil=UI.Art("pulso");sigil.Width=124;sigil.Height=124;sigil.VerticalAlignment=VerticalAlignment.Center;rail.Children.Add(sigil);
        var links=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(24,0,24,22)};rail.Children.Add(links);
        Action<string,string,Action> link=delegate(string glyph,string text,Action click){
            var b=UI.Button("",click);var row=new StackPanel{Orientation=Orientation.Horizontal};
            System.Windows.Automation.AutomationProperties.SetName(b,text);
            var g=UI.Glyph(glyph,16);g.Foreground=UI.Accent;g.Margin=new Thickness(0,0,13,0);row.Children.Add(g);row.Children.Add(UI.Text(text,14));
            b.Content=row;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,3,0,0);b.Height=38;links.Children.Add(b);
        };
        link("\uE8E5","Abrir arquivos",delegate{App.OpenFolder(null);});
        link("\uE80F","Menu Iniciar",delegate{App.Menu(false);});
        link("\uE713","Controles rápidos",delegate{App.Popup(new Quick());});
        var main=new DockPanel();Grid.SetColumn(main,1);layout.Children.Add(main);
        var foot=new DockPanel{Margin=new Thickness(26,12,26,16)};DockPanel.SetDock(foot,Dock.Bottom);main.Children.Add(foot);
        apply=UI.Button("",delegate{
            if(OfferBar()){
                resident.IsChecked=true;
                replace.IsChecked=true;
            }
            Save();
        });
        apply.Padding=new Thickness(20,10,20,10);apply.Background=UI.Selection;apply.BorderBrush=UI.Accent;apply.FontWeight=FontWeights.SemiBold;
        DockPanel.SetDock(apply,Dock.Right);foot.Children.Add(apply);
        onlyApp=UI.Button("Só no app",Save);
        onlyApp.Margin=new Thickness(0,0,8,0);
        DockPanel.SetDock(onlyApp,Dock.Right);foot.Children.Add(onlyApp);
        var quit=UI.Button("Encerrar o app",App.Quit);quit.HorizontalAlignment=HorizontalAlignment.Left;foot.Children.Add(quit);
        options=new StackPanel{Margin=new Thickness(26,22,26,12)};
        main.Children.Add(new ScrollViewer{Content=options,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        Heading("Aparência",23);
        var cards=new UniformGrid{Columns=2,Rows=1,Margin=new Thickness(-4,0,-4,14)};
        z=Card("Zonai","Jade e ouro","#67FFD2","#0D3A31");s=Card("Sheikah","Ciano e âmbar","#55DEFF","#102D45");
        cards.Children.Add(z);cards.Children.Add(s);options.Children.Add(cards);Select();
        var limits=new DockPanel{Margin=new Thickness(0,0,0,8)};
        rates=new WrapPanel();DockPanel.SetDock(rates,Dock.Right);limits.Children.Add(rates);limits.Children.Add(UI.Text("Limite de quadros por segundo",14));options.Children.Add(limits);
        foreach(int n in new[]{30,60,75}){int rate=n;var b=UI.Button(n.ToString(),delegate{fps=rate;Rates();});b.Tag=n;b.Margin=new Thickness(4,0,0,0);rates.Children.Add(b);}Rates();
        motion=Choice("Animar o olho e as runas",Prefs.Motion);
        lift=Choice("Elevar ícones ao passar o mouse",Prefs.Lift);
        Heading("Barra e atalhos",17);
        resident=Choice("Usar a barra do Winjoshzeld",App.BarRunning);
        recover=Choice("Recuperar a barra se o processo for interrompido",Prefs.RecoverBar);
        recover.ToolTip="Um processo auxiliar reabre a barra nesta sessão. Use Encerrar o app para sair por completo.";
        recover.IsEnabled=resident.IsChecked==true;
        multi=Choice("Exibir em todos os monitores",Prefs.Multi);
        replace=Choice("Ocultar a barra do Windows enquanto o app estiver aberto",Prefs.Replace);
        desktopMenu=Choice("Menu temático no botão direito da área de trabalho",Prefs.DesktopMenuEnabled);
        desktopMenu.ToolTip="Com a barra ativa, clique em uma área vazia. Shift + botão direito abre o menu do Windows.";
        login=Choice("Iniciar com o Windows",Integration.Login);
        Hint("Ctrl + Alt + Espaço abre e fecha o Iniciar. Ctrl + Alt + E abre Arquivos.");
        Heading("Arquivos",17);
        newWindow=Choice("Abrir cada pasta em uma nova janela",Prefs.NewWindow);
        folders=Choice("Usar o Winjoshzeld para pastas e Win + E",Integration.Folders);
        Hint("O atalho funciona enquanto o app está aberto. Mantenha o EXE no mesmo local e desmarque antes de removê-lo.");
        resident.Unchecked+=delegate{replace.IsChecked=false;login.IsChecked=false;recover.IsEnabled=false;UpdateAction();};
        resident.Checked+=delegate{replace.IsChecked=true;recover.IsEnabled=true;UpdateAction();};
        replace.Checked+=delegate{resident.IsChecked=true;};login.Checked+=delegate{resident.IsChecked=true;};
        UpdateAction();
    }
    bool OfferBar(){return resident.IsChecked!=true&&!App.BarRunning;}
    void UpdateAction(){
        onlyApp.Visibility=OfferBar()?Visibility.Visible:Visibility.Collapsed;
        apply.Content=OfferBar()?"Ativar barra e aplicar":resident.IsChecked==true?"Aplicar à barra e ao app":"Desativar barra e salvar";
        apply.ToolTip=OfferBar()?"Mostra a barra do Winjoshzeld e oculta a do Windows enquanto o app estiver aberto.":null;
    }
    void Hint(string text){var t=UI.Text(text,12);t.Foreground=UI.Muted;t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,5,0,0);options.Children.Add(t);}
    void Heading(string name,double size){
        var t=UI.Text(name,size);t.FontWeight=FontWeights.SemiBold;t.Foreground=size>18?UI.Fg:UI.Gold;
        t.Margin=new Thickness(0,size>18?0:14,0,8);options.Children.Add(t);
    }
    CheckBox Choice(string text,bool value){
        var c=new CheckBox{Content=UI.Text(text,13),IsChecked=value,Margin=new Thickness(0,4,0,4),VerticalContentAlignment=VerticalAlignment.Center,Foreground=UI.Fg};
        System.Windows.Automation.AutomationProperties.SetName(c,text);
        c.Click+=delegate{
            if(!Prefs.Motion||!SystemParameters.ClientAreaAnimation)return;
            var knob=c.Template.FindName("knob",c) as FrameworkElement;
            if(knob==null)return;
            var move=new TranslateTransform();knob.RenderTransform=move;
            move.BeginAnimation(TranslateTransform.XProperty,UI.Timed(new System.Windows.Media.Animation.DoubleAnimation(
                c.IsChecked==true?-17:17,0,TimeSpan.FromMilliseconds(185)){
                EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut},
                FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop}));
        };
        options.Children.Add(c);return c;
    }
    Button Card(string name,string detail,string color,string bg){
        var b=UI.Button("",delegate{theme=name;Select();});b.Background=UI.Paint(bg);b.Margin=new Thickness(4,0,4,0);b.Height=75;
        System.Windows.Automation.AutomationProperties.SetName(b,name);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.BorderThickness=new Thickness(1.5);
        var panel=new DockPanel();var icon=new Art.Sequence(name+".pulso");
        panel.Children.Add(new Image{Source=icon.bitmap,Width=46,Height=46,Margin=new Thickness(0,0,12,0)});
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var t=UI.Text(name,17);t.FontWeight=FontWeights.SemiBold;t.Foreground=UI.Paint(color);copy.Children.Add(t);copy.Children.Add(UI.Text(detail,12));
        panel.Children.Add(copy);b.Content=panel;return b;
    }
    void Select(){z.BorderBrush=theme=="Zonai"?UI.Paint("#67FFD2"):UI.Line;s.BorderBrush=theme=="Sheikah"?UI.Paint("#55DEFF"):UI.Line;}
    void Rates(){foreach(Button b in rates.Children){b.BorderBrush=(int)b.Tag==fps?UI.Accent:Brushes.Transparent;b.Foreground=(int)b.Tag==fps?UI.Accent:UI.Muted;}}
    void Save(){
        try{
            if(App.Test)return;
            Integration.Set(login.IsChecked==true,folders.IsChecked==true);
            Prefs.Theme=theme;Prefs.Fps=fps;Prefs.Motion=motion.IsChecked==true;Prefs.Lift=lift.IsChecked==true;
            Prefs.DesktopMenuEnabled=desktopMenu.IsChecked==true;
            Prefs.RecoverBar=recover.IsChecked==true;
            Prefs.NewWindow=newWindow.IsChecked==true;Prefs.Multi=multi.IsChecked==true;Prefs.Replace=replace.IsChecked==true;Prefs.Resident=resident.IsChecked==true;
            App.Apply();
        }catch(Exception e){App.Report(e.Message);}
    }
 }
}
