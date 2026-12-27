using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
namespace Winjoshzeld {
internal static partial class Audit {
 internal static readonly System.Threading.ManualResetEventSlim ReadGate=new System.Threading.ManualResetEventSlim(true);
 static void Route(UIElement target,Key key){
    foreach(var evt in new[]{Keyboard.PreviewKeyDownEvent,Keyboard.KeyDownEvent,Keyboard.PreviewKeyUpEvent,Keyboard.KeyUpEvent}){
        var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(target),0,key){RoutedEvent=evt};
        target.RaiseEvent(e);
        if(e.Handled&&evt==Keyboard.PreviewKeyDownEvent)break;
    }
    Wait(70);
 }
 static string Row(ListBox list,int index){
    var entry=list.Items[index];
    return (string)entry.GetType().GetProperty("Name").GetValue(entry,null);
 }
 static void Arrive(Files w,string dir,string file){
    int count=Field<ListBox>(w,"list").Items.Count;
    File.WriteAllText(Path.Combine(dir,file),"audit");
    for(int i=0;i<55&&Field<ListBox>(w,"list").Items.Count==count;i++)Wait(50);
    Ready(w);Check(Field<ListBox>(w,"list").Items.Count==count+1,"watch "+file);
 }
 static void FocusRefresh(){
    string dir=Directory.CreateDirectory(Path.Combine(Root,"focus-"+Prefs.Theme)).FullName;
    for(int i=0;i<90;i++)File.WriteAllText(Path.Combine(dir,"item-"+i.ToString("000")+".txt"),"test");
    var w=new Files(dir);UI.Chrome(w);Locate(w);w.Show();w.Activate();Ready(w);
    var list=Field<ListBox>(w,"list");var filter=Field<TextBox>(w,"filter");
    var address=Field<TextBox>(w,"address");var scroll=All<ScrollViewer>(list).First();
    var trace=new System.Collections.Generic.List<string>();
    w.ReadState+=delegate(int id,string source,string phase,string path){
        string item=id+" "+source+" "+phase+" "+(path==dir?"root":"other");
        Console.WriteLine("READ "+item);trace.Add(item);
    };
    var other=new Window{Content=new TextBox(),Width=180,Height=90,ShowInTaskbar=false};
    Locate(other);other.Show();Wait();w.Activate();Wait();
    foreach(bool away in new[]{false,true})foreach(bool arrived in new[]{false,true}){
        PressKey(w,Key.L,ModifierKeys.Control);address.Text="caminho teste";address.Select(2,4);
        int caret=address.CaretIndex;
        if(away){other.Activate();((TextBox)other.Content).Focus();Wait(90);Check(!w.IsActive,"P05 desativada");}
        if(arrived)Arrive(w,dir,"z"+away+".txt");
        if(away){w.Activate();Wait(100);}
        Check(w.IsActive&&address.IsKeyboardFocused&&address.IsVisible&&address.Text=="caminho teste"&&
           address.SelectionStart==2&&address.SelectionLength==4&&address.CaretIndex==caret,"P05 alternar="+away+" arquivo="+arrived);
        if(address.IsKeyboardFocused)address.SelectedText="X";
        Check(address.Text=="caXo teste","P05 digitação após retorno");
        Call(w,"EndEdit");list.Focus();
    }
    Call(w,"EditAddress");address.Text="texto";address.Select(3,0);other.Activate();Wait();w.Activate();Wait();
    Check(address.IsKeyboardFocused&&address.CaretIndex==3&&address.SelectionLength==0,"P05 cursor sem seleção");
    filter.Focus();Wait();
    Check(!address.IsVisible&&filter.IsKeyboardFocused,"P05 mudança de controle respeitada");
    Call(w,"EditAddress");address.Text=Path.Combine(dir,"ausente");Route(address,Key.Enter);Ready(w);
    Check(address.IsKeyboardFocused&&address.IsVisible&&Field<string>(w,"current")==dir,"P05 destino inválido preserva editor");
    Route(address,Key.Escape);Check(!address.IsVisible&&list.IsKeyboardFocusWithin,"P05 Esc cancela");
    other.Close();w.Activate();Wait();
    filter.Text="item";Select(list,"item-030.txt");scroll.ScrollToVerticalOffset(27);Wait(95);
    foreach(UIElement input in new UIElement[]{filter,list,address}){
        if(input==address)Call(w,"EditAddress");else input.Focus();
        Wait(50);if(input is TextBox)((TextBox)input).Select(1,2);
        string title=input==address?"endereço":input==filter?"filtro":"lista";
        double y=scroll.VerticalOffset;
        int before=Field<int>(w,"request");Route(input,Key.F5);Ready(w);
        Check(Field<int>(w,"request")==before+1,"P07 pedido "+title);
        Check(trace.Count(x=>x==(before+1)+" Manual Requested root")==1&&
          trace.Count(x=>x==(before+1)+" Manual Completed root")==1,"P07 conclusão única "+title);
        Check(input.IsKeyboardFocusWithin&&filter.Text=="item"&&list.SelectedItems.Count==1&&
            scroll.VerticalOffset==y&&(!(input is TextBox)||((TextBox)input).SelectionLength==2),"P07 posição e foco "+title);
    }
    Call(w,"EndEdit");filter.Clear();list.Focus();Wait(60);
    scroll.ScrollToVerticalOffset(27);Wait(90);
    string anchor=Row(list,(int)scroll.VerticalOffset);
    Arrive(w,dir,"aaa.txt");Wait(100);
    Check(Row(list,(int)scroll.VerticalOffset)==anchor,"P08 primeira linha por identidade");
    int top=(int)scroll.VerticalOffset;string neighbor=Row(list,top+1);
    File.Delete(Path.Combine(dir,anchor));
    for(int k=0;k<50&&list.Items.Count==93;k++)Wait(50);
    Ready(w);Check(Row(list,(int)scroll.VerticalOffset)==neighbor,"P08 vizinho sobrevivente");
    scroll.ScrollToVerticalOffset(0);Wait(100);
    string first=Row(list,0);
    Arrive(w,dir,"000-antes.txt");Wait(100);
    Check(Row(list,(int)scroll.VerticalOffset)==first,"P08 primeira linha no início da lista");
    ReadGate.Reset();
    try{
        int initial=trace.Count;
        Route(list,Key.F5);Route(list,Key.F5);
        scroll.ScrollToVerticalOffset(48);Wait(90);
        Check(Field<bool>(w,"loading")&&scroll.VerticalOffset==48,"P08 rolagem durante leitura");
        string latest=Row(list,48);
        ReadGate.Set();Ready(w);Wait(100);
        Check(Row(list,(int)scroll.VerticalOffset)==latest,"P08 respeita a posição mais recente");
        Check(trace.Skip(initial).Count(x=>x.EndsWith("Manual Completed root"))==2,"P07 dois F5 sequenciais");
    }finally{ReadGate.Set();}
    Click(Field<Button[]>(w,"columns")[1]);w.Width=810;w.Height=450;Wait(120);
    Check(All<Button>(w).Any(b=>b.IsVisible&&AutomationProperties.GetAutomationId(b)=="Files.Sort"&&
        AutomationProperties.GetName(b).Contains("Modificado")),"810 ordem acessível");
    var compact=Field<Button>(w,"compactSort");
    Click(compact);
    Check(AutomationProperties.GetName(compact).Contains("decrescente")&&compact.ActualWidth>0&&
       compact.TranslatePoint(new Point(compact.ActualWidth,compact.ActualHeight),w).X<=w.ActualWidth,"810 inverter sentido");
    foreach(var m in System.Windows.Forms.Screen.AllScreens){
        w.Left=m.WorkingArea.Left/TaskDock.Scale+12;w.Top=m.WorkingArea.Top/TaskDock.Scale+12;Wait(150);
        var handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
        Check(System.Windows.Forms.Screen.FromHandle(handle).DeviceName==m.DeviceName&&compact.IsVisible,
            "troca "+m.DeviceName+" escala WPF "+PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice.M11);
    }
    Locate(w);Wait(80);
    string sub=Directory.CreateDirectory(Path.Combine(dir,"nova")).FullName;
    ReadGate.Reset();
    try{
        int n=Field<int>(w,"request")+1;Route(list,Key.F5);
        Call(w,"EditAddress");address.Text=sub;Route(address,Key.Enter);ReadGate.Set();Ready(w);Wait(120);
        Check(trace.Contains(n+" Manual Discarded root")&&!trace.Contains(n+" Manual Completed root")&&
            Field<string>(w,"current")==sub&&list.Items.Count==0,"P07 descartar resultado da pasta anterior");
        Check(!address.IsVisible,"P05 Enter encerra ao navegar");
        Call(w,"EditAddress");Check(address.Text==sub,"P05 endereço da nova pasta");
    }finally{ReadGate.Set();}
    w.Close();
 }
 [System.Runtime.InteropServices.DllImport("user32")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
 [System.Runtime.InteropServices.DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,int flag);
 [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetCursorPos(int x,int y);
 [System.Runtime.InteropServices.DllImport("user32")] static extern void mouse_event(uint flags,int x,int y,int data,UIntPtr extra);
 [System.Runtime.InteropServices.DllImport("user32")] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 [System.Runtime.InteropServices.DllImport("user32")] static extern bool ScreenToClient(IntPtr h,ref System.Drawing.Point p);
 [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
 static void MousePanels(TaskDock dock){
    bool virtualInput=Environment.GetEnvironmentVariable("WJ_VIRTUAL_MOUSE")=="1";
    var saved=System.Windows.Forms.Cursor.Position;
    try{
        // A standalone dock does not pass through RunDock. Reserve its true popup
        // margin without registering a global hotkey or replacing the system bar.
        typeof(App).GetField("running",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
        Call(dock,"Refresh",new System.Collections.Generic.Dictionary<IntPtr,string>());
        dock.Top=Display.WorkingArea.Bottom/TaskDock.Scale-76;
        Wait(200);
        var handle=new System.Windows.Interop.WindowInteropHelper(dock).Handle;
        foreach(var name in new[]{"Iniciar","Pesquisar","Rede e volume","Calendário"}){
            var control=All<Button>(dock).First(b=>AutomationProperties.GetName(b).StartsWith(name));
            bool tooltips=ToolTipService.GetIsEnabled(control);
            ToolTipService.SetIsEnabled(control,false);
            int clicks=0;control.Click+=delegate{clicks++;};
            try{
                foreach(bool open in new[]{true,false}){
                    // The user's real dock remains active during this isolated test.
                    // Restack only this private test window for the click, without
                    // moving, resizing, activating, or changing the system taskbar.
                    Point where=control.PointToScreen(new Point(control.ActualWidth/2,control.ActualHeight/2));
                    var point=new System.Drawing.Point((int)where.X,(int)where.Y);
                    bool aimed=false;
                    IntPtr found=IntPtr.Zero;
                     var client=point;
                     if(!ScreenToClient(handle,ref client))throw new Exception("coordenada virtual inválida "+name);
                     IntPtr packed=new IntPtr((client.Y<<16)|(client.X&0xffff));
                    for(int attempt=0;attempt<8&&!aimed;attempt++){
                        SetWindowPos(handle,new IntPtr(-1),0,0,0,0,0x13);
                         if(virtualInput){
                             control.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
                             Wait(40);
                             aimed=control.IsVisible&&control.IsEnabled&&
                                 control.InputHitTest(new Point(control.ActualWidth*.5,control.ActualHeight*.5))!=null;
                             continue;
                         }
                        SetCursorPos(point.X-3-attempt,point.Y);
                        Wait(30);
                        SetCursorPos(point.X,point.Y);Wait(75);
                        // Reassert immediately before the physical button-down.
                        // This also protects the run from unrelated pointer motion.
                        SetCursorPos(point.X,point.Y);
                        // IsMouseOver can remain stale after a popup transfers focus.
                        // Native hit testing proves that this exact physical point is
                        // owned by the private dock; the click counter and popup state
                        // below prove that the intended WPF button received the event.
                        found=GetAncestor(WindowFromPoint(point),2);
                        aimed=System.Windows.Forms.Cursor.Position==point&&
                            System.Windows.Forms.Control.MouseButtons==System.Windows.Forms.MouseButtons.None&&
                            found==handle;
                    }
                    if(!aimed)
                        throw new Exception("ponteiro fora do alvo "+name+" ponto="+point+
                            " esperado=0x"+handle.ToInt64().ToString("X")+
                            " encontrado=0x"+found.ToInt64().ToString("X")+
                            " cursor="+System.Windows.Forms.Cursor.Position+
                            " botoes="+System.Windows.Forms.Control.MouseButtons+
                            " dock="+dock.Left+","+dock.Top+" "+dock.ActualWidth+"x"+dock.ActualHeight+
                            " controle="+where+" "+control.ActualWidth+"x"+control.ActualHeight);
                     if(virtualInput){
                         UI.Press(control);Wait(35);
                         var invoke=(IInvokeProvider)new ButtonAutomationPeer(control).GetPattern(PatternInterface.Invoke);
                         invoke.Invoke();Wait(70);
                         control.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
                     }else{
                         mouse_event(2,0,0,0,UIntPtr.Zero);
                         try{Wait(70);}finally{SetCursorPos(point.X,point.Y);mouse_event(4,0,0,0,UIntPtr.Zero);}
                     }
                    Wait(350);
                    var active=Application.Current.Windows.Cast<Window>().FirstOrDefault(w=>w.IsVisible&&
                        (w is Launcher||w is Quick||w is CalendarPanel));
                    Check(clicks==(open?1:2)&&App.PopupOn(Display)==open,(virtualInput?"mouse virtual ":"mouse ")+name+" aberto="+open+
                        " cliques="+clicks+" painel="+(active==null?"nenhum":active.GetType().Name));
                }
            }finally{ToolTipService.SetIsEnabled(control,tooltips);}
        }
    }finally{
        typeof(App).GetField("running",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,false);
        if(!virtualInput)System.Windows.Forms.Cursor.Position=saved;
    }
 }
 static void StartFocus(){
    var dock=(TaskDock)Activator.CreateInstance(typeof(TaskDock),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{Display},null);
    try{
        dock.Show();Wait(120);dock.Activate();
        var start=All<Button>(dock).First(b=>AutomationProperties.GetName(b).StartsWith("Iniciar"));
        Check(start.Focusable&&start.IsTabStop&&AutomationProperties.GetAutomationId(start)=="Dock.Start"&&start.BorderThickness.Left>0,"P03 identidade e foco");
        dock.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));Wait(90);
        Check(start.IsKeyboardFocused,"P03 foco inicial");
        if(Environment.GetEnvironmentVariable("WJ_MOUSE")=="1"||Environment.GetEnvironmentVariable("WJ_VIRTUAL_MOUSE")=="1")MousePanels(dock);
        dock.Activate();start.Focus();Wait(100);
        foreach(var key in new[]{Key.Enter,Key.Space}){
            int clicks=0;RoutedEventHandler count=delegate{clicks++;};start.Click+=count;
            Route(start,key);Wait(200);start.Click-=count;
            var launcher=WindowOf<Launcher>();
            Check(clicks==1&&launcher!=null,"P03 abrir uma vez "+key);
            if(launcher==null)continue;
            var search=Field<TextBox>(launcher,"search");
            Check(search.IsKeyboardFocused&&AutomationProperties.GetAutomationId(search)=="Launcher.Search","P03 busca "+key);
            search.Text="exemplo";Route(search,Key.Escape);
            Check(search.Text==""&&launcher.IsVisible,"P03 limpar "+key);
            Route(search,Key.Escape);Wait(120);
            Check(!launcher.IsVisible&&start.IsKeyboardFocused,"P03 retorno "+key);
        }
        var origin=new Window{Width=220,Height=95,Content=new TextBox(),ShowInTaskbar=false};
        Locate(origin);origin.Show();origin.Activate();((TextBox)origin.Content).Focus();Wait(100);
        App.ToggleMenu(Display);Wait(180);
        Route(Field<TextBox>(WindowOf<Launcher>(),"search"),Key.Escape);Wait(100);
        if(Environment.GetEnvironmentVariable("WJ_PRIVATE_DESKTOP")=="1")
            Console.WriteLine("SKIP P03 atalho preserva origem: desktop privado não pode assumir foreground global");
        else Check(origin.IsActive&&((TextBox)origin.Content).IsKeyboardFocused,"P03 atalho preserva origem");
        Click(start);Wait(200);origin.Activate();Wait(150);
        var inactive=WindowOf<Launcher>();if(inactive!=null)inactive.Dismiss();
        Wait(80);Check(origin.IsActive,"P03 não rouba foco");
        origin.Close();dock.Activate();Wait(90);
        var invoke=(IInvokeProvider)new ButtonAutomationPeer(start).GetPattern(PatternInterface.Invoke);
        invoke.Invoke();Wait(250);Check(WindowOf<Launcher>()!=null,"P03 UIA abrir");
        invoke.Invoke();Wait(250);Check(WindowOf<Launcher>()==null,"P03 UIA fechar");
    }finally{App.Exiting=true;dock.Close();App.Exiting=false;}
 }
}
}
