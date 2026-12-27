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
                if(!(args.Length==1&&args[0]=="--remove"))Signature.Verify(Prefs.Exe);
                Integration.Executable=Machine.Target;
                if(Machine.Installed)Prefs.Read();
                var app=new Application();
                UI.Apply(true);
                return app.Run(new SetupWindow(args.Length==1&&args[0]=="--remove"));
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Winjoshzeld",MessageBoxButton.OK,MessageBoxImage.Warning);return 1;}
    }
    bool remove,update,visuals,folders,startup,done,busy,review,accepted,authorized,trust;
    StackPanel options;
    SetupWindow(bool uninstall){
        remove=uninstall;update=Machine.Installed;
        trust=update&&Signature.Managed;
        visuals=!update||Machine.Visuals;folders=!update||Integration.Folders;startup=Integration.Login||(!update&&Integration.PortableLogin);
        Title="Winjoshzeld   ·   "+(remove?"Desinstalação":"Instalação");
        Width=Math.Min(896,SystemParameters.WorkArea.Width-12);Height=Math.Min(684,SystemParameters.WorkArea.Height-16);
        ResizeMode=ResizeMode.CanMinimize;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UI.Chrome(this);Build();Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){e.Cancel=busy;};
    }
    static TextBlock Label(string text,double size,Brush color,bool bold=false){
        var t=UI.Text(text,size);t.Foreground=color;t.TextWrapping=TextWrapping.Wrap;
        if(bold)t.FontWeight=FontWeights.SemiBold;
        return t;
    }
    void Row(string title,string hint,bool value,Action<bool> changed){
        var b=new CheckBox{Content=Label(title,15,UI.Fg,true),IsChecked=value,Margin=new Thickness(0,12,0,3)};
        b.Checked+=delegate{changed(true);};b.Unchecked+=delegate{changed(false);};
        System.Windows.Automation.AutomationProperties.SetName(b,title);
        options.Children.Add(b);options.Children.Add(Label(hint,13,UI.Muted));
    }
    readonly Button[] themes=new Button[2];
    readonly TextBlock[] marks=new TextBlock[2];
    void SelectTheme(string theme){
        Prefs.Theme=theme;
        for(int i=0;i<2;i++){
            bool selected=(i==0)==UI.Z;
            marks[i].Text=selected?"✓":"○";
            themes[i].BorderBrush=selected?themes[i].Foreground:UI.Paint(i==0?"#39705F":"#345870");
            themes[i].Background=UI.Paint(i==0?(selected?"#165543":"#0A2A24"):(selected?"#114466":"#0A2134"));
            System.Windows.Automation.AutomationProperties.SetItemStatus(themes[i],selected?"Selecionado":"Disponível");
        }
    }
    void Build(){
        Background=UI.Bg;Foreground=UI.Fg;
        var root=new Grid();Content=root;
        var halves=new UniformGrid{Columns=2,Rows=1};root.Children.Add(halves);
        double height=Math.Max(158,Math.Min(224,Height*.35));
        for(int i=0;i<2;i++){
            bool jade=i==0;
            string theme=jade?"Zonai":"Sheikah";
            var dark=UI.Paint(jade?"#071F1C":"#071624");
            var accent=UI.Paint(jade?"#78FFCD":"#63E4FF");
            var gold=UI.Paint(jade?"#EDD087":"#FFAC53");
            var half=new Grid{ClipToBounds=true,Background=dark};halves.Children.Add(half);
            var top=new Grid{Height=height,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true,
                Background=UI.Paint(jade?"#104335":"#0B2B45")};half.Children.Add(top);
            var art=new Art("vigilia",theme){Width=517,Height=486,Opacity=.86,
                VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            var map=new Grid{Margin=new Thickness(-200,-260,-200,-260),RenderTransform=new TranslateTransform(jade?-42:42,-22)};
            map.Children.Add(art);top.Children.Add(map);
            Color fade=dark.Color;fade.A=0;
            var shadow=new LinearGradientBrush(fade,dark.Color,90);
            shadow.GradientStops.Add(new GradientStop(fade,.36));top.Children.Add(new Border{Background=shadow});
            var shade=new LinearGradientBrush(fade,dark.Color,new Point(jade?0:1,0),new Point(jade?1:0,0));
            shade.GradientStops.Add(new GradientStop(fade,.49));shade.GradientStops.Add(new GradientStop(dark.Color,.79));top.Children.Add(new Border{Background=shade});
            var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,RenderTransform=new TranslateTransform(jade?-42:42,0)};
            top.Children.Add(stack);
            var pulse=new Art("pulso",theme){Width=height*.56,Height=height*.56};
            var eye=new Border{Child=pulse,Background=Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Center};
            stack.Children.Add(eye);
            var button=UI.Button("",delegate{SelectTheme(theme);});
            themes[i]=button;
            if(!remove&&!done&&!review){
                eye.Cursor=System.Windows.Input.Cursors.Hand;
                eye.MouseLeftButtonDown+=delegate{SelectTheme(theme);UI.Press(button);};
            }
            button.Foreground=accent;button.Width=154;button.Height=38;button.Margin=new Thickness(0,10,0,0);
            button.Padding=new Thickness(0);button.IsEnabled=!remove&&!done&&!review;
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            marks[i]=Label("",15,accent,true);marks[i].Margin=new Thickness(0,0,8,0);row.Children.Add(marks[i]);
            row.Children.Add(Label(theme,17,accent,true));button.Content=row;
            System.Windows.Automation.AutomationProperties.SetName(button,theme);
            stack.Children.Add(button);
            var line=new LinearGradientBrush(gold.Color,accent.Color,new Point(jade?0:1,0),new Point(jade?1:0,0));
            top.Children.Add(new Border{Height=1,Background=line,VerticalAlignment=VerticalAlignment.Bottom});
            var footerLine=new Border{Height=1,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,77),Background=line,Opacity=.30};
            half.Children.Add(footerLine);
        }
        SelectTheme(Prefs.Theme);
        var head=new StackPanel{VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,height*.26,0,0),IsHitTestVisible=false};
        var word=Label("Winjoshzeld",Width<740?24:32,UI.Paint("#FFF3D5"),true);word.HorizontalAlignment=HorizontalAlignment.Center;head.Children.Add(word);
        var version=Label("WINDOWS 11    /    x64    ·    "+Machine.Version+"    ·    TESTE LOCAL",11,UI.Paint("#F0C67A"),true);
        version.HorizontalAlignment=HorizontalAlignment.Center;version.Margin=new Thickness(0,5,0,0);head.Children.Add(version);
        var prompt=Label(done?"◆":remove?"Desinstalação":review?"Revisar instalação":"Escolha seu tema",14,UI.Paint("#C1E2E0"),false);
        prompt.HorizontalAlignment=HorizontalAlignment.Center;prompt.Margin=new Thickness(0,16,0,0);head.Children.Add(prompt);
        root.Children.Add(head);
        root.Children.Add(new Border{Width=10,Height=10,Background=UI.Paint("#F7CE82"),HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,height-5,0,0),RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(45)});
        var main=new DockPanel{Margin=new Thickness(34,height+18,34,18)};root.Children.Add(main);
        var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);main.Children.Add(footer);
        var go=UI.Button(done?(remove?"Concluir":"Abrir Winjoshzeld"):(remove?"Desinstalar":!review?"Continuar":update?"Atualizar":"Instalar"),Proceed);
        go.Background=UI.Paint("#15435C");go.BorderBrush=UI.Paint("#63E4FF");go.Padding=new Thickness(34,10,34,10);go.Height=42;go.FontWeight=FontWeights.SemiBold;
        DockPanel.SetDock(go,Dock.Right);footer.Children.Add(go);
        if(review&&!done){
            var back=UI.Button("Voltar",delegate{review=false;accepted=authorized=false;Build();});
            back.Margin=new Thickness(10,0,10,0);DockPanel.SetDock(back,Dock.Right);footer.Children.Add(back);
        }
        if(!done||!remove){
            var cancel=UI.Button(done?"Fechar":"Cancelar",Close);cancel.Background=UI.Paint("#123930");cancel.IsCancel=true;cancel.HorizontalAlignment=HorizontalAlignment.Left;
            footer.Children.Add(cancel);
        }
        options=new StackPanel();
        main.Children.Add(new ScrollViewer{Content=options,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var title=Label(done?(remove?"Aplicativo removido":"Tudo pronto"):(remove?"Remover o Winjoshzeld?":update?"Atualize seu aplicativo":"Escolha seu tema"),26,UI.Fg,true);
        title.Margin=new Thickness(0,0,0,8);if(done||remove)options.Children.Add(title);
        if(done||remove){
            options.Children.Add(Label(done?(remove?"Os atalhos foram removidos. Seu perfil foi preservado.":"Abra o aplicativo pelo menu Iniciar. Você pode mudar o tema e a barra a qualquer momento."):
                "A instalação e os atalhos serão removidos. Suas preferências do aplicativo ficarão salvas. O Windows recuperará os valores anteriores que você não alterou desde a instalação.",15,UI.Muted));
            var note=Label(done?"Algumas alterações do Windows aparecem após sair e entrar na conta.":"Feche o Winjoshzeld antes de continuar.",14,UI.Gold);
            note.Margin=new Thickness(0,20,0,0);options.Children.Add(note);return;
        }
        if(review){
            options.Children.Add(Label(Signature.Release?"Josh   ·   Assinatura própria verificada":"Desenvolvimento   ·   Sem assinatura",19,UI.Gold,true));
            if(Signature.Release){
                options.Children.Add(Label("Certificado SHA-256   "+Signature.Fingerprint,12,UI.Muted));
                options.Children.Add(Label("Certificado autoassinado para testes locais. O Windows pode exibir alertas. Confira a impressão digital no relatório da compilação.",13,UI.Muted));
            }
            bool changes=visuals||folders||startup||update||Integration.Folders;
            Action refresh=delegate{go.IsEnabled=accepted&&(!changes||authorized);};
            Row("Eu aceito os termos de uso","Este é um projeto independente de fã. O app instala arquivos e um atalho nesta conta. Ao encerrar o app, a barra original volta. Ao desinstalar, o perfil é mantido.",accepted,x=>{accepted=x;refresh();});
            if(changes)Row("Autorizo os ajustes selecionados nesta conta",
                "Tema "+Prefs.Theme+"   ·   Visual do Windows "+(visuals?"ativo":"desligado")+"   ·   Pastas e Win + E "+(folders?"ativos":"desligados")+"   ·   Iniciar com o Windows "+(startup?"sim":"não")+".",
                authorized,x=>{authorized=x;refresh();});
            if(Signature.Release)Row("Confiar no certificado de Josh nesta conta (opcional)",
                "Adiciona a chave pública a Pessoas Confiáveis do usuário. Outros arquivos assinados por essa chave podem ser reconhecidos. Não remove o SmartScreen. A desinstalação desfaz esta inclusão.",
                trust,x=>trust=x);
            refresh();return;
        }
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
        if(!remove&&!review){review=true;Build();return;}
        if(!remove&&(!accepted||((visuals||folders||startup||update||Integration.Folders)&&!authorized)))return;
        bool first;
        using(var guard=new Mutex(true,@"Local\"+App.id,out first)){
            if(!first){App.Report("Use “Encerrar o app” no Winjoshzeld e tente de novo. Suas janelas não foram fechadas.");return;}
            busy=true;IsEnabled=false;
            try{
                Machine.Change(remove,visuals,folders,startup,trust);
                done=true;Build();
            }catch(Exception e){App.Report(e.Message);}
            finally{busy=false;IsEnabled=true;}
        }
    }
 }
}
