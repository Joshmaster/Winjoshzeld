using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Winjoshzeld
{
    // A window owns its own navigation, selection, watcher and short-lived listing.
    internal sealed partial class Files : Window
    {
        sealed class Entry
        {
            public string Path { get; set; }
            public string Name { get; set; }
            public bool Folder { get; set; }
            public DateTime Date { get; set; }
            public long Bytes { get; set; }
            public string Kind { get; set; }
            public string Modified { get { return Date == default(DateTime) ? "" : Date.ToString("dd/MM/yyyy  HH:mm"); } }
            public string Size { get { return Bytes < 0 ? "" : FormatSize(Bytes); } }
            public bool VirtualDrive,Link;
            string folded;
            public string ParentLabel;
            public string SearchName { get {return folded??(folded=Fold(Name??""));} }
            public string DisplayName {get{return ParentLabel==null?Name:Name+"   ·   "+ParentLabel;}}
            public ImageSource Glyph { get { try { return VirtualDrive?null:UI.Icon(Path,16); } catch { return null; } } }
        }

        static string FormatSize(long n)
        {
            string[] units = {"B","KB","MB","GB","TB","PB"};
            double value = n;
            int i = 0;
            while(value >= 1024 && i < units.Length - 1) { value /= 1024; ++i; }
            return value.ToString(i == 0 ? "0" : "0.#") + " " + units[i];
        }

        readonly Stack<string> back = new Stack<string>(), forward = new Stack<string>();
        readonly List<Entry> home = new List<Entry>();
        const string Computer="shell:MyComputerFolder";
        bool computer;
        string LocationKey {get{return computer?Computer:current;}}
        readonly List<Entry> disks=new List<Entry>();
        readonly StackPanel driveList=new StackPanel();
        readonly DispatcherTimer checkDrives=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        [DllImport("kernel32")] static extern uint GetLogicalDrives();
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern bool SHObjectProperties(IntPtr owner,uint type,string name,string initialPage);
        uint driveMask;
        readonly ListBox list = new ListBox();
        readonly StackPanel crumbs = new StackPanel { Orientation=Orientation.Horizontal };
        readonly ScrollViewer trail = new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Disabled, HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden };
        readonly TextBox address = new TextBox(), filter = new TextBox();
        readonly TextBlock status = UI.Text("",12), details = UI.Text("",13), heading = UI.Text("",17);
        readonly Image preview = new Image { Stretch=Stretch.Uniform, MaxHeight=200, Margin=new Thickness(0,20,0,18) };
        readonly Border pane = UI.Panel();
        readonly Button[] columns = new Button[4];
        readonly DispatcherTimer refresh = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(420) };
        readonly Dictionary<string,Button> places = new Dictionary<string,Button>(StringComparer.OrdinalIgnoreCase);
        Button systemButton;
        readonly string[] labels = {"Nome","Modificado em","Tipo","Tamanho"};
        readonly double[] widths = {0,146,110,94};
        List<Entry> rows = new List<Entry>();
        string current,pendingSelection;
        bool descending, hidden=true, showPane=true, busy, loading, closed;
        int sort, request, queuedRefresh;
        enum ReadSource { Navigation, Watcher, Manual, Operation }
        // Per-window diagnostics only. Never persist folder names or input.
        internal event Action<int,string,string,string> ReadState;
        void TraceRead(int id, ReadSource source,string phase,string path){
            var notify=ReadState;
            if(notify!=null)notify(id,source.ToString(),phase,path);
        }
        Button compactSort;
        Button prev, next, up, toggle, create, cut, copy, paste, rename, delete, detailsButton;
        Grid headers;
        FileSystemWatcher watcher;
        CancellationTokenSource cancel;

        public Files(string path)
        {
            Width=Math.Min(1220,SystemParameters.WorkArea.Width*.92);
            Height=Math.Min(760,SystemParameters.WorkArea.Height*.91);
            MinWidth=810; MinHeight=450;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Title="Arquivos  ·  Winjoshzeld";
            Background=UI.Bg; Foreground=UI.Fg;
            var root=new Grid();
            Content=root;
            var backdrop=UI.Art("vigilia");
            backdrop.Opacity=.16; backdrop.IsHitTestVisible=false;
            root.Children.Add(backdrop);
            var frame=new DockPanel { Margin=new Thickness(12) };
            root.Children.Add(frame);
            Dock(frame,Navigation(),System.Windows.Controls.Dock.Top);
            var tools=new DockPanel{Background=UI.Bg,Margin=new Thickness(0,0,0,8)};
            var commands=Toolbar();commands.Margin=new Thickness(2,0,0,0);
            Dock(tools,commands,System.Windows.Controls.Dock.Left);
            var line=new Art("filete");line.Opacity=.68;line.Height=32;line.Margin=new Thickness(10,0,2,0);
            line.Stretch=Stretch.UniformToFill;line.IsHitTestVisible=false;
            tools.Children.Add(new Border{Child=line,ClipToBounds=true});
            Dock(frame,tools,System.Windows.Controls.Dock.Top);
            Dock(frame,Sidebar(),System.Windows.Controls.Dock.Left);
            Dock(frame,PreviewPanel(),System.Windows.Controls.Dock.Right);
            status.Margin=new Thickness(12,8,4,0);status.Background=UI.Bg;
            status.Foreground=UI.Muted;
            status.TextTrimming=TextTrimming.CharacterEllipsis;
            var footer=new DockPanel();
            compactSort=ActionButton("","Ordem",delegate{descending=!descending;Filter();});
            System.Windows.Automation.AutomationProperties.SetAutomationId(compactSort,"Files.Sort");
            compactSort.Foreground=UI.Gold;compactSort.Height=25;compactSort.Padding=new Thickness(5,1,5,1);
            Dock(footer,compactSort,System.Windows.Controls.Dock.Right);
            footer.Children.Add(status);
            Dock(frame,footer,System.Windows.Controls.Dock.Bottom);
            Dock(frame,Headers(),System.Windows.Controls.Dock.Top);
            frame.Children.Add(BuildList());
            SizeChanged+=delegate { ResizeView(); };
            PreviewKeyDown+=Keys;
            refresh.Tick+=delegate {
                if(loading||busy)return;
                refresh.Stop();
                if(!closed&&current!=null)LoadLocation(current,0,ReadSource.Watcher);
            };
            checkDrives.Tick+=delegate { if(!loading&&!busy&&GetLogicalDrives()!=driveMask)RefreshDrives(); };
            Closed+=delegate { closed=true; ++request; checkDrives.Stop(); StopWatching(); if(cancel!=null) cancel.Cancel(); };
            Loaded+=delegate { ResizeView(); Navigate(path,0);checkDrives.Start(); };
        }

        static void Dock(DockPanel parent, UIElement child, Dock edge)
        {
            DockPanel.SetDock(child,edge); parent.Children.Add(child);
        }
        static Button ActionButton(string text,string tip,Action action)
        {
            var b=UI.Button(text,action);
            b.ToolTip=tip;
            b.Margin=new Thickness(2,0,2,0);
            b.Padding=new Thickness(10,5,10,5);
            b.MinWidth=0;
            b.FontSize=13;
            b.Height=32;
            System.Windows.Automation.AutomationProperties.SetName(b,tip);
            return b;
        }
        DockPanel Navigation()
        {
            var bar=new DockPanel { Margin=new Thickness(0,0,0,9) };
            prev=ActionButton("←","Voltar (Alt + Esquerda)",delegate { History(-1); });
            next=ActionButton("→","Avançar (Alt + Direita)",delegate { History(1); });
            up=ActionButton("↑","Pasta superior (Alt + Cima)",ParentFolder);
            foreach(var b in new[]{prev,next,up,ActionButton("↻","Atualizar (F5)",ManualRefresh)})
                Dock(bar,b,System.Windows.Controls.Dock.Left);
            var search=new DockPanel { Width=304, Margin=new Thickness(8,0,0,0) };
            allFilters=ActionButton("Filtros ▾","Filtros avançados",delegate{FilterMenu(allFilters,-1);});
            allFilters.Padding=new Thickness(6,3,6,3);
            System.Windows.Automation.AutomationProperties.SetAutomationId(allFilters,"Files.Filters");
            Dock(search,allFilters,System.Windows.Controls.Dock.Left);
            filter.ToolTip="Ctrl + F · Nome, *.txt, tipo:pdf, tamanho:>1MB ou data:hoje. Esc limpa.";
            filter.MaxLength=512;
            System.Windows.Automation.AutomationProperties.SetName(filter,"Filtrar arquivos e pastas");
            filter.VerticalContentAlignment=VerticalAlignment.Center;
            filter.Height=34;
            filter.TextChanged+=delegate { if(!loading) Filter(); };
            filter.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape) { ClearFilters(); list.Focus(); e.Handled=true; }
            };
            search.Children.Add(filter);
            Dock(bar,search,System.Windows.Controls.Dock.Right);
            var route=UI.Panel();
            route.Padding=new Thickness(4,0,4,0); route.Margin=new Thickness(7,0,0,0);
            route.BorderBrush=UI.Line; route.BorderThickness=new Thickness(1);
            var grid=new Grid();
            trail.Content=crumbs;
            trail.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(e.OriginalSource==trail || e.OriginalSource==crumbs) EditAddress();
            };
            grid.Children.Add(trail);
            address.Visibility=Visibility.Collapsed;
            address.VerticalContentAlignment=VerticalAlignment.Center;
            address.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Enter) {
                    string dest=Environment.ExpandEnvironmentVariables(address.Text.Trim().Trim('"'));
                    if(String.Equals(dest,"Este Computador",StringComparison.OrdinalIgnoreCase)||String.Equals(dest,"Meu Computador",StringComparison.OrdinalIgnoreCase))dest=Computer;
                    try {
                        if(dest!=Computer&&dest.Length!=0 && !System.IO.Path.IsPathRooted(dest) && current!=null) dest=System.IO.Path.Combine(current,dest);
                        if(dest.Length==0){status.Text="Informe uma pasta ou arquivo.";address.Focus();}
                        else if(File.Exists(dest)) Launch(dest); else Navigate(dest,0);
                    } catch(Exception err) { App.Report(err.Message); }
                    e.Handled=true;
                }
                if(e.Key==Key.Escape) { EndEdit(); list.Focus(); e.Handled=true; }
            };
            // WPF retains text, selection direction and caret on this window's TextBox.
            // A switch to another HWND is not a transfer within this focus scope.
            GotKeyboardFocus+=delegate(object sender,KeyboardFocusChangedEventArgs e){
                var target=e.NewFocus as DependencyObject;
                if(address.Visibility==Visibility.Visible && !address.IsKeyboardFocusWithin &&
                   target!=null && Window.GetWindow(target)==this)EndEdit();
            };
            Activated+=delegate{
                if(address.Visibility!=Visibility.Visible)return;
                Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{
                    if(IsActive && address.IsVisible && FocusManager.GetFocusedElement(this)==address &&
                       !address.IsKeyboardFocusWithin)address.Focus();
                }));
            };
            grid.Children.Add(address);
            route.Child=grid;
            Dock(bar,ActionButton("✎","Editar endereço (Ctrl + L)",EditAddress),System.Windows.Controls.Dock.Right);
            bar.Children.Add(route);
            return bar;
        }
        void EditAddress()
        {
            trail.Visibility=Visibility.Collapsed; address.Visibility=Visibility.Visible;
            address.Text=computer?"Este Computador":current??""; address.Focus(); address.SelectAll();
        }
        void EndEdit() { address.Visibility=Visibility.Collapsed; trail.Visibility=Visibility.Visible; }

        void Breadcrumb(string name,string path)
        {
            var b=ActionButton(name,path??"Início",delegate { Navigate(path,0); });
            b.Background=Brushes.Transparent; b.BorderThickness=new Thickness(0);
            b.Padding=new Thickness(4,2,4,2);
            if(path==LocationKey) b.Foreground=UI.Gold;
            AttachPlaceMenu(b,path);
            crumbs.Children.Add(b);
        }
        void UpdatePath()
        {
            crumbs.Children.Clear();
            Breadcrumb("Início",null);
            if(computer||current!=null){
                crumbs.Children.Add(UI.Text("›",16));
                Breadcrumb("Este Computador",Computer);
            }
            var nodes=new Stack<DirectoryInfo>();
            if(current!=null) for(var d=new DirectoryInfo(current); d!=null; d=d.Parent) nodes.Push(d);
            foreach(var part in nodes) {
                var separator=UI.Text("›",16); separator.Foreground=UI.Muted; separator.VerticalAlignment=VerticalAlignment.Center;
                crumbs.Children.Add(separator);
                Button drive;
                var title=part.Parent==null && places.TryGetValue(part.FullName,out drive)
                    ? (string)drive.Tag : part.Name;
                Breadcrumb(title,part.FullName);
            }
            Dispatcher.BeginInvoke(new Action(trail.ScrollToRightEnd),DispatcherPriority.Loaded);
            prev.IsEnabled=back.Count>0; next.IsEnabled=forward.Count>0; up.IsEnabled=LocationKey!=null;
            Title=(computer?"Este Computador":current==null?"Início":crumbs.Children.OfType<Button>().Last().Content.ToString())+"  ·  Winjoshzeld";
            foreach(var kv in places) kv.Value.Foreground=String.Equals(kv.Key,LocationKey??"",StringComparison.OrdinalIgnoreCase)?UI.Accent:UI.Fg;
        }

        WrapPanel Toolbar()
        {
            var bar=new WrapPanel { Margin=new Thickness(0,0,0,9) };
            bar.Children.Add(systemButton=ActionButton("Propriedades do sistema","Propriedades do sistema",OpenSystemProperties));
            bar.Children.Add(create=ActionButton("+ Pasta","Nova pasta (Ctrl + Shift + N)",delegate{ NameDialog(null); }));
            bar.Children.Add(cut=ActionButton("Recortar","Recortar (Ctrl + X)",delegate{ Copy(true); }));
            bar.Children.Add(copy=ActionButton("Copiar","Copiar (Ctrl + C)",delegate{ Copy(false); }));
            bar.Children.Add(paste=ActionButton("Colar","Colar (Ctrl + V)",Paste));
            bar.Children.Add(rename=ActionButton("Renomear","Renomear (F2)",Rename));
            bar.Children.Add(delete=ActionButton("Excluir","Delete para mover à Lixeira · Shift + Delete para excluir permanentemente",Recycle));
            toggle=ActionButton("✓ Ocultos","Mostrar ou ocultar itens ocultos (Ctrl + H)",ToggleHidden);
            bar.Children.Add(toggle);
            bar.Children.Add(detailsButton=ActionButton("Detalhes","Painel de detalhes (Alt + P)",TogglePane));
            return bar;
        }
        void Commands(){
            bool ready=current!=null&&!busy&&!loading;
            int count=list.SelectedItems.Count;
            create.IsEnabled=paste.IsEnabled=ready;
            cut.IsEnabled=copy.IsEnabled=delete.IsEnabled=ready&&count>0;
            rename.IsEnabled=ready&&count==1;
            toggle.IsEnabled=ready;
            systemButton.Visibility=current==null?Visibility.Visible:Visibility.Collapsed;
            foreach(var button in new[]{create,cut,copy,paste,rename,delete,toggle})
                button.Visibility=current==null?Visibility.Collapsed:Visibility.Visible;
        }
        void TogglePane() { showPane=!showPane; ResizeView(); }
        void ToggleHidden() { hidden=!hidden; toggle.Content=hidden?"✓ Ocultos":"Ocultos"; Reload(); }
        void ResizeView()
        {
            pane.Visibility=showPane?Visibility.Visible:Visibility.Collapsed;
            detailsButton.BorderBrush=showPane?UI.Accent:Brushes.Transparent;
            double space=ActualWidth-275-(showPane?221:0);
            for(int i=1;i<4;i++){
                bool visible=space>=(i==1?455:i==2?565:305);
                headers.ColumnDefinitions[i].Width=new GridLength(visible?widths[i]:0);
                columns[i].Visibility=selectors[i].Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            }
            ShowOrder();
            if(pane.IsVisible) UpdatePreview();
        }

        void ShowOrder(){
            bool compact=columns[sort].Visibility!=Visibility.Visible;
            compactSort.Visibility=compact?Visibility.Visible:Visibility.Collapsed;
            string order=labels[sort]+(descending?" decrescente":" crescente");
            compactSort.Content=labels[sort]+(descending?" ↓":" ↑");
            compactSort.ToolTip=order+" · Inverter ordem";
            System.Windows.Automation.AutomationProperties.SetName(compactSort,compactSort.ToolTip.ToString());
        }
        void Place(StackPanel stack,string caption,string path,string glyph=null,string kind="Pasta",long available=-1)
        {
            if(path!=null && (path.Length==0 || places.ContainsKey(path))) return;
            var b=ActionButton(caption,path==Computer?"Este Computador":path??"Início",delegate { Navigate(path,0); });
            var content=new StackPanel { Orientation=Orientation.Horizontal };
            var icon=new Image { Width=16, Height=16, Margin=new Thickness(0,0,10,0) };
            if(glyph!=null){
                var symbol=UI.Glyph(glyph,16);symbol.Foreground=UI.Accent;symbol.Margin=new Thickness(0,0,10,0);content.Children.Add(symbol);
            }else if(path!=null) { try { icon.Source=UI.Icon(path,16); } catch {} }
            if(icon.Source!=null) content.Children.Add(icon);
            content.Children.Add(new TextBlock { Text=caption, Width=124,TextTrimming=TextTrimming.CharacterEllipsis });
            b.Content=content;
            b.Tag=caption;
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Background=Brushes.Transparent; b.BorderThickness=new Thickness(0);
            AttachPlaceMenu(b,path);
            places[path??""]=b;
            stack.Children.Add(b);
            if(path!=null&&path!=Computer){
                var e=new Entry { Name=caption, Path=path, Folder=true, Kind=kind, Bytes=available,VirtualDrive=glyph!=null };
                if(stack==driveList)disks.Add(e);
                home.Add(e);
            }
        }
        void Subtitle(StackPanel stack,string caption)
        {
            var t=UI.Text(caption,12); t.Foreground=UI.Gold; t.Margin=new Thickness(10,17,2,7);
            stack.Children.Add(t);
        }
        Border Sidebar()
        {
            var panel=UI.Panel();
            panel.Width=198; panel.Padding=new Thickness(5,7,5,10); panel.Margin=new Thickness(0,0,9,0);
            var stack=new StackPanel();
            panel.Child=new ScrollViewer { Content=stack, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            Place(stack,"Início",null,"\uE80F");
            Place(stack,"Este Computador",Computer,"\uE7F4");
            Subtitle(stack,"ACESSO RÁPIDO");
            Place(stack,"Área de Trabalho",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Place(stack,"Downloads",Downloads());
            Place(stack,"Documentos",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            Place(stack,"Imagens",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            Place(stack,"Músicas",Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
            Place(stack,"Vídeos",Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
            var cloud=Environment.GetEnvironmentVariable("OneDrive");
            if(!String.IsNullOrEmpty(cloud)) Place(stack,"OneDrive",cloud);
            Subtitle(stack,"UNIDADES");
            stack.Children.Add(driveList);
            RefreshDrives();
            return panel;
        }
        static IEnumerable<string> KnownDrives(){
            var letters=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Only persistent mappings should appear while offline.
            try{
                using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Network")){
                    if(key!=null)foreach(var item in key.GetSubKeyNames()){
                        string letter=item.ToUpperInvariant();
                        if(letter.Length==1&&letter[0]>='A'&&letter[0]<='Z')letters.Add(letter+":\\");
                    }
                }
            }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
            return letters.OrderBy(s=>s);
        }
        void RefreshDrives(){
            driveMask=GetLogicalDrives();
            foreach(var old in disks){home.Remove(old);places.Remove(old.Path);}
            disks.Clear();driveList.Children.Clear();
            foreach(var drive in DriveInfo.GetDrives()) {
                string caption=drive.Name;
                try {
                    if(drive.DriveType==DriveType.Fixed && drive.IsReady) {
                        caption=(String.IsNullOrEmpty(drive.VolumeLabel)?"Disco local":drive.VolumeLabel)+" ("+drive.Name.Substring(0,2)+")";
                        Place(driveList,caption,drive.Name,null,"Disco local",drive.AvailableFreeSpace);
                        if(drive.TotalSize>0) driveList.Children.Add(new ProgressBar { Height=3, Margin=new Thickness(12,1,13,7),
                            Maximum=100,Value=100.0*(1.0-drive.AvailableFreeSpace/(double)drive.TotalSize),
                            Foreground=UI.Accent,Background=UI.Line,BorderThickness=new Thickness(0),ToolTip=FormatSize(drive.AvailableFreeSpace)+" disponíveis" });
                        continue;
                    }
                } catch {}
                bool network=drive.DriveType==DriveType.Network;
                Place(driveList,(network?"Rede (":"Unidade (")+drive.Name.Substring(0,2)+")",drive.Name,
                    network?"\uE968":"\uEDA2",network?"Rede":"Unidade");
            }
            foreach(var root in KnownDrives())if(!places.ContainsKey(root)){
                Place(driveList,root.Substring(0,2)+"  ·  Desconectada",root,"\uE8CD","Desconectada");
                places[root].ToolTip="Esta unidade não está montada. Clique para tentar novamente.";
                places[root].Opacity=.74;
            }
            if(IsLoaded&&current==null&&!loading){rows=computer?disks:home;Filter();}
            if(IsLoaded&&!address.IsKeyboardFocusWithin)UpdatePath();
        }

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
        static string Downloads()
        {
            Guid id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr path;
            if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out path)!=0) return "";
            try { return Marshal.PtrToStringUni(path); } finally { Marshal.FreeCoTaskMem(path); }
        }
        Border PreviewPanel()
        {
            pane.Width=212; pane.Padding=new Thickness(14); pane.Margin=new Thickness(9,0,0,0);
            var s=new StackPanel();
            var caption=UI.Text("DETALHES",12); caption.Foreground=UI.Gold; s.Children.Add(caption);
            s.Children.Add(preview);
            heading.TextWrapping=TextWrapping.Wrap;
            details.TextWrapping=TextWrapping.Wrap; details.Foreground=UI.Muted; details.Margin=new Thickness(0,10,0,0);
            s.Children.Add(heading); s.Children.Add(details);
            pane.Child=new ScrollViewer { Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            return pane;
        }

        Grid Headers()
        {
            var grid=headers=new Grid { Margin=new Thickness(7,0,22,4) };
            for(int i=0;i<4;i++){
                int index=i;
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=i==0?new GridLength(1,GridUnitType.Star):new GridLength(widths[i]) });
                var b=ActionButton(labels[i],"Classificar por "+labels[i].ToLower(),delegate {
                    descending=sort==index && !descending; sort=index; Filter();
                });
                b.HorizontalContentAlignment=HorizontalAlignment.Left;
                b.Background=Brushes.Transparent; b.Foreground=UI.Gold;
                b.Padding=new Thickness(3); b.BorderThickness=new Thickness(0);
                b.Margin=new Thickness(0,0,22,0);
                columns[i]=b; Grid.SetColumn(b,i); grid.Children.Add(b);
                var selector=ActionButton("▾","Filtrar "+labels[i],delegate{FilterMenu(selectors[index],index);});
                selector.Background=Brushes.Transparent;selector.Foreground=UI.Gold;
                selector.Width=22;selector.Padding=selector.Margin=new Thickness(0);
                selector.HorizontalAlignment=HorizontalAlignment.Right;
                System.Windows.Automation.AutomationProperties.SetAutomationId(selector,"Files.Filter."+index);
                selectors[i]=selector;Grid.SetColumn(selector,i);grid.Children.Add(selector);
            }
            return grid;
        }
        ListBox BuildList()
        {
            list.Background=Brushes.Transparent; list.BorderThickness=new Thickness(0);
            list.Foreground=UI.Fg;
            list.SelectionMode=SelectionMode.Extended;
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            VirtualizingStackPanel.SetIsVirtualizing(list,true);
            VirtualizingStackPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
            var row=new FrameworkElementFactory(typeof(DockPanel));
            string[] fields={"Name","Modified","Kind","Size"};
            for(int i=3;i>0;i--) {
                var t=new FrameworkElementFactory(typeof(TextBlock));
                t.SetValue(DockPanel.DockProperty,System.Windows.Controls.Dock.Right);
                t.SetBinding(VisibilityProperty,new Binding("Visibility"){Source=columns[i]});
                t.SetValue(WidthProperty,widths[i]); t.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
                t.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
                t.SetBinding(TextBlock.TextProperty,new Binding(fields[i]));
                row.AppendChild(t);
            }
            var img=new FrameworkElementFactory(typeof(Image));
            img.SetValue(WidthProperty,16.0); img.SetValue(HeightProperty,16.0); img.SetValue(MarginProperty,new Thickness(1,0,9,0));
            img.SetBinding(Image.SourceProperty,new Binding("Glyph")); row.AppendChild(img);
            var name=new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty,new Binding("DisplayName"));
            name.SetBinding(ToolTipProperty,new Binding("Path"));
            name.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
            name.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center); row.AppendChild(name);
            list.ItemTemplate=new DataTemplate { VisualTree=row };
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(HeightProperty,33.0));
            style.Setters.Add(new Setter(ForegroundProperty,UI.Fg));
            var box=new FrameworkElementFactory(typeof(Border));
            box.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
            box.SetValue(Border.PaddingProperty,new Thickness(9,0,3,0));
            box.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
            box.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            style.Setters.Add(new Setter(TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){ VisualTree=box }));
            style.Setters.Add(new Setter(BackgroundProperty,Brushes.Transparent));
            var hover=new Trigger { Property=IsMouseOverProperty, Value=true };
            hover.Setters.Add(new Setter(BackgroundProperty,UI.Surface)); style.Triggers.Add(hover);
            var selection=new Trigger { Property=ListBoxItem.IsSelectedProperty, Value=true };
            var glow=UI.Accent.Clone(); glow.Opacity=.22;
            selection.Setters.Add(new Setter(BackgroundProperty,glow)); style.Triggers.Add(selection);
            list.ItemContainerStyle=style;
            list.PreviewMouseLeftButtonDown+=BeginFileGesture;
            list.PreviewMouseMove+=DragFiles;
            list.PreviewMouseLeftButtonUp+=EndFileGesture;
            list.LostMouseCapture+=delegate { if(!list.IsMouseCaptureWithin)pressedEntry=null; };
            list.SelectionChanged+=delegate { UpdatePreview(); };
            list.MouseDoubleClick+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ChangedButton==MouseButton.Left && ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem) { e.Handled=true; OpenSelected(); }
            };
            list.PreviewMouseRightButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                var item=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item==null) list.UnselectAll();
                else if(!item.IsSelected) list.SelectedItem=item.Content;
            };
            list.ContextMenu=new ContextMenu();
            list.ContextMenuOpening+=delegate(object sender,ContextMenuEventArgs e) {
                e.Handled=true;
                if(loading||busy)return;
                var anchor=list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as FrameworkElement;
                ShowNativeMenu(Menu(),anchor??list,e);
            };
            return list;
        }
        Entry pressedEntry;
        Point pressPoint;
        bool deferSelection,changedWhileBusy;
        void BeginFileGesture(object sender,MouseButtonEventArgs e){
            pressedEntry=null;
            var row=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(row==null||loading||busy)return;
            UI.Press(row);
            if(e.ClickCount!=1||current==null)return;
            pressPoint=e.GetPosition(list);
            pressedEntry=row.Content as Entry;
            // A plain click should collapse a group only after we know it wasn't a drag.
            deferSelection=row.IsSelected && list.SelectedItems.Count>1 && Keyboard.Modifiers==ModifierKeys.None;
            if(deferSelection){
                list.Focus();
                if(list.CaptureMouse())e.Handled=true;
                else deferSelection=false;
            }
        }
        void EndFileGesture(object sender,MouseButtonEventArgs e){
            var entry=pressedEntry;
            pressedEntry=null;
            if(entry==null||!deferSelection)return;
            list.ReleaseMouseCapture();
            if(list.Items.Contains(entry)){list.UnselectAll();list.SelectedItem=entry;}
            e.Handled=true;
        }
        void DragFiles(object sender,MouseEventArgs e){
            if(pressedEntry==null)return;
            if(e.LeftButton!=MouseButtonState.Pressed||loading||busy||current==null){
                pressedEntry=null;
                if(deferSelection)list.ReleaseMouseCapture();
                return;
            }
            var delta=e.GetPosition(list)-pressPoint;
            if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance &&
               Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            var entry=pressedEntry;
            pressedEntry=null;
            e.Handled=true;
            if(list.IsMouseCaptureWithin)Mouse.Capture(null);
            if(!list.SelectedItems.Contains(entry))return;
            var paths=Selected();
            busy=true;changedWhileBusy=false;
            try{
                FileDrag.Start(paths,entry.Path);
            }catch(Exception error){App.Report(error.Message);}
            finally{
                busy=false;
                if(!closed&&!loading&&changedWhileBusy)Reload();
            }
        }
        void UpdatePreview()
        {
            Commands();
            int n=list.SelectedItems.Count;
            if(!loading)status.Text=filterError??((incomplete?"Parcial · ":"")+list.Items.Count+
                (HasCriteria||filter.Text.Length>0?" de "+rows.Count:"")+" itens"+(n==0?"":"    ·    "+n+" selecionados"));
            preview.Source=null;
            if(pane.Visibility!=Visibility.Visible) return;
            var item=n==1?list.SelectedItem as Entry:null;
            heading.Text=item==null?(n==0?"Selecione um item":n+" selecionados"):item.Name;
            details.Text=item==null?"":item.Kind+"\n"+item.Size+"\n"+item.Modified+"\n\n"+item.Path;
            if(item==null) return;
            try {
                string ext=System.IO.Path.GetExtension(item.Path).ToLowerInvariant();
                if(item.Bytes>0 && item.Bytes<24*1024*1024 && new[]{".jpg",".jpeg",".png",".gif",".bmp"}.Contains(ext)) {
                    using(var stream=File.OpenRead(item.Path)) {
                        var bitmap=new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption=BitmapCacheOption.OnLoad;
                        bitmap.DecodePixelWidth=180; bitmap.StreamSource=stream; bitmap.EndInit(); preview.Source=bitmap;
                    }
                }
            } catch {}
            if(preview.Source==null) preview.Source=item.Glyph;
            preview.Height=preview.Source!=null && preview.Source.Width>32 ? 160 : 36;
        }
        string filterError;
        void Filter()
        {
            var selected=list.SelectedItems.Cast<Entry>().Select(x=>x.Path).ToArray();
            Func<Entry,bool> predicate;
            filterError=null;
            try{predicate=ParseFilter(filter.Text);}
            catch(Exception error){
                if(!(error is FormatException||error is OverflowException))throw;
                filterError="Filtro inválido · Confira campo e valor";predicate=x=>false;
            }
            var today=DateTime.Today;
            var filtered=rows.Where(predicate);
            if(HasCriteria)filtered=filtered.Where(x=>MatchesColumns(x,today));
            var ordered=filtered.OrderByDescending(x=>x.Folder);
            if(sort==0)ordered=descending?ordered.ThenByDescending(x=>x.Name,logical):ordered.ThenBy(x=>x.Name,logical);
            else{
                Func<Entry,IComparable> by=e=>sort==1?(IComparable)e.Date:sort==2?(IComparable)e.Kind:e.Bytes;
                ordered=(descending?ordered.ThenByDescending(by):ordered.ThenBy(by)).ThenBy(x=>x.Name,logical);
            }
            var view=ordered.ToList();
            ShowCriteria();
            for(int i=0;i<4;i++) columns[i].Content=labels[i]+(sort==i?(descending?"  ↓":"  ↑"):"");
            ShowOrder();
            bool focused=list.IsKeyboardFocusWithin;
            list.ItemsSource=view;
            if(selected.Length>0) {
                var paths=new HashSet<string>(selected,StringComparer.Ordinal);
                // A new arrival must never join an existing selection, even after Ctrl+A.
                if(view.Count>0&&view.All(x=>paths.Contains(x.Path)))list.SelectAll();
                else foreach(var entry in view.Where(x=>paths.Contains(x.Path))) list.SelectedItems.Add(entry);
            }
            if(focused&&!list.IsKeyboardFocusWithin)list.Focus();
            UpdatePreview();
        }
        void History(int direction)
        {
            var stack=direction<0?back:forward;
            if(stack.Count>0) Navigate(stack.Peek(),direction);
        }
        void ParentFolder()
        {
            if(computer){Navigate(null,0);return;}
            if(current==null) return;
            var parent=Directory.GetParent(current);
            Navigate(parent==null?Computer:parent.FullName,0);
        }
        void Reload() { if(!loading && !closed)LoadLocation(LocationKey,0,ReadSource.Operation); }
        void ManualRefresh(){
            if(closed)return;
            if(loading){queuedRefresh++;return;}
            LoadLocation(LocationKey,0,ReadSource.Manual);
        }
        // Logical scrolling uses item units. Sample just before replacing ItemsSource,
        // so a movement while enumeration is pending wins over the original position.
        void RefreshView(){
            var scroll=FindScroll(list);
            var old=list.ItemsSource as List<Entry>;
            if(scroll==null||old==null||old.Count==0){Filter();return;}
            double position=scroll.VerticalOffset;
            int top=Math.Min(old.Count-1,(int)position);
            Filter();
            var items=(List<Entry>)list.ItemsSource;
            int index=items.FindIndex(x=>x.Path==old[top].Path);
            if(index<0&&items.Count>0){
                var remaining=new Dictionary<string,int>(StringComparer.Ordinal);
                for(int i=0;i<items.Count;i++)remaining[items[i].Path]=i;
                for(int d=1;d<old.Count;d++){
                    int found;
                    if((top+d<old.Count&&remaining.TryGetValue(old[top+d].Path,out found))||
                       (top>=d&&remaining.TryGetValue(old[top-d].Path,out found))){
                        index=found;break;
                    }
                }
            }
            if(index>=0)scroll.ScrollToVerticalOffset(index+position-Math.Floor(position));
        }
        static ScrollViewer FindScroll(DependencyObject parent){
            if(parent is ScrollViewer)return (ScrollViewer)parent;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var result=FindScroll(VisualTreeHelper.GetChild(parent,i));
                if(result!=null)return result;
            }
            return null;
        }
        static List<Entry> Enumerate(string dir,bool includeHidden,CancellationToken token)
        {
            var result=new List<Entry>();
            foreach(var info in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
                token.ThrowIfCancellationRequested();
                try {
                    if((info.Attributes & FileAttributes.System)!=0 || (!includeHidden && (info.Attributes & FileAttributes.Hidden)!=0)) continue;
                    bool folder=info is DirectoryInfo;
                    string kind=folder?"Pasta":info.Extension.TrimStart('.').ToUpperInvariant();
                    result.Add(new Entry { Path=info.FullName,Name=info.Name,Link=(info.Attributes&FileAttributes.ReparsePoint)!=0,Date=info.LastWriteTime,Folder=folder,Kind=kind==""?"Arquivo":kind,Bytes=folder?-1:((FileInfo)info).Length });
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            return result;
        }
        void Navigate(string dest,int direction){queuedRefresh=0;LoadLocation(dest,direction,ReadSource.Navigation);}
        async void LoadLocation(string dest,int direction,ReadSource source)
        {
            int id=++request;
            string outcome="Discarded";
            TraceRead(id,source,"Requested",dest);
            if(cancel!=null) cancel.Cancel();
            cancel=new CancellationTokenSource();
            var read=cancel;
            CancellationToken token=read.Token;
            // WPF's disabled ListBox template paints a white rectangle during
            // enumeration. Keep the old rows painted until the new rows arrive.
            loading=true; Commands();status.ToolTip=null;status.Text="Carregando…"; refresh.Stop();
            list.IsHitTestVisible=source!=ReadSource.Navigation;
            try {
                if(String.Equals(dest,"Este Computador",StringComparison.OrdinalIgnoreCase)||String.Equals(dest,"Meu Computador",StringComparison.OrdinalIgnoreCase))dest=Computer;
                if(source==ReadSource.Manual||source==ReadSource.Operation)RefreshDrives();
                bool pc=dest==Computer;
                if(!pc)dest=String.IsNullOrWhiteSpace(dest)?null:new DirectoryInfo(dest).FullName;
                var includeHidden=hidden;
                bool tree=recursive&&source!=ReadSource.Navigation&&dest==current&&current!=null;
                searchingTree=tree;
                TreeResult matches=null;
                if(tree){
                    status.Text="Buscando nas subpastas · Esc cancela";
                    matches=await Task.Run(()=>SearchTree(dest,includeHidden,token),token);
                }
                var result=tree?matches.Items:pc?disks:dest==null?home:await Task.Run(()=>Enumerate(dest,includeHidden,token),token);
                if(id!=request||closed)return;
                incomplete=tree&&matches.Incomplete;
                if(incomplete)status.ToolTip="Resultados parciais. Limite de 50.000 itens ou subpastas inacessíveis.";
                recursive=tree;
                bool changing=dest!=LocationKey;
                bool animate=changing&&(current!=null||rows.Count>0);
                if(changing) {
                    if(direction==0) { if(rows.Count>0 || LocationKey!=null) back.Push(LocationKey); forward.Clear(); }
                    if(direction<0) { back.Pop(); forward.Push(LocationKey); }
                    if(direction>0) { forward.Pop(); back.Push(LocationKey); }
                    foreach(var group in criteria)group.Clear();
                    computer=pc;current=pc?null:dest; filter.Clear(); list.UnselectAll();
                }
                rows=result; loading=false;
                // A watcher update only replaces rows. It must not dismiss an address
                // edit, rebuild the drives, or move the reader back to the first item.
                if(source==ReadSource.Navigation){
                    if(address.IsVisible){EndEdit();if(IsActive)list.Focus();}
                    UpdatePath();
                }
                if(changing)Filter();else RefreshView();
                if(!String.IsNullOrEmpty(pendingSelection)){
                    var reveal=list.Items.Cast<Entry>().FirstOrDefault(x=>String.Equals(x.Path,pendingSelection,StringComparison.OrdinalIgnoreCase));
                    if(reveal!=null){list.SelectedItem=reveal;list.ScrollIntoView(reveal);list.Focus();pendingSelection=null;}
                }
                if(changing||watcher==null||watcher.IncludeSubdirectories!=recursive)Watch();
                if(animate)UI.Enter(list,7,145,1,.62);
                if(changing && list.Items.Count>0) list.ScrollIntoView(list.Items[0]);
                outcome="Completed";
            } catch(OperationCanceledException) {}
            catch(Exception err) {
                if(id!=request) return;
                outcome="Failed";
                if(current==null) { rows=computer?disks:home; UpdatePath(); Filter(); }
                status.Text="Não foi possível abrir. "+err.Message;
                status.ToolTip=err.Message;
            } finally {
                if(cancel==read)cancel=null;
                read.Dispose();
                TraceRead(id,source,outcome,dest);
                if(id==request){
                    searchingTree=false;list.IsHitTestVisible=true;loading=false;Commands();
                    if(!closed&&queuedRefresh>0){queuedRefresh--;ManualRefresh();}
                }
            }
        }
        void StopWatching()
        {
            refresh.Stop();
            if(watcher!=null) { watcher.Dispose(); watcher=null; }
        }
        void Watch()
        {
            StopWatching();
            if(current==null) return;
            try {
                watcher=new FileSystemWatcher(current){IncludeSubdirectories=recursive};
                watcher.NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size;
                watcher.Created+=Changed; watcher.Renamed+=Changed; watcher.Deleted+=Changed; watcher.Changed+=Changed;
                watcher.EnableRaisingEvents=true;
            } catch { StopWatching(); }
        }
        void Changed(object sender,FileSystemEventArgs args)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if(sender!=watcher || closed) return;
                if(busy){changedWhileBusy=true;return;}
                refresh.Stop(); refresh.Start();
            }));
        }
        void Launch(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute=true,WorkingDirectory=System.IO.Path.GetDirectoryName(path) }); }
            catch(Exception err) { App.Report(err.Message); }
        }
        internal void OpenHere(string path){Navigate(path,0);}
        void OpenSelected()
        {
            if(loading||busy)return;
            var item=list.SelectedItem as Entry;
            if(item==null) return;
            if(!item.Folder) Launch(item.Path);
            else if(Prefs.NewWindow) App.NewFolderWindow(item.Path); else OpenHere(item.Path);
        }

        internal TaskMenu Menu()
        {
            var context=new TaskMenu();
            Action<string,string,Action,bool> Command=delegate(string caption,string key,Action action,bool enabled){
                if(enabled)context.Add(caption+(key.Length==0?"":"\t"+key),MenuGlyph(caption),action);
            };
            if(loading||busy)return context;
            var entry=list.SelectedItem as Entry;
            if(entry!=null) {
                Command("Abrir","Enter",OpenSelected,true);
                Command(entry.Folder?"Abrir local da pasta":"Abrir local do arquivo","",delegate{OpenLocation(entry);},true);
                if(entry.Folder) Command(Prefs.NewWindow?"Abrir aqui":"Abrir em nova janela","",delegate {
                    if(Prefs.NewWindow) OpenHere(entry.Path); else App.NewFolderWindow(entry.Path);
                },true);
                Command("Copiar caminho","",delegate { try { Clipboard.SetText(entry.Path); } catch(Exception err) { App.Report(err.Message); } },true);
                if(current!=null) {
                    context.Separator();
                    Command("Copiar","Ctrl+C",delegate { Copy(false); },true);
                    Command("Recortar","Ctrl+X",delegate { Copy(true); },true);
                    Command("Compactar em ZIP","",delegate{CompressSelection("zip");},true);
                    Command("Compactar em RAR","",delegate{CompressSelection("rar");},FindRar()!=null);
                    Command("Renomear","F2",Rename,list.SelectedItems.Count==1);
                    Command("Excluir","Del",Recycle,true);
                }
                context.Separator();
            }
            if(current!=null) {
                Command("Nova pasta","Ctrl+Shift+N",delegate { NameDialog(null); },true);
                Command("Colar","Ctrl+V",Paste,true);
            }
            Command("Atualizar","F5",ManualRefresh,true);
            if(current!=null)Command(hidden?"Ocultar itens ocultos":"Mostrar itens ocultos","Ctrl+H",ToggleHidden,true);
            context.Separator();
            if(entry==null&&current==null)Command("Configurações avançadas do sistema","",AdvancedProperties,true);
            Command("Propriedades","Alt+Enter",Properties,true);
            return context;
        }
        static string MenuGlyph(string caption)
        {
            switch(caption){
                case "Abrir": return "\uE8E5";
                case "Abrir aqui": case "Abrir em nova janela": return "\uE8B7";
                case "Copiar caminho": return "\uE8C8";
                case "Abrir local do arquivo": case "Abrir local da pasta": return "\uE838";
                case "Copiar": return "\uE8C8";
                case "Recortar": return "\uE8C6";
                case "Compactar em ZIP": case "Compactar em RAR": return "\uF012";
                case "Renomear": return "\uE8AC";
                case "Excluir": return "\uE74D";
                case "Nova pasta": return "\uE8B7";
                case "Colar": return "\uE77F";
                case "Atualizar": return "\uE72C";
                case "Propriedades": return "\uE946";
                default: return "\uE7C3";
            }
        }
        void ShowNativeMenu(TaskMenu menu,FrameworkElement origin,ContextMenuEventArgs e)
        {
            if(e.CursorLeft==-1 && e.CursorTop==-1)menu.ShowAt(this,origin);
            else menu.ShowAtPointer(this);
        }
        void AttachPlaceMenu(Button button,string path)
        {
            button.ContextMenu=new ContextMenu();
            button.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(Keyboard.Modifiers==ModifierKeys.Alt && (e.Key==Key.System?e.SystemKey:e.Key)==Key.Enter){
                    e.Handled=true;
                    PlaceProperties(path);
                }
            };
            button.ContextMenuOpening+=delegate(object sender,ContextMenuEventArgs e){
                e.Handled=true;
                var menu=new TaskMenu();
                menu.Add("Abrir\tEnter","\uE8E5",delegate{Navigate(path,0);});
                menu.Separator();
                if(path==null||path==Computer)menu.Add("Configurações avançadas do sistema","\uE713",AdvancedProperties);
                menu.Add("Propriedades\tAlt+Enter","\uE946",delegate{PlaceProperties(path);});
                ShowNativeMenu(menu,button,e);
            };
        }
        void PlaceProperties(string path){
            if(path==null||path==Computer)OpenSystemProperties();
            else OpenProperties(path);
        }
        void Properties()
        {
            var entry=list.SelectedItem as Entry;
            if(entry!=null)OpenProperties(entry.Path);
            else if(current!=null)OpenProperties(current);
            else OpenSystemProperties();
        }
        void OpenProperties(string path)
        {
            try{
                if(!File.Exists(path)&&!Directory.Exists(path))throw new IOException("O item não está disponível.");
                var owner=new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if(!SHObjectProperties(owner,2,path,null))throw new IOException("O Windows não conseguiu abrir as propriedades.");
            }catch(Exception err){App.Report(err.Message);}
        }
        static void OpenSystemProperties()
        {
            try{Process.Start(new ProcessStartInfo("ms-settings:about"){UseShellExecute=true});}
            catch{AdvancedProperties();}
        }
        static void AdvancedProperties()
        {
            try{Process.Start(System.IO.Path.Combine(Environment.SystemDirectory,"SystemPropertiesAdvanced.exe"));}
            catch(Exception err){App.Report(err.Message);}
        }
        void Rename()
        {
            if(current!=null && list.SelectedItems.Count==1) NameDialog(list.SelectedItem as Entry);
        }
        void NameDialog(Entry entry)
        {
            if(current==null || loading || busy) return;
            string parent=entry==null?current:System.IO.Path.GetDirectoryName(entry.Path);
            var dlg=new Window { Owner=this, Background=UI.Bg, Foreground=UI.Fg, Width=420, SizeToContent=SizeToContent.Height,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Title=entry==null?"Nova pasta":"Renomear",ResizeMode=ResizeMode.NoResize };
            var stack=new StackPanel { Margin=new Thickness(20) }; dlg.Content=stack;
            var field=new TextBox { Text=entry==null?"Nova pasta":entry.Name,Padding=new Thickness(9),Margin=new Thickness(0,5,0,15) };
            stack.Children.Add(UI.Text("Nome",13)); stack.Children.Add(field);
            var panel=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right };
            stack.Children.Add(panel);
            var dismiss=ActionButton("Cancelar","Cancelar",delegate { dlg.Close(); });
            dismiss.IsCancel=true; panel.Children.Add(dismiss);
            var submit=ActionButton(entry==null?"Criar":"Salvar","Confirmar",delegate {
                try {
                    string title=field.Text;
                    if(String.IsNullOrWhiteSpace(title) || title.EndsWith(".") || title.EndsWith(" ") || title.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0)
                        throw new IOException("Escolha um nome válido.");
                    string path=System.IO.Path.Combine(parent,title);
                    if(entry==null) {
                        if(Directory.Exists(path) || File.Exists(path)) throw new IOException("Esse nome já existe.");
                        Directory.CreateDirectory(path);
                    } else if(entry.Path!=path) {
                        if(entry.Folder) Directory.Move(entry.Path,path); else File.Move(entry.Path,path);
                    }
                    dlg.DialogResult=true;
                } catch(Exception err) { MessageBox.Show(dlg,err.Message,dlg.Title); }
            });
            submit.IsDefault=true; panel.Children.Add(submit);
            dlg.Loaded+=delegate {
                field.Focus(); field.Select(0,entry!=null&&!entry.Folder ? System.IO.Path.GetFileNameWithoutExtension(entry.Name).Length : field.Text.Length);
            };
            UI.Chrome(dlg);
            if(dlg.ShowDialog()==true) Reload();
        }
        string[] Selected()
        {
            var chosen=list.SelectedItems.Cast<Entry>().ToArray();
            if(!recursive||chosen.Length<2)return chosen.Select(x=>x.Path).ToArray();
            // A selected folder already carries its descendants in a shell operation.
            var parents=new HashSet<string>(chosen.Where(x=>x.Folder).Select(x=>x.Path),StringComparer.Ordinal);
            return chosen.Where(x=>{
                for(string p=System.IO.Path.GetDirectoryName(x.Path);!String.IsNullOrEmpty(p)&&p!=current;
                    p=System.IO.Path.GetDirectoryName(p))if(parents.Contains(p))return false;
                return true;
            }).Select(x=>x.Path).ToArray();
        }
        void Copy(bool cut)
        {
            if(loading || busy || current==null || list.SelectedItems.Count==0) return;
            try {
                var data=new DataObject();
                var files=new StringCollection(); files.AddRange(Selected()); data.SetFileDropList(files);
                data.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(cut?2:1)));
                Clipboard.SetDataObject(data,true);
                status.Text=files.Count+" itens na área de transferência";
            } catch(Exception err) { App.Report(err.Message); }
        }

        static string ShortcutTarget(string path)
        {
            if(!String.Equals(Path.GetExtension(path),".lnk",StringComparison.OrdinalIgnoreCase))return path;
            dynamic shell=null,shortcut=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                shortcut=shell.CreateShortcut(path);
                string target=shortcut.TargetPath;
                return String.IsNullOrWhiteSpace(target)?path:Environment.ExpandEnvironmentVariables(target);
            }finally{
                if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
        void OpenLocation(Entry entry)
        {
            try{
                string target=ShortcutTarget(entry.Path);
                if(!File.Exists(target)&&!Directory.Exists(target))throw new IOException("O destino do item não está disponível.");
                string folder=Directory.Exists(target)?(Directory.GetParent(target)==null?target:Directory.GetParent(target).FullName):Path.GetDirectoryName(target);
                if(String.IsNullOrEmpty(folder))throw new IOException("O item não possui uma pasta local.");
                foreach(var group in criteria)group.Clear();
                filter.Clear();recursive=false;pendingSelection=target;
                Navigate(folder,0);
            }catch(Exception error){App.Report(error.Message);}
        }

        static string ArchiveTarget(string folder,string[] files,string extension)
        {
            string stem="Compactado";
            if(files.Length==1){
                string path=files[0].TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                stem=Directory.Exists(path)?Path.GetFileName(path):Path.GetFileNameWithoutExtension(path);
                if(String.IsNullOrWhiteSpace(stem))stem=Path.GetFileName(path);
            }
            string target=Path.Combine(folder,stem+"."+extension);
            for(int i=2;File.Exists(target)||Directory.Exists(target);i++)target=Path.Combine(folder,stem+" ("+i+")."+extension);
            return target;
        }
        static void AddZipEntry(ZipArchive archive,string path,string name)
        {
            var attributes=File.GetAttributes(path);
            name=name.Replace('\\','/');
            if((attributes&FileAttributes.Directory)!=0){
                string prefix=name.TrimEnd('/')+"/";
                archive.CreateEntry(prefix);
                if((attributes&FileAttributes.ReparsePoint)!=0)return;
                foreach(var child in new DirectoryInfo(path).EnumerateFileSystemInfos())
                    AddZipEntry(archive,child.FullName,prefix+child.Name);
                return;
            }
            var entry=archive.CreateEntry(name,CompressionLevel.Optimal);
            DateTime modified=File.GetLastWriteTime(path);
            if(modified.Year>=1980&&modified.Year<=2107)entry.LastWriteTime=modified;
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,FileOptions.SequentialScan))
            using(var output=entry.Open())input.CopyTo(output,81920);
        }
        static void CreateZip(string[] files,string target)
        {
            string temp=target+"."+Process.GetCurrentProcess().Id+".tmp";
            try{
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                using(var archive=new ZipArchive(stream,ZipArchiveMode.Create,false))
                    foreach(string path in files){
                        if(String.IsNullOrWhiteSpace(path)||(!File.Exists(path)&&!Directory.Exists(path)))
                            throw new IOException("Um item selecionado não está mais disponível.");
                        AddZipEntry(archive,path,Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)));
                    }
                File.Move(temp,target);
            }finally{try{File.Delete(temp);}catch{}}
        }
        static string FindRar()
        {
            var paths=new List<string>();
            foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})
                if(!String.IsNullOrEmpty(root))paths.Add(Path.Combine(root,"WinRAR","Rar.exe"));
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})try{
                using(var key=hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\WinRAR.exe")){
                    string gui=key==null?null:key.GetValue("") as string;
                    if(!String.IsNullOrEmpty(gui))paths.Add(Path.Combine(Path.GetDirectoryName(gui),"Rar.exe"));
                }
            }catch{}
            return paths.FirstOrDefault(File.Exists);
        }
        static string Quote(string value){return "\""+value.Replace("\"","\"\"")+"\"";}
        static void CreateRar(string[] files,string target)
        {
            string rar=FindRar();
            if(rar==null)throw new IOException("Instale o WinRAR para criar arquivos RAR.");
            string args="a -idq -ep1 -r "+Quote(target)+" "+String.Join(" ",files.Select(Quote));
            try{
                using(var process=Process.Start(new ProcessStartInfo(rar,args){UseShellExecute=false,CreateNoWindow=true})){
                    if(process==null||!process.WaitForExit(24*60*60*1000)||process.ExitCode!=0)
                        throw new IOException("O WinRAR não concluiu a compactação.");
                }
                if(!File.Exists(target))throw new IOException("O arquivo RAR não foi criado.");
            }catch{try{File.Delete(target);}catch{}throw;}
        }
        async void CompressSelection(string format)
        {
            if(current==null||loading||busy||list.SelectedItems.Count==0)return;
            string[] files=Selected();
            string target=ArchiveTarget(current,files,format);
            busy=true;changedWhileBusy=false;Commands();status.Text="Compactando "+files.Length+" itens em "+format.ToUpperInvariant()+"…";
            try{
                await Task.Run(()=>{if(format=="rar")CreateRar(files,target);else {CreateZip(files,target);}});
                status.Text="Criado "+Path.GetFileName(target);
            }catch(Exception error){App.Report("Não foi possível criar o ZIP. "+error.Message);}
            finally{
                busy=false;Commands();
                if(!closed){if(loading)queuedRefresh++;else Reload();}
            }
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ShellOperation {
            public IntPtr hwnd;
            public uint op;
            public IntPtr from,to;
            public ushort flags;
            public int aborted;
            public IntPtr mappings,title;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SHFileOperation(ref ShellOperation op);
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();

        // Delegate confirmation, collisions and recycle-bin fallback to the Windows shell.
        const ushort AllowUndo=0x40, WarnPermanent=0x4000;
        sealed class ShellResult { public int Error,Aborted; }
        static Task<ShellResult> ShellTransfer(uint action,string[] files,string destination,ushort flags,IntPtr owner)
        {
            var completion=new TaskCompletionSource<ShellResult>();
            var worker=new Thread(new ThreadStart(delegate{
                var op=new ShellOperation { hwnd=owner,op=action,flags=flags };
                try{
                    foreach(string path in files) {
                        if(String.IsNullOrEmpty(path) || path.IndexOfAny(new[]{'*','?','\0'})>=0 || !System.IO.Path.IsPathRooted(path) ||
                            (!File.Exists(path) && !Directory.Exists(path)) || Directory.GetParent(path)==null)
                            throw new IOException("Caminho inválido para esta operação.");
                    }
                    // Same-directory copies should become siblings with a new name.
                    if(action==2 && files.All(p=>String.Equals(Directory.GetParent(p).FullName,destination,StringComparison.OrdinalIgnoreCase)))
                        op.flags|=8;
                    op.from=Marshal.StringToHGlobalUni(String.Join("\0",files)+"\0");
                    if(action!=3)op.to=Marshal.StringToHGlobalUni(destination+"\0");
                    int error=SHFileOperation(ref op);
                    completion.SetResult(new ShellResult{Error=error,Aborted=op.aborted});
                }catch(Exception error){completion.SetException(error);}
                finally{Marshal.FreeHGlobal(op.from);Marshal.FreeHGlobal(op.to);}
            })){IsBackground=true,Name="Winjoshzeld • operação de arquivos"};
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return completion.Task;
        }
        async Task<bool> Operate(uint action,string[] files,bool permanent=false)
        {
            if(busy || loading || current==null || files.Length==0)return false;
            string destination=current;
            ushort flags=AllowUndo;
            // Ask the shell to warn before irreversible deletion, including on volumes without a bin.
            if(action==3)flags=permanent?WarnPermanent:(ushort)(AllowUndo|WarnPermanent);
            busy=true;changedWhileBusy=false;Commands();
            status.Text=action==3?"Exclusão em andamento no Windows…":"Operação de arquivos em andamento no Windows…";
            try{
                var result=await ShellTransfer(action,files,destination,flags,new System.Windows.Interop.WindowInteropHelper(this).Handle);
                if(result.Error!=0 && result.Aborted==0)App.Report("O Windows não concluiu a operação. Código "+result.Error+".");
                return result.Error==0 && result.Aborted==0;
            }catch(Exception err){App.Report(err.Message);return false;}
            finally{
                busy=false;Commands();
                if(!closed){if(loading)queuedRefresh++;else Reload();}
            }
        }
        async void Paste()
        {
            if(current==null || busy || loading) return;
            try {
                uint seq=GetClipboardSequenceNumber();
                if(!Clipboard.ContainsFileDropList()) return;
                var files=Clipboard.GetFileDropList().Cast<string>().ToArray();
                var effect=Clipboard.GetData("Preferred DropEffect") as MemoryStream;
                bool move=effect!=null && effect.Length>=4 && BitConverter.ToInt32(effect.ToArray(),0)==2;
                if(await Operate(move?1u:2u,files) && move && seq==GetClipboardSequenceNumber()) Clipboard.Clear();
            } catch(Exception err) { App.Report(err.Message); }
        }
        void Recycle(){DeleteSelection(false);}
        async void DeleteSelection(bool permanent)
        {
            if(current==null||loading||busy||list.SelectedItems.Count==0)return;
            await Operate(3,Selected(),permanent);
        }
        void Keys(object sender,KeyEventArgs e)
        {
            var mods=Keyboard.Modifiers;
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(mods==ModifierKeys.None&&key==Key.Escape&&!address.IsKeyboardFocusWithin&&
                (recursive||HasCriteria||filter.Text.Length>0)){
                ClearFilters();list.Focus();e.Handled=true;return;
            }
            if(mods==ModifierKeys.None && key==Key.F5){
                e.Handled=true;
                if(!e.IsRepeat)ManualRefresh();
                return;
            }
            if(mods==ModifierKeys.Control && key==Key.L) EditAddress();
            else if(mods==ModifierKeys.Control && key==Key.F) { filter.Focus(); filter.SelectAll(); }
            else if(address.IsKeyboardFocusWithin || filter.IsKeyboardFocusWithin) return;
            else if(loading&&list.IsKeyboardFocusWithin&&key!=Key.Tab) { e.Handled=true;return; }
            else if(key==Key.Delete&&(mods==ModifierKeys.None||mods==ModifierKeys.Shift)){
                if(crumbs.IsKeyboardFocusWithin||places.Values.Any(b=>b.IsKeyboardFocusWithin))return;
                e.Handled=true;
                if(!e.IsRepeat)DeleteSelection(mods==ModifierKeys.Shift);
            }
            else if(mods==ModifierKeys.Alt && key==Key.Left) History(-1);
            else if(mods==ModifierKeys.Alt && key==Key.Right) History(1);
            else if(mods==ModifierKeys.Alt && key==Key.Up) ParentFolder();
            else if(mods==ModifierKeys.Alt && key==Key.P) TogglePane();
            else if(mods==ModifierKeys.Alt && key==Key.Enter) {
                if(crumbs.IsKeyboardFocusWithin || places.Values.Any(b=>b.IsKeyboardFocusWithin))return;
                if(systemButton.IsKeyboardFocusWithin)OpenSystemProperties();else Properties();
            }
            else if(mods==ModifierKeys.Control && key==Key.H) ToggleHidden();
            else if(mods==ModifierKeys.Control && key==Key.N) App.NewFolderWindow(LocationKey);
            else if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.N) NameDialog(null);
            else if(mods==ModifierKeys.Control && key==Key.C) Copy(false);
            else if(mods==ModifierKeys.Control && key==Key.X) Copy(true);
            else if(mods==ModifierKeys.Control && key==Key.V) Paste();
            else if(mods==ModifierKeys.Control && key==Key.A) { list.Focus();list.SelectAll(); }
            else if(mods!=ModifierKeys.None) return;
            else if(key==Key.F2) Rename();
            else if(key==Key.Back) ParentFolder();
            else if(key==Key.Enter && list.IsKeyboardFocusWithin) OpenSelected();
            else return;
            e.Handled=true;
        }
    }
}
