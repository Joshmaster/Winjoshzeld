using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Winjoshzeld {
 internal sealed class SetupWindow:Window {
    static bool AtTarget {get{return String.Equals(Prefs.Exe,Machine.Target,StringComparison.OrdinalIgnoreCase);}}
    public static bool Handles(string[] args){
#if SETUP
        return !AtTarget || (args.Length==1&&args[0]=="--uninstall");
#else
        return false;
#endif
    }
    public static int Run(string[] args){
        try{
            if(AtTarget){
                var temp=Path.Combine(Path.GetTempPath(),"Winjoshzeld-"+Guid.NewGuid().ToString("N")+".exe");
                File.Copy(Prefs.Exe,temp);Process.Start(temp,"--remove");return 0;
            }
            bool first;
            using(var guard=new Mutex(true,@"Local\"+App.id+".Setup",out first)){
                if(!first)throw new Exception("A instalação já está aberta.");
                Machine.Check();
                Integration.Executable=Machine.Target;
                if(Machine.Installed)Prefs.Read();
                var app=new Application();
                UI.Apply();
                return app.Run(new SetupWindow(args.Length==1&&args[0]=="--remove"));
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Winjoshzeld",MessageBoxButton.OK,MessageBoxImage.Warning);return 1;}
    }
    bool remove,update,visuals,folders,startup,done,busy;
    StackPanel options;
    SetupWindow(bool uninstall){
        remove=uninstall;update=Machine.Installed;
        visuals=!update||Machine.Visuals;folders=!update||Integration.Folders;startup=Integration.Login;
        Title="Winjoshzeld   ·   "+(remove?"Desinstalação":"Instalação");
        Width=Math.Min(868,SystemParameters.WorkArea.Width-12);Height=Math.Min(602,SystemParameters.WorkArea.Height-16);
        ResizeMode=ResizeMode.CanMinimize;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UI.Chrome(this);Build();Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){e.Cancel=busy;};
    }
    static TextBlock Label(string text,double size,Brush color,bool bold=false){
        var t=UI.Text(text,size);t.Foreground=color;t.TextWrapping=TextWrapping.Wrap;
        if(bold)t.FontWeight=FontWeights.SemiBold;
        return t;
    }
    void Row(string title,string hint,bool value,Action<bool> changed){
        var b=new CheckBox{Content=Label(title,15,UI.Fg,true),IsChecked=value,Margin=new Thickness(0,15,0,3)};
        b.Checked+=delegate{changed(true);};b.Unchecked+=delegate{changed(false);};
        System.Windows.Automation.AutomationProperties.SetName(b,title);
        options.Children.Add(b);options.Children.Add(Label(hint,13,UI.Muted));
    }
    void Build(){
        Background=UI.Bg;Foreground=UI.Fg;
        var root=new Grid();Content=root;
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0.36,GridUnitType.Star)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0.64,GridUnitType.Star)});
        var rail=new Grid{ClipToBounds=true,Background=UI.Surface};root.Children.Add(rail);
        var art=UI.Art("vigilia");art.Width=550;art.Height=530;art.Opacity=.72;
        art.VerticalAlignment=VerticalAlignment.Center;art.HorizontalAlignment=HorizontalAlignment.Center;
        rail.Children.Add(art);
        Color fade=UI.Bg.Color;fade.A=0;
        var grad=new LinearGradientBrush(UI.Bg.Color,UI.Bg.Color,90);
        grad.GradientStops.Add(new GradientStop(fade,.52));rail.Children.Add(new Border{Background=grad});
        var pulse=UI.Art("pulso");pulse.Width=144;pulse.Height=144;rail.Children.Add(pulse);
        var header=new StackPanel{Margin=new Thickness(28,32,14,0),VerticalAlignment=VerticalAlignment.Top};
        header.Children.Add(Label("Winjoshzeld",32,UI.Fg,true));
        header.Children.Add(Label("WINDOWS 11    /    x64    ·    "+Machine.Version,11,UI.Gold,true));rail.Children.Add(header);
        var lower=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(28,0,20,32)};
        lower.Children.Add(Label(Prefs.Theme,25,UI.Accent,true));
        lower.Children.Add(Label(UI.Z?"Jade e ouro":"Ciano e âmbar",14,UI.Muted));
        rail.Children.Add(lower);
        var main=new DockPanel{Margin=new Thickness(32,26,32,23)};root.Children.Add(main);Grid.SetColumn(main,1);
        var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);main.Children.Add(footer);
        var go=UI.Button(done?(remove?"Concluir":"Abrir Winjoshzeld"):(remove?"Desinstalar":update?"Atualizar":"Instalar"),Proceed);
        go.Background=UI.Selection;go.BorderBrush=UI.Accent;go.Padding=new Thickness(28,10,28,10);go.FontWeight=FontWeights.SemiBold;
        DockPanel.SetDock(go,Dock.Right);footer.Children.Add(go);
        if(!done||!remove){
            var cancel=UI.Button(done?"Fechar":"Cancelar",Close);cancel.IsCancel=true;cancel.HorizontalAlignment=HorizontalAlignment.Left;
            footer.Children.Add(cancel);
        }
        options=new StackPanel();
        main.Children.Add(new ScrollViewer{Content=options,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var title=Label(done?(remove?"Aplicativo removido":"Tudo pronto"):(remove?"Remover o Winjoshzeld?":update?"Atualize seu aplicativo":"Escolha seu tema"),26,UI.Fg,true);
        title.Margin=new Thickness(0,0,0,8);options.Children.Add(title);
        if(done||remove){
            options.Children.Add(Label(done?(remove?"Os atalhos foram removidos. Seu perfil foi preservado.":"Abra o aplicativo pelo menu Iniciar. Você pode mudar o tema e a barra a qualquer momento."):
                "A instalação e os atalhos serão removidos. Suas preferências do aplicativo ficarão salvas. O Windows recuperará os valores anteriores que você não alterou desde a instalação.",15,UI.Muted));
            var note=Label(done?"Algumas alterações do Windows aparecem após sair e entrar na conta.":"Feche o Winjoshzeld antes de continuar.",14,UI.Gold);
            note.Margin=new Thickness(0,20,0,0);options.Children.Add(note);return;
        }
        var cards=new UniformGrid{Columns=2,Rows=1,Margin=new Thickness(-4,6,-4,16)};
        foreach(string theme in new[]{"Zonai","Sheikah"}){
            bool active=Prefs.Theme==theme;
            var card=UI.Button(theme,delegate{Prefs.Theme=theme;UI.Apply();Build();UI.Reframe(this);});
            card.Foreground=UI.Paint(theme=="Zonai"?"#76FFE1":"#76E7FF");
            card.Background=UI.Paint(theme=="Zonai"?"#0D3A31":"#102D45");
            card.BorderBrush=active?card.Foreground:UI.Line;card.FontSize=16;card.Height=49;
            card.FontWeight=FontWeights.SemiBold;card.Margin=new Thickness(4,0,4,0);cards.Children.Add(card);
        }
        options.Children.Add(cards);
        options.Children.Add(Label(update?"Suas preferências de animação, barra e navegação serão mantidas.":"Até 75 FPS  ·  Runas animadas  ·  Pastas na mesma janela",13,UI.Gold,true));
        var bar=Label(update?"Revise as integrações desta conta.":"A barra temática aparece em todos os monitores e oculta a do Windows enquanto o app está aberto. Inclui o menu do botão direito na área de trabalho.",13,UI.Muted);
        bar.Margin=new Thickness(0,6,0,0);options.Children.Add(bar);
        Row("Aplicar o visual do Windows","Modo escuro, transparência, barra centralizada sem widgets ou Visão de Tarefas, extensões e arquivos ocultos visíveis. Arquivos protegidos continuam ocultos.",visuals,x=>visuals=x);
        var details=UI.Button("Ver todos os ajustes",delegate{
            MessageBox.Show(this,"• Sistema e apps escuros, transparência ligada e títulos sem cor de destaque.\n\n• Barra centralizada, ícones agrupados, pesquisa como ícone, widgets e Visão de Tarefas ocultos. Animações, miniaturas e Aero Peek ativos. Atalho no canto para mostrar a área de trabalho desativado.\n\n• Extensões, arquivos ocultos e barra de status visíveis. Arquivos protegidos e caixas de seleção ocultos.\n\nA remoção recupera os valores anteriores que você não alterou. As preferências de acessibilidade e a taxa de atualização do monitor são preservadas.","Preferências do Windows",MessageBoxButton.OK,MessageBoxImage.Information);
        });
        details.HorizontalAlignment=HorizontalAlignment.Left;details.Foreground=UI.Accent;
        details.Margin=new Thickness(0,6,0,0);options.Children.Add(details);
        Row("Abrir pastas e Win + E no Winjoshzeld","Você pode restaurar a associação nas configurações do app.",folders,x=>folders=x);
        Row("Iniciar com o Windows","Abrir a barra ao entrar nesta conta.",startup,x=>startup=x);
        var info=Label("Instalação offline para esta conta  ·  Sem administrador",12,UI.Accent);
        info.Margin=new Thickness(0,19,0,0);options.Children.Add(info);
    }
    void Proceed(){
        if(done){
            try{if(!remove)Process.Start(Machine.Target,"--settings");Close();}
            catch(Exception e){App.Report(e.Message);}
            return;
        }
        bool first;
        using(var guard=new Mutex(true,@"Local\"+App.id,out first)){
            if(!first){App.Report("Use “Encerrar o app” no Winjoshzeld e tente de novo. Suas janelas não foram fechadas.");return;}
            busy=true;IsEnabled=false;
            try{
                Machine.Change(remove,visuals,folders,startup);
                done=true;Build();
            }catch(Exception e){App.Report(e.Message);}
            finally{busy=false;IsEnabled=true;}
        }
    }
 }
}
