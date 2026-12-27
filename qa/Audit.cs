using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
namespace Winjoshzeld {
internal static partial class Audit {
 public static readonly string Root=Path.Combine(Path.GetTempPath(),"wj-case-"+Guid.NewGuid().ToString("N"));
 public static readonly System.Windows.Forms.Screen Display=SelectDisplay();
 static System.Windows.Forms.Screen SelectDisplay(){
    string requested=Environment.GetEnvironmentVariable("WJ_SCREEN");
    if(!String.IsNullOrWhiteSpace(requested)){
        var exact=System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s=>String.Equals(s.DeviceName,requested,StringComparison.OrdinalIgnoreCase));
        if(exact==null)throw new InvalidOperationException("Monitor de teste ausente: "+requested);
        return exact;
    }
    return System.Windows.Forms.Screen.AllScreens.OrderBy(s=>(long)s.Bounds.Width*s.Bounds.Height).First();
 }
 static void Locate(Window w){
    typeof(App).GetMethod("Place",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{w,0});
 }
 static void Fits(Window w){
    if(w==null)throw new Exception("janela não foi aberta no monitor "+Display.DeviceName);
    Wait(260);
    var rect=Display.WorkingArea;double scale=TaskDock.Scale;
    Check(w.Left*scale>=rect.Left-1&&w.Top*scale>=rect.Top-1&&(w.Left+w.ActualWidth)*scale<=rect.Right+1&&
        (w.Top+w.ActualHeight)*scale<=rect.Bottom+1,w.GetType().Name+" dentro da área útil "+w.Left+","+w.Top+" "+w.ActualWidth+"x"+w.ActualHeight);
 }
 static Launcher OpenLauncher(bool search=false){
    var old=WindowOf<Launcher>();
    if(old!=null){old.Close();Wait(80);}
    App.Menu(search,Display);Wait(250);
    var opened=WindowOf<Launcher>();
    if(opened==null)throw new Exception("Iniciar não abriu no monitor "+Display.DeviceName);
    return opened;
 }
 static int errors,checks;
 static string last;
 public static bool Cmd(string s){last=s;return true;}
 public static void Set(bool a,bool b){last=a+"/"+b;}
 public static void Exit(){last="exit";}
 public class Audio {
    public static float level=.32f;public static bool mute;
    public void GetMasterVolumeLevelScalar(out float l){l=level;}
    public void GetMute(out bool m){m=mute;}
    public void SetMute(bool m,ref Guid g){mute=m;}
    public void SetMasterVolumeLevelScalar(float l,ref Guid g){level=l;}
 }
 public static class Clip {
    static DataObject data=new DataObject();
    public static bool ContainsFileDropList(){return data.ContainsFileDropList();}
    public static System.Collections.Specialized.StringCollection GetFileDropList(){return data.GetFileDropList();}
    public static void Clear(){data=new DataObject();}
    public static void SetText(string s){last=s;}
    public static void SetDataObject(DataObject d,bool persist){data=d;}
    public static object GetData(string s){return data.GetData(s);}
 }
 static int deleteFlags;
 static ManualResetEventSlim transferGate;
 public static ManualResetEventSlim ZipGate=new ManualResetEventSlim(true);
 public static int Transfer(uint action,string[] paths,string target,ushort flags){
    var gate=transferGate;
    if(gate!=null&&!gate.Wait(2500))throw new TimeoutException("operação não liberada");
    foreach(var src in paths){
        foreach(var path in new[]{src,target})if(!Path.GetFullPath(path).StartsWith(Root+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("fora do teste");
        var dst=Path.Combine(target,Path.GetFileName(src));
        if(action==2)File.Copy(src,dst);
        else if(action==1)File.Move(src,dst);
        else if(action==3){
            deleteFlags=flags;
            var removed=Path.Combine(Root,Guid.NewGuid().ToString());
            if(Directory.Exists(src))Directory.Move(src,removed);else File.Move(src,removed);
        }
        else throw new Exception("operação");
    }return 0;
 }
 static void Check(bool ok,string label){checks++;if(!ok)errors++;Console.WriteLine((ok?"OK ":"FAIL ")+label);}
 static void Group(string label,Action run){
    Console.WriteLine("== "+label);
    try{run();}catch(Exception ex){Check(false,label+" "+ex.GetBaseException());}
    foreach(Window w in Application.Current.Windows.Cast<Window>().ToArray())if(w.IsVisible)w.Close();
    Wait(50);
 }
 static void Wait(int ms=24){
    var loop=new DispatcherFrame();
    var t=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(ms)};
    t.Tick+=delegate{t.Stop();loop.Continue=false;}; t.Start(); Dispatcher.PushFrame(loop);
 }
 static T Field<T>(object o,string name){return (T)o.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o);}
 static void Call(object o,string name,params object[] args){o.GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,args);}
 static IEnumerable<T> All<T>(DependencyObject root) where T:DependencyObject{
    if(root is T)yield return (T)root;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        foreach(var v in All<T>(VisualTreeHelper.GetChild(root,i)))yield return v;
 }
 static T WindowOf<T>() where T:Window{return Application.Current.Windows.OfType<T>().FirstOrDefault(w=>w.IsVisible);}
 static string Label(Button b){return b.Content as string??String.Join(" ",All<TextBlock>(b).Select(t=>t.Text));}
 static Button Find(Window w,string name){
    var b=All<Button>(w).FirstOrDefault(x=>x.IsVisible&&(Label(x)==name||AutomationProperties.GetName(x)==name||Label(x).EndsWith(" "+name)));
    if(b==null)throw new Exception("botão ausente "+name);return b;
 }
 static void Click(Button b){if(!b.IsEnabled)throw new Exception("desativado "+Label(b));b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait();}
 static void Click(Window w,string name){Click(Find(w,name));}
 static void Menu(MenuItem m){m.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Wait();}
 static void Panel(){
    App.Settings();Wait();var w=WindowOf<Dashboard>();Fits(w);
    var card=Find(w,Prefs.Theme);
    var wave=(Border)card.Template.FindName("wave",card);
    bool motion=Prefs.Motion;
    Prefs.Motion=false;UI.Press(card);Check(wave.Background==null,"sem efeito com animações desligadas");
    Prefs.Motion=motion;
    if(motion&&SystemParameters.ClientAreaAnimation){
        UI.Press(card);Wait(40);Check(wave.Background!=null,"brilho do clique");
        UI.Press(card);Wait(400);Check(wave.Background==null,"cliques seguidos sem brilho residual");
    }
    foreach(int rate in new[]{30,60,75}){
        Prefs.Fps=rate;
        var timeline=UI.Timed(new System.Windows.Media.Animation.DoubleAnimation());
        Check(System.Windows.Media.Animation.Timeline.GetDesiredFrameRate(timeline)==rate,"limite do movimento "+rate);
    }
    foreach(string s in new[]{"Zonai","Sheikah",Prefs.Theme}){Click(w,s);Check(Field<string>(w,"theme")==s,"tema "+s);}
    foreach(int i in new[]{30,60,75}){Click(w,i.ToString());Check(Field<int>(w,"fps")==i,"fps "+i);}
    var opts=Field<StackPanel>(w,"options");
    var scroller=All<ScrollViewer>(w).First(s=>s.Content==opts);
    scroller.ScrollToBottom();Wait(120);
    var lastBox=Field<CheckBox>(w,"folders");
    var point=lastBox.TranslatePoint(new Point(5,lastBox.ActualHeight*.5),scroller);
    Check(point.Y>0&&point.Y<scroller.ActualHeight,"última opção alcançável no painel");
    scroller.ScrollToTop();Wait(60);
    foreach(var c in All<CheckBox>(w).ToArray()){
        bool? state=c.IsChecked;c.IsChecked=!state;Check(c.IsChecked!=state,((TextBlock)c.Content).Text);c.IsChecked=state;
    }
    Click(w,"Abrir arquivos");Check(WindowOf<Files>()!=null,"atalho arquivos");WindowOf<Files>().Close();
    Click(w,"Menu Iniciar");Check(WindowOf<Launcher>()!=null,"atalho iniciar");
    var surface=(FrameworkElement)WindowOf<Launcher>().Content;
    if(motion&&SystemParameters.ClientAreaAnimation){
        var group=surface.RenderTransform as TransformGroup;
        Check(group!=null&&group.Children.OfType<TranslateTransform>().Any(),"entrada do Iniciar");
        Wait(310);
        Check(surface.RenderTransform.Value.IsIdentity&&surface.Opacity==1,"Iniciar na posição final");
    }
    WindowOf<Launcher>().Close();
    Click(w,"Controles rápidos");Check(WindowOf<Quick>()!=null,"atalho painel");WindowOf<Quick>().Close();
    Field<CheckBox>(w,"resident").IsChecked=false;Wait();
    Click(w,"Só no app");Check(!Prefs.Resident&&!Prefs.Replace,"só app");
    Click(w,"Ativar barra e aplicar");Check(Prefs.Resident&&Prefs.Replace,"ativar");
    Field<CheckBox>(w,"login").IsChecked=true;Field<CheckBox>(w,"folders").IsChecked=true;
    Click(w,"Aplicar à barra e ao app");Check(last=="True/True","integração simulada");
    Click(w,"Encerrar o app");Check(last=="exit","encerrar");
    Prefs.Replace=Prefs.Resident=false;Prefs.Multi=Prefs.Motion=Prefs.Lift=Prefs.NewWindow=true;
 }
 static void Start(){
    var w=OpenLauncher();Fits(w);
    for(int i=0;i<80&&(bool)typeof(Launcher).GetField("pending",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);i++)Wait(100);
    var fps=Art.Frames;var skipped=Art.Skipped;
    var sample=System.Diagnostics.Stopwatch.StartNew();Wait(1600);sample.Stop();
    Console.WriteLine("ANIMATION "+Prefs.Theme+" updates/s="+((Art.Frames-fps)/sample.Elapsed.TotalSeconds).ToString("0.0")+" lock skips="+(Art.Skipped-skipped));
    Click(w,"Ordem alfabética");Click(w,"Por categoria");Check(true,"modos");
    var cats=All<Button>(w).Where(b=>Label(b).EndsWith("  ›")).Select(Label).ToArray();
    foreach(var name in cats){Click(w,name);Click(w,"Voltar");Check(true,name);}
    Check(cats.Length>0,"categorias");
    var q=Field<TextBox>(w,"search");q.Text="zxxyywwzz";Wait();Check(All<TextBlock>(w).Any(t=>t.Text.Contains("Nenhum aplicativo")),"busca vazia");
    Click(w,"Limpar");Check(q.Text=="","limpar");
    q.Text="arquivos";Wait();
    for(int i=0;i<2;i++){
        var b=All<Button>(w).First(x=>x.ToolTip as string=="Arquivos");var m=(MenuItem)b.ContextMenu.Items[0];string head=m.Header.ToString();Menu(m);
        Check(File.Exists(Path.Combine(Root,"fixados.txt")),head);
    }
    Click(w,"Limpar");
    var mode=All<Button>(w).FirstOrDefault(b=>Label(b)=="Ordem alfabética"||Label(b)=="Por categoria");
    if(mode==null)throw new Exception("alternância de ordem ausente após fixar");
    if(Label(mode)=="Ordem alfabética")Click(mode);
    Check(All<Button>(w).Any(b=>Label(b)=="Por categoria"),"ordem alfabética após fixar");
    var external=All<Button>(w).First(b=>b.ToolTip is string && (string)b.ToolTip!="Arquivos");
    last=null;Click(external);Check(last=="launch","abrir aplicativo simulado");
    w=OpenLauncher();
    Click(w,"Energia");Click(w,"Voltar");
    foreach(string op in new[]{"Bloquear","Suspender","Desligar","Reiniciar"}){
        Click(w,"Energia");Click(w,op);Click(w,"Cancelar");Check(w.IsVisible,"cancelar "+op);
        Click(w,"Energia");Click(w,op);last=null;Click(w,op);
        Check(!w.IsVisible && last==(op=="Desligar"?"/s /t 0":op=="Reiniciar"?"/r /t 0":op),"simulação "+op);
        w=OpenLauncher();
    }
    Click(w,"Configurações");Check(WindowOf<Dashboard>()!=null,"configurações");WindowOf<Dashboard>().Close();
    w=OpenLauncher();Click(w,"Arquivos");Check(WindowOf<Files>()!=null,"arquivos");
 }
 static void Panels(){
    App.Popup(new CalendarPanel());var cal=WindowOf<CalendarPanel>();Fits(cal);
    foreach(var label in new[]{"›","‹"}){
        Click(cal,label);
        string expected=DateTime.Today.AddMonths(label=="›"?1:0).ToString("MMMM yyyy",new System.Globalization.CultureInfo("pt-BR"));
        Check(All<TextBlock>(cal).Any(t=>t.Text==expected),expected);
    }
    Click(cal,"✕");Check(!cal.IsVisible,"fechar calendário");
    var w=new Quick();App.Popup(w);Fits(w);
    foreach(var name in new[]{"Rede","Tela","Bluetooth","Saída de áudio"}){last=null;Click(w,name);Check(last!=null&&last.StartsWith("ms-settings:"),name+" "+last);}
    var mute=All<Button>(w).First(b=>b.ToolTip as string=="Ativar ou silenciar o som");
    Click(mute);Check(Audio.mute,"mudo");Click(mute);Check(!Audio.mute,"som");
    var slider=All<Slider>(w).Single();slider.Value=56;Check(Math.Abs(Audio.level-.56)<.01,"volume");
    Audio.level=.25f;Audio.mute=true;Wait(750);
    Check(Math.Abs(slider.Value-25)<.1,"sincronizar volume externo");Click(mute);Check(!Audio.mute,"sincronizar mudo externo");
    Audio.mute=false;
    Click(w,"Configurações do Winjoshzeld");Check(WindowOf<Dashboard>()!=null,"atalho configurações");
    w=new Quick();App.Popup(w);Wait();Click(w,"✕");Check(!w.IsVisible,"fechar controles");
 }

 static void Ready(Files w){
    for(int i=0;i<160&&(Field<bool>(w,"loading")||Field<bool>(w,"busy"));i++)Wait(25);
    if(Field<bool>(w,"loading")||Field<bool>(w,"busy"))throw new Exception("tempo excedido");
    Wait();
 }
 static void Select(ListBox list,string name){
    list.UnselectAll();
    list.SelectedItem=list.Items.Cast<object>().First(o=>o.GetType().GetProperty("Name").GetValue(o,null).ToString()==name);Wait();
 }
 // Route a WPF key on this thread only. Never send Delete to the foreground application.
 [DllImport("user32.dll")]static extern bool GetKeyboardState(byte[] state);
 [DllImport("user32.dll")]static extern bool SetKeyboardState(byte[] state);
 static void PressKey(Files w,Key key,ModifierKeys mods){
    byte[] saved=new byte[256],keys=new byte[256];
    if(!GetKeyboardState(saved))throw new Exception("estado do teclado");
    if(mods==ModifierKeys.Shift)keys[16]=keys[160]=128;
    if(mods==ModifierKeys.Control)keys[17]=keys[162]=128;
    try{
        if(!SetKeyboardState(keys)||Keyboard.Modifiers!=mods)throw new Exception("modificador");
        w.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(w),0,key){
            RoutedEvent=Keyboard.PreviewKeyDownEvent
        });
    }finally{SetKeyboardState(saved);}
    Ready(w);
 }
 static void DeleteTests(){
    var dir=Directory.CreateDirectory(Path.Combine(Root,"delete-"+Prefs.Theme)).FullName;
    var folder=Directory.CreateDirectory(Path.Combine(dir,"Pasta teste")).FullName;
    var path=Path.Combine(dir,"texto.txt");
    File.WriteAllText(Path.Combine(folder,"teste.txt"),"audit");
    File.WriteAllText(path,"audit");
    var w=new Files(dir);UI.Chrome(w);Locate(w);w.Show();w.Activate();Ready(w);
    var list=Field<ListBox>(w,"list");
    var filter=Field<TextBox>(w,"filter");
    Select(list,"Pasta teste");filter.Focus();deleteFlags=0;
    PressKey(w,Key.Delete,ModifierKeys.None);PressKey(w,Key.Delete,ModifierKeys.Shift);
    Check(deleteFlags==0&&Directory.Exists(folder),"Delete e Shift+Delete protegidos no filtro");
    Call(w,"EditAddress");
    PressKey(w,Key.Delete,ModifierKeys.Shift);
    Check(deleteFlags==0&&Directory.Exists(folder),"Shift+Delete protegido no endereço");
    list.Focus();Select(list,"Pasta teste");
    PressKey(w,Key.Delete,ModifierKeys.Control);
    Check(deleteFlags==0&&Directory.Exists(folder),"Ctrl+Delete ignorado");
    PressKey(w,Key.Delete,ModifierKeys.Shift);
    Check(deleteFlags==0x4000&&!Directory.Exists(folder)&&File.Exists(path),"Shift+Delete de pasta com aviso");
    Directory.CreateDirectory(folder);Call(w,"Reload");Ready(w);
    Field<Button>(w,"detailsButton").Focus();
    PressKey(w,Key.A,ModifierKeys.Control);
    Check(list.SelectedItems.Count==2&&list.IsKeyboardFocusWithin,"Ctrl+A devolve foco à lista");
    deleteFlags=0;PressKey(w,Key.Delete,ModifierKeys.None);
    Check(deleteFlags==0x4040&&list.Items.Count==0&&!File.Exists(path)&&!Directory.Exists(folder),"Delete de arquivo e pasta para Lixeira");
    deleteFlags=0;PressKey(w,Key.Delete,ModifierKeys.Shift);
    Check(deleteFlags==0,"exclusão ignorada sem seleção");
    w.Close();
 }
 static void RefreshTests(){
    var dir=Directory.CreateDirectory(Path.Combine(Root,"refresh-"+Prefs.Theme)).FullName;
    for(int i=0;i<300;i++)File.WriteAllText(Path.Combine(dir,"item-"+i.ToString("000")+".txt"),"audit");
    var w=new Files(dir);UI.Chrome(w);Locate(w);w.Show();w.Activate();Ready(w);Fits(w);
    var list=Field<ListBox>(w,"list");var scroll=All<ScrollViewer>(list).First();
    var address=Field<TextBox>(w,"address");
    scroll.ScrollToVerticalOffset(145);Wait(110);
    double y=scroll.VerticalOffset;
    Check(y>100,"rolagem inicial");
    Call(w,"EditAddress");address.Text="caminho em edição";
    File.WriteAllText(Path.Combine(dir,"z.txt"),"novo");
    for(int i=0;i<40&&list.Items.Count!=301;i++)Wait(70);
    Ready(w);
    Check(list.Items.Count==301,"alteração externa detectada");
    Check(address.IsVisible&&address.Text=="caminho em edição"&&address.IsKeyboardFocusWithin,"endereço preservado durante atualização");
    Check(Math.Abs(scroll.VerticalOffset-y)<1,"posição da lista após atualização externa "+scroll.VerticalOffset);
    Call(w,"EndEdit");list.Focus();
    scroll.ScrollToVerticalOffset(145);Wait(110);
    Select(list,"item-150.txt");
    PressKey(w,Key.F5,ModifierKeys.None);Wait(110);
    Check(list.SelectedItems.Count==1&&Field<TextBlock>(w,"heading").Text=="item-150.txt","F5 preserva seleção");
    Check(Math.Abs(scroll.VerticalOffset-y)<1,"F5 preserva rolagem "+scroll.VerticalOffset);
    list.UnselectAll();list.SelectAll();
    var clock=System.Diagnostics.Stopwatch.StartNew();Call(w,"Filter");clock.Stop();
    Console.WriteLine("REFRESH 301 itens selecionados ms="+clock.ElapsedMilliseconds);
    Check(list.SelectedItems.Count==301,"seleção completa após atualizar");
    File.WriteAllText(Path.Combine(dir,"nao-selecionar.txt"),"audit");
    for(int i=0;i<40&&list.Items.Count!=302;i++)Wait(70);
    Ready(w);
    var arrival=list.Items.Cast<object>().Single(o=>o.GetType().GetProperty("Name").GetValue(o,null).ToString()=="nao-selecionar.txt");
    Check(list.Items.Count==302&&list.SelectedItems.Count==301&&!list.SelectedItems.Contains(arrival),"novos arquivos fora da seleção");
    list.UnselectAll();
    list.Focus();
    PressKey(w,Key.F,ModifierKeys.Control);
    var filter=Field<TextBox>(w,"filter");
    Check(filter.IsKeyboardFocusWithin,"Ctrl+F foca o filtro");
    filter.Text="pesquisa";File.WriteAllText(Path.Combine(dir,"PESQUISA ação.txt"),"audit");
    for(int i=0;i<40&&list.Items.Count!=1;i++)Wait(70);
    Ready(w);
    Check(filter.IsKeyboardFocusWithin&&filter.Text=="pesquisa"&&list.Items.Count==1,"filtro preservado e aplicado a arquivo novo");
    filter.Clear();list.Focus();
    PressKey(w,Key.L,ModifierKeys.Control);
    Check(address.IsKeyboardFocusWithin&&address.SelectedText==dir,"Ctrl+L seleciona endereço completo");
    Call(w,"EndEdit");list.Focus();
    var one=Directory.CreateDirectory(Path.Combine(dir,"um")).FullName;
    var two=Directory.CreateDirectory(Path.Combine(dir,"dois")).FullName;
    w.OpenHere(one);w.OpenHere(two);Ready(w);
    Check(Field<string>(w,"current")==two,"duas navegações seguidas");
    Call(w,"History",-1);Ready(w);
    Check(Field<string>(w,"current")==dir,"histórico após navegação concorrente");
    w.Width=810;w.Height=450;Wait(120);Fits(w);
    PressKey(w,Key.H,ModifierKeys.Control);
    Check(!Field<bool>(w,"hidden"),"Ctrl+H oculta");
    PressKey(w,Key.H,ModifierKeys.Control);
    Check(Field<bool>(w,"hidden"),"Ctrl+H mostra");
    var lastPlace=Field<Dictionary<string,Button>>(w,"places").Values.Last();
    lastPlace.BringIntoView();Wait(100);
    var pos=lastPlace.TranslatePoint(new Point(5,lastPlace.ActualHeight*.5),w);
    Check(pos.Y>0&&pos.Y<w.ActualHeight&&lastPlace.IsVisible,"última unidade alcançável por rolagem");
    foreach(var label in new[]{"+ Pasta","Detalhes","✓ Ocultos","Excluir"}){
        var b=Find(w,label);
        var p=b.TranslatePoint(new Point(b.ActualWidth,b.ActualHeight),w);
        Check(b.ActualWidth>0&&p.X<=w.ActualWidth&&p.Y<=w.ActualHeight,"janela mínima "+label);
    }
 }
 static void FileTests(){
    var dir=Directory.CreateDirectory(Path.Combine(Root,Prefs.Theme)).FullName;
    string src=Path.Combine(dir,"a.txt"),dst=Path.Combine(dir,"Destino"),hidden=Path.Combine(dir,"oculto");
    File.WriteAllText(src,"audit");File.WriteAllText(hidden,"x");File.SetAttributes(hidden,FileAttributes.Hidden);
    var w=new Files(dir);UI.Chrome(w);Locate(w);w.Show();Ready(w);var list=Field<ListBox>(w,"list");
    var filter=Field<TextBox>(w,"filter");
    Check(!Find(w,"Excluir").IsEnabled&&!Find(w,"Renomear").IsEnabled&&!Find(w,"Copiar").IsEnabled,"ações sem seleção");
    filter.Text="a.txt";Check(list.Items.Count==1,"filtro");filter.Clear();
    Click(w,"✓ Ocultos");Ready(w);Check(list.Items.Count==1,"ocultar");
    Click(w,"Ocultos");Ready(w);Check(list.Items.Count==2,"mostrar ocultos");
    Click(w,"✎");Check(Field<TextBox>(w,"address").IsVisible,"endereço");Call(w,"EndEdit");
    w.Width=1220;Wait();Click(w,"Detalhes");Check(!Field<Border>(w,"pane").IsVisible,"ocultar painel");
    Click(w,"Detalhes");Select(list,"a.txt");Check(Field<TextBlock>(w,"heading").Text=="a.txt","prévia");
    w.Width=860;Wait();Click(w,"Detalhes");Click(w,"Detalhes");Check(Field<Border>(w,"pane").IsVisible,"detalhes janela estreita");w.Width=1220;Wait();
    foreach(var col in Field<Button[]>(w,"columns")){var name=Label(col);Click(col);Click(col);Check(Label(col).Contains("↓")||Label(col).Contains("↑"),name);}
    Action<string,string,string> dialog=delegate(string action,string input,string button){
        w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
            var dlg=w.OwnedWindows.OfType<Window>().First();
            try{All<TextBox>(dlg).First().Text=input;Click(dlg,button);}finally{if(dlg.IsVisible)dlg.Close();}
        }));
        Click(w,action);Ready(w);
    };
    dialog("+ Pasta","skip","Cancelar");Check(!Directory.Exists(Path.Combine(dir,"skip")),"cancelar");
    dialog("+ Pasta","Teste","Criar");Check(Directory.Exists(Path.Combine(dir,"Teste")),"criar");
    Select(list,"Teste");dialog("Renomear","Destino","Salvar");Check(Directory.Exists(dst),"renomear");
    Select(list,"a.txt");Click(w,"Copiar");
    Select(list,"Destino");Call(w,"OpenSelected");Ready(w);
    var other=Application.Current.Windows.OfType<Files>().First(x=>x!=w);Ready(other);Check(Field<string>(other,"current")==dst,"nova janela");other.Close();
    Action<string> context=delegate(string action){w.Menu().Actions.Single(x=>x!=null && x.Name.Split('\t')[0]==action).Run();Ready(w);};
    context("Copiar caminho");Check(last==dst,"copiar caminho");
    context("Propriedades");Check(last=="properties:"+dst,"propriedades do item");
    context("Abrir aqui");Check(Field<string>(w,"current")==dst,"abrir aqui");
    transferGate=new ManualResetEventSlim(false);
    Click(w,"Colar");bool responsive=false;
    w.Dispatcher.BeginInvoke(new Action(delegate{responsive=true;}));Wait(80);
    Check(Field<bool>(w,"busy")&&responsive&&!File.Exists(Path.Combine(dst,"a.txt")),"copiar não bloqueia a interface");
    transferGate.Set();Ready(w);transferGate.Dispose();transferGate=null;
    Check(File.Exists(Path.Combine(dst,"a.txt"))&&File.Exists(src),"copiar colar");
    Select(list,"a.txt");ZipGate.Reset();
    var zip=w.Menu().Actions.Single(x=>x!=null&&x.Name.Split('\t')[0]=="Compactar em ZIP");zip.Run();
    responsive=false;w.Dispatcher.BeginInvoke(new Action(delegate{responsive=true;}));Wait(80);
    Check(Field<bool>(w,"busy")&&responsive,"compactar não bloqueia a interface");
    ZipGate.Set();Ready(w);
    string zipped=Path.Combine(dst,"a.zip");
    using(var archive=ZipFile.OpenRead(zipped))Check(archive.Entries.Any(x=>x.FullName=="a.txt"),"compactar ZIP");
    File.Delete(zipped);Click(w,"↻");Ready(w);
    string shortcut=Path.Combine(dst,"origem.lnk");
    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    dynamic link=shell.CreateShortcut(shortcut);link.TargetPath=src;link.Save();
    Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);Click(w,"↻");Ready(w);
    Select(list,"origem.lnk");context("Abrir local do arquivo");
    string selectedPath=(string)list.SelectedItem.GetType().GetProperty("Path").GetValue(list.SelectedItem,null);
    Check(Field<string>(w,"current")==dir&&selectedPath==src,"abrir local do atalho e selecionar destino");
    w.OpenHere(dst);Ready(w);File.Delete(shortcut);Click(w,"↻");Ready(w);
    Select(list,"a.txt");context("Propriedades");Check(last=="properties:"+Path.Combine(dst,"a.txt"),"propriedades de arquivo");
    Click(w,"Excluir");Ready(w);Check(list.Items.Count==0,"excluir simulado");
    context("Propriedades");Check(last=="properties:"+dst,"propriedades da pasta atual");
    Click(w,"←");Ready(w);Check(Field<string>(w,"current")==dir,"voltar");
    Select(list,"a.txt");context("Recortar");Click(w,"→");Ready(w);Check(Field<string>(w,"current")==dst,"avançar");
    context("Colar");Check(File.Exists(Path.Combine(dst,"a.txt"))&&!File.Exists(src),"mover");
    Click(w,"↑");Ready(w);Check(Field<string>(w,"current")==dir,"subir");
    Click(w,"↻");Ready(w);Check(list.Items.Count==2,"atualizar");
    Prefs.NewWindow=false;Select(list,"Destino");context("Abrir");Check(Field<string>(w,"current")==dst,"mesma janela");
    App.OpenFolder(null);Ready(w);
    Check(Application.Current.Windows.OfType<Files>().Count()==1&&Field<string>(w,"current")==dst,"atalho preserva a pasta atual");
    App.OpenFolder(dir);Check(list.IsEnabled,"lista mantém cores durante navegação");Ready(w);
    Check(Application.Current.Windows.OfType<Files>().Count()==1&&Field<string>(w,"current")==dir,"pasta externa reutiliza janela");
    Select(list,"Destino");context("Abrir em nova janela");
    var explicitWindow=Application.Current.Windows.OfType<Files>().Single(f=>f!=w);Ready(explicitWindow);
    Check(Field<string>(explicitWindow,"current")==dst,"nova janela explícita");explicitWindow.Close();
    Click(w,"←");Ready(w);Check(Field<string>(w,"current")==dst,"histórico após abertura externa");Prefs.NewWindow=true;
    Click(w,Prefs.Theme);Ready(w);Check(Field<string>(w,"current")==dir,"caminho");
    Call(w,"Navigate",Path.Combine(dir,"inexistente"),0);Ready(w);Check(Field<string>(w,"current")==dir,"pasta inexistente");
    Click(w,"↻");Ready(w);Check(Field<TextBlock>(w,"status").ToolTip==null,"limpar erro");
    var roots=Field<Dictionary<string,Button>>(w,"places");
    Click(roots["shell:MyComputerFolder"]);Ready(w);
    Check(Field<bool>(w,"computer")&&w.Title.StartsWith("Este Computador"),"Este Computador");
    last=null;context("Propriedades");Check(last=="ms-settings:about","propriedades de Este Computador");
    context("Configurações avançadas do sistema");Check(last=="advanced","propriedades avançadas");
    list.SelectedIndex=0;
    Check(Find(w,"Propriedades do sistema").IsVisible,"botão de propriedades visível");
    Click(w,"Propriedades do sistema");Check(last=="ms-settings:about","sistema com unidade selecionada");
    context("Propriedades");Check(last.StartsWith("properties:"),"propriedades da unidade");
    list.UnselectAll();
    Func<bool> protectedView=()=>new[]{"create","paste","rename","delete","cut"}.All(id=>!Field<Button>(w,id).IsVisible&&!Field<Button>(w,id).IsEnabled);
    Check(protectedView(),"unidades protegidas contra edição");
    Check(list.Items.Count>=DriveInfo.GetDrives().Length,"unidades detectadas");
    Click(w,"←");Ready(w);Check(Field<string>(w,"current")==dir,"histórico de Este Computador");
    Click(w,"→");Ready(w);Check(Field<bool>(w,"computer"),"retorno a Este Computador");
    Click(w,"↻");Ready(w);Check(Field<bool>(w,"computer"),"atualizar unidades");
    foreach(var pair in roots){
        if(pair.Key=="shell:MyComputerFolder")continue;
        if(pair.Key!=""&&!Directory.Exists(pair.Key)){Console.WriteLine("SKIP local ausente");continue;}
        Click(pair.Value);Ready(w);Check((Field<string>(w,"current")??"")==pair.Key,"local "+Label(pair.Value));
    }
    Click(Field<Dictionary<string,Button>>(w,"places")[""]);Ready(w);
    last=null;context("Propriedades");Check(last=="ms-settings:about","propriedades no início");
    Check(protectedView(),"início sem alterações");
 }
 public static ContextMenu Overflow;
 static void CheckRune(Button b,bool expected){
    string label=AutomationProperties.GetName(b);
    var visual=(FrameworkElement)b.Content;
    var runes=All<Art>(visual).Where(a=>Field<string>(a,"name")=="aura").ToArray();
    b.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
    Check(expected?runes.Length==1&&runes[0].Visibility==Visibility.Visible:runes.Length==0,
        (expected?"runa no aplicativo ":"sem runa em ")+label);
    b.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
    if(expected)Check(runes[0].Visibility==Visibility.Collapsed,"runa recolhida "+label);
 }
 static void DockTest(){
    var dock=(TaskDock)Activator.CreateInstance(typeof(TaskDock),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{Display},null);
    var row=(StackPanel)((Border)dock.Content).Child;
    var controls=row.Children.OfType<Button>().ToArray();
    Check(controls.Length==8,"controles da barra");
    foreach(var b in controls)CheckRune(b,AutomationProperties.GetName(b).StartsWith("Arquivos"));
    Check(All<Art>((FrameworkElement)controls[0].Content).Any(a=>Field<string>(a,"name")=="pulso"),"olho do Iniciar preservado");
    var windows=new Dictionary<IntPtr,string>();
    for(int i=0;i<100;i++)windows[new IntPtr(-5000-i)]="Teste "+i;
    Call(dock,"Refresh",windows);
    dock.Show();Fits(dock);
    var overflow=Field<Button>(dock,"overflow");Check(overflow.Visibility==Visibility.Visible,"outras janelas");
    Click(overflow);last=null;Menu((MenuItem)Overflow.Items[0]);Check(last=="pick","selecionar excedente");
    windows.Clear();Call(dock,"Refresh",windows);Check(overflow.Visibility==Visibility.Collapsed,"remover excedentes");
    Check(dock.ContextMenu==null,"sem menu genérico nos aplicativos");
    var background=dock.BackgroundMenu();
    Check(background.Actions.Count==2,"duas ações do Windows no fundo");
    foreach(var item in background.Actions){
        last=null;item.Run();
        Check(last=="taskmgr"||last=="settings","barra "+item.Name);
    }
    var h1=new IntPtr(-9001);
    var app=new BarPin{Id="test!1",Name="Teste & app",Exe=""};
    windows[h1]="Primeira janela";
    Call(dock,"Refresh",windows);
    var identities=Field<Dictionary<IntPtr,BarPin>>(dock,"identities");
    identities[h1]=app;
    var appMenu=dock.AppMenu(h1);
    Check(appMenu.Actions[1].Name=="Fixar na barra de tarefas","fixar no menu do ícone");
    Check(appMenu.Actions.Last().Name=="Fechar janela","fechar no menu do ícone");
    appMenu.Actions[1].Run();
    typeof(BarPins).GetField("list",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
    Check(BarPins.Items.Count==1&&BarPins.Items[0].Name==app.Name,"fixação persistente");
    windows.Clear();Call(dock,"Refresh",windows);
    var buttons=Field<Dictionary<IntPtr,Button>>(dock,"buttons");
    Check(buttons.Count==1,"atalho visível após fechar");
    var closed=buttons.Single();
    CheckRune(closed.Value,true);
    last=null;Click(closed.Value);Check(last=="pin:test!1","reabrir aplicativo fixado");
    Check(dock.AppMenu(closed.Key).Actions.Count==2,"atalho fechado sem ação de fechar");
    windows[h1]="Segunda janela";Call(dock,"Refresh",windows);identities[h1]=app;
    Call(dock,"Refresh",windows);
    Check(buttons.Count==1&&buttons.ContainsKey(h1),"sem ícone duplicado ao reabrir");
    CheckRune(buttons[h1],true);
    var other=new IntPtr(-9002);windows[other]="Terceira janela";Call(dock,"Refresh",windows);identities[other]=app;
    Call(dock,"Refresh",windows);
    Check(buttons.Count==2,"duas janelas e nenhum ícone extra");
    var unpin=dock.AppMenu(h1).Actions[1];
    Check(unpin.Name=="Desafixar da barra de tarefas","desafixar no menu do ícone");
    unpin.Run();
    Check(BarPins.Items.Count==0,"atalho removido");
    windows.Clear();Call(dock,"Refresh",windows);
    Check(buttons.Count==0,"sem ícone residual");
    App.Exiting=true;dock.Close();App.Exiting=false;
 }
 static void Desktop(){
    DesktopMenu.Open(Display.WorkingArea.Left+70,Display.WorkingArea.Top+80);Wait(90);
    var w=WindowOf<DesktopMenu>();Fits(w);
    Func<string[]> rows=()=>All<Button>(w).Where(b=>b.IsEnabled).Select(b=>AutomationProperties.GetName(b)).ToArray();
    foreach(string label in rows()){
        last=null;Click(w,label);
        if(w.IsVisible){
            Check(rows().Length>1,"submenu "+label);
            Click(w,rows()[0]);Check(rows().Contains("Mostrar mais opções"),"voltar "+label);
        }else{
            Check(last!=null,"simulação "+label);DesktopMenu.Open(Display.WorkingArea.Left+70,Display.WorkingArea.Top+80);Wait();w=WindowOf<DesktopMenu>();
        }
    }
    w.Close();Wait();
    if(Environment.GetEnvironmentVariable("WJ_PRIVATE_DESKTOP")=="1"){
        Console.WriteLine("SKIP menu de item real do desktop: Explorer não existe no desktop privado");
        return;
    }
    // The item menu used to be skipped completely, which allowed Explorer's
    // native menu to appear. Select a real desktop icon through UI Automation
    // and verify that its shell verbs are rendered by the themed window.
    IntPtr desktopHandle=DesktopListView();
    AutomationElement desktop=desktopHandle==IntPtr.Zero?null:AutomationElement.FromHandle(desktopHandle);
    var icons=desktop==null?null:desktop.FindAll(TreeScope.Children,
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem));
    AutomationElement icon=null;
    if(icons!=null)foreach(AutomationElement candidate in icons){
        var bounds=candidate.Current.BoundingRectangle;
        if(!bounds.IsEmpty&&Display.Bounds.Contains((int)(bounds.Left+bounds.Width*.5),(int)(bounds.Top+bounds.Height*.5))){icon=candidate;break;}
    }
    Check(icon!=null,"icone real disponivel no "+Display.DeviceName);
    if(icon!=null){
        var select=icon.GetCurrentPattern(SelectionItemPattern.Pattern) as SelectionItemPattern;
        select.Select();Wait(80);
        DesktopMenu.Open(Display.WorkingArea.Left+90,Display.WorkingArea.Top+110,true);Wait(120);
        w=WindowOf<DesktopMenu>();
        var itemRows=All<Button>(w).Where(b=>b.IsEnabled).Select(b=>AutomationProperties.GetName(b)).ToArray();
        Check(itemRows.Length>1,"menu tematico do item do desktop");
        Check(itemRows.Any(x=>x.StartsWith("Abrir",StringComparison.CurrentCultureIgnoreCase)||x.StartsWith("Open",StringComparison.OrdinalIgnoreCase)),"verbo Abrir do item");
        Check(itemRows.Any(x=>x.StartsWith("Propriedades",StringComparison.CurrentCultureIgnoreCase)||x.StartsWith("Properties",StringComparison.OrdinalIgnoreCase)),"verbo Propriedades do item");
        w.Close();
    }
 }
 delegate bool EnumWindowProc(IntPtr h,IntPtr data);
 [DllImport("user32")]static extern bool EnumWindows(EnumWindowProc callback,IntPtr data);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string title);
 static IntPtr DesktopListView(){
    IntPtr found=IntPtr.Zero;
    EnumWindows(delegate(IntPtr top,IntPtr data){
        IntPtr view=FindWindowEx(top,IntPtr.Zero,"SHELLDLL_DefView",null);
        if(view==IntPtr.Zero)return true;
        found=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
        return found==IntPtr.Zero;
    },IntPtr.Zero);
    return found;
 }
 [DllImport("user32")]static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int cap);
 static IntPtr NativeParent(IntPtr h){return GetParent(h);}
 static string NativeClass(IntPtr h){var text=new System.Text.StringBuilder(80);GetClassName(h,text,text.Capacity);return text.ToString();}
 [STAThread] public static int Main(){
    Directory.CreateDirectory(Root);App.Test=true;var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
    Console.WriteLine("Monitor "+Display.DeviceName+" "+Display.WorkingArea+" scale "+TaskDock.Scale);
    foreach(string theme in new[]{"Sheikah","Zonai"}){
        Prefs.Theme=theme;UI.Apply();Console.WriteLine(theme);
        Group("filtros",FilterChecks);
        if(Environment.GetEnvironmentVariable("WJ_FILTER_ONLY")=="1")continue;
        Group("foco e leitura",FocusRefresh);Group("foco iniciar",StartFocus);
        if(Environment.GetEnvironmentVariable("WJ_FOCUS_ONLY")=="1")continue;
        Group("painel",Panel);Group("iniciar",Start);Group("controles",Panels);Group("arquivos",FileTests);Group("exclusão",DeleteTests);Group("atualização",RefreshTests);Group("desktop",Desktop);Group("barra",DockTest);
    }
    Console.WriteLine("checks="+checks+" failures="+errors);
    app.Shutdown();return errors==0?0:1;
 }
}
}
