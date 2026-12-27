using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Winjoshzeld
{
    internal class Launcher : Window
    {
        // Ask the shell for the installed apps, including packaged applications.
        // Only retain strings and frozen icons, never apartment-bound COM objects.
        sealed class Entry
        {
            public string Name, Id, Key, Category, Target;
            public ImageSource Image;
            public int Index;
        }

        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IImageFactory
        {
            [PreserveSig] int GetImage(Size32 size, uint flags, out IntPtr image);
        }
        [StructLayout(LayoutKind.Sequential)] struct Size32 { public int X, Y; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out IImageFactory factory);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr image);
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] [return:MarshalAs(UnmanagedType.U1)]
        static extern bool SetSuspendState(byte hibernate, byte force, byte disableWake);

        internal static ImageSource GetIcon(string id)
        {
            Guid iid = typeof(IImageFactory).GUID;
            IImageFactory factory = null;
            IntPtr bmp = IntPtr.Zero;
            try
            {
                if (SHCreateItemFromParsingName(@"shell:AppsFolder\" + id, IntPtr.Zero, ref iid, out factory) == 0 &&
                    factory.GetImage(new Size32 { X=48, Y=48 }, 4, out bmp) == 0 && bmp != IntPtr.Zero)
                {
                    var image = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                    return image;
                }
            }
            catch (Exception) { }
            finally
            {
                if (bmp != IntPtr.Zero) DeleteObject(bmp);
                Release(factory);
            }
            return null;
        }

        static void Release(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }
        static object Call(object instance, string name, params object[] args)
        {
            return instance.GetType().InvokeMember(name, BindingFlags.GetProperty | BindingFlags.InvokeMethod,
                                                    null, instance, args);
        }
        static string KeyOf(string value)
        {
            return new string(value.ToLowerInvariant().Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        }

        static readonly string[] categories = { "Aplicativos", "Produtividade", "Jogos", "Multimídia", "Desenvolvimento", "Sistema" };
        static readonly string[][] hints = {
            new string[0],
            new [] {"office", "word", "excel", "outlook", "powerpoint", "paint", "calculadora", "notas", "adobe", "reader", "captura", "onenote", "document"},
            new [] {"steam", "xbox", "roblox", "game", "jogo", "epic", "torchlight", "battle.net", "minecraft", "ubisoft"},
            new [] {"fotos", "photos", "spotify", "musica", "audacity", "multimidia", "video", "camera", "vlc", "discord", "media", "premiere", "gravador"},
            new [] {"studio", "python", "git ", "node.js", "powershell", "terminal", "codigo", "code", "fiddler", "docker", "sdk", "wsl"},
            new [] {"windows", "sistema", "configurac", "disco", "dispositiv", "seguranca", "painel", "gerencia", "controle", "instala", "tarefa", "recursos", "uninstall"}
        };
        static string CategoryOf(string key)
        {
            for (int n=1; n<hints.Length; ++n) if (hints[n].Any(key.Contains)) return categories[n];
            return categories[0];
        }

        // Resolve the original item again on launch. Shell verbs preserve shortcut
        // arguments even when several apps use the same interpreter or executable.
        static List<Entry> Apps(Entry launch)
        {
            var result = new List<Entry>();
            object shell = null, folder = null, items = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
                folder = Call(shell, "NameSpace", "shell:AppsFolder");
                items = Call(folder, "Items");
                int count = Convert.ToInt32(Call(items, "Count"));
                for (int n=0; n<count; n++)
                {
                    int i = launch == null ? n : (n + launch.Index) % count;
                    object item = null;
                    try
                    {
                        item = Call(items, "Item", i);
                        var id = (string)Call(item, "Path");
                        var name = (string)Call(item, "Name");
                        if (String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(id)) continue;
                        if (launch != null)
                        {
                            if (launch.Id != id || (launch.Name != null && launch.Name != name)) continue;
                            item.GetType().InvokeMember("InvokeVerb", BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding,
                                null, item, new object[] { Type.Missing });
                            return result;
                        }
                        var key = KeyOf(name);
                        if (id == "Microsoft.Windows.Explorer" || key.StartsWith("rustyfiles") ||
                            key.StartsWith("winjoshzeld") || key.StartsWith("uninstall ") ||
                            key.StartsWith("desinstalar ") || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                        string target=null;
                        try{target=Call(item,"ExtendedProperty","System.Link.TargetParsingPath") as string;}catch{}
                        result.Add(new Entry { Name=name, Key=key, Id=id, Category=CategoryOf(key), Index=i,Target=target });
                    }
                    catch (Exception) { if (launch != null) throw; }
                    finally { Release(item); }
                }
                if (launch != null) throw new InvalidOperationException("Aplicativo indisponível. Abra o menu novamente.");
            }
            finally { Release(items); Release(folder); Release(shell); }
            return result.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static List<Entry> catalog;
        internal static void StartPinned(string id){
            Apps(new Entry{Id=id,Index=0,Name=null});
        }
        internal static BarPin MatchPin(BarPin pin){
            if(pin==null||catalog==null)return pin;
            var entry=catalog.FirstOrDefault(e=>String.Equals(e.Id,pin.Id,StringComparison.OrdinalIgnoreCase));
            if(entry==null&&!String.IsNullOrEmpty(pin.Exe)){
                var matches=catalog.Where(e=>String.Equals(e.Target,pin.Exe,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                if(matches.Length==1)entry=matches[0];
            }
            if(entry==null)return pin;
            return new BarPin{Name=entry.Name,Id=entry.Id,Exe=pin.Exe,Icon=entry.Image};
        }
        static DateTime refreshed;
        static bool pending;
        static event Action Updated;
        static readonly string[] favorites = { "arquivos", "microsoft edge", "configuracoes", "calculadora", "bloco de notas",
            "microsoft store", "paint", "fotos", "discord", "steam", "spotify", "terminal", "xbox", "outlook", "firefox", "google chrome" };
        internal static void LoadCatalog()
        {
            if (pending || (catalog != null && DateTime.UtcNow - refreshed < TimeSpan.FromMinutes(3))) return;
            pending = true;
            var dispatcher = Application.Current.Dispatcher;
            var worker = new Thread(delegate()
            {
                List<Entry> result = null;
                try
                {
                    result = Apps(null);
                    // Publish the visible shortcuts first. Fetch the less common icons
                    // on the STA worker without causing a second layout or losing focus.
                    var top = new HashSet<Entry>(result.Where(e => favorites.Contains(e.Key)));
                    foreach (var group in result.GroupBy(e=>e.Category)) top.UnionWith(group.Take(4));
                    foreach (var e in top) e.Image = GetIcon(e.Id);
                }
                catch (Exception) { result = null; }
                if (dispatcher.HasShutdownStarted) return;
                dispatcher.BeginInvoke(new Action(delegate {
                    pending = false;
                    if (result != null && result.Count != 0) { catalog = result; refreshed = DateTime.UtcNow; }
                    if (Updated != null) Updated();
                }));
                if (result == null) return;
                foreach (var entry in result)
                {
                    if (dispatcher.HasShutdownStarted) return;
                    if (entry.Image!=null) continue;
                    var icon=GetIcon(entry.Id);
                    if (icon==null) continue;
                    dispatcher.BeginInvoke(new Action(delegate {
                        entry.Image=icon;
                        if (IconReady!=null) IconReady(entry);
                    }));
                }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        static event Action<Entry> IconReady;
        readonly Dictionary<Entry,List<Grid>> waiting=new Dictionary<Entry,List<Grid>>();
        void OnIcon(Entry entry)
        {
            List<Grid> holders;
            if (!waiting.TryGetValue(entry,out holders)) return;
            foreach (var holder in holders)
            {
                holder.Children.Clear();
                holder.Children.Add(new Image { Source=entry.Image });
            }
            waiting.Remove(entry);
        }

        readonly TextBox search = new TextBox();
        readonly ScrollViewer scroll = new ScrollViewer { HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto, Margin=new Thickness(36,30,36,30) };
        readonly StackPanel content = new StackPanel();
        readonly Grid footer = new Grid { Margin=new Thickness(18,6,18,6) };
        readonly Entry files = new Entry {Id="@files", Name="Arquivos", Key="arquivos explorador de arquivos winjoshzeld", Category="Produtividade"};
        readonly string pinFile = Path.Combine(Prefs.Dir, "fixados.txt");
        readonly bool zonai = Prefs.Theme == "Zonai";
        readonly Grid body = new Grid();
        FrameworkElement seal;
        Entry first;
        List<string> pins;
        bool alphabetical;
        string category;
        int columns = 8;

        internal Action ReturnFocus;
        internal void Dismiss(){
            // Close first. Restoring focus while this topmost window is still
            // active lets WPF reclaim it during the close transition.
            bool explicitDismiss=IsActive;
            var restore=explicitDismiss?ReturnFocus:null;ReturnFocus=null;
            Close();
            if(restore!=null)restore();
        }
        public Launcher(bool focusSearch)
        {
            files.Image=UI.Emblem();
            Title = "Iniciar · Winjoshzeld";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            AllowsTransparency=true;
            Background = Brushes.Transparent;
            Width = Math.Min(832, SystemParameters.WorkArea.Width - 16);
            Height = Math.Min(856, SystemParameters.WorkArea.Height - 40);
            UseLayoutRounding = true;
            var layout = new DockPanel();
            Content = new Border { Background=UI.Bg,BorderThickness=new Thickness(1), BorderBrush=UI.Gold, Child=layout };
            var header = new Grid { Margin=new Thickness(26,14,26,12), Height=38 };
            header.Children.Add(new Border { Background=UI.Surface, BorderBrush=UI.Accent, BorderThickness=new Thickness(1),
                CornerRadius=zonai ? new CornerRadius(16,3,16,3) : new CornerRadius(7,15,7,15) });
            var waves = UI.Art("busca");
            waves.IsHitTestVisible = false;
            header.Children.Add(waves);
            var icon = UI.Text("\uE721", 16);
            icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
            icon.Foreground = UI.Accent;
            icon.Margin = new Thickness(15,0,0,0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(icon);
            search.Margin = new Thickness(39,1,148,1);
            search.Background = Brushes.Transparent;
            search.Foreground = UI.Fg;
            search.BorderThickness = new Thickness(0);
            search.VerticalContentAlignment = VerticalAlignment.Center;
            search.FontSize = 14;
            search.CaretBrush = UI.Accent;
            AutomationProperties.SetName(search, "Pesquisar aplicativos");
            AutomationProperties.SetAutomationId(search,"Launcher.Search");
            header.Children.Add(search);
            var hint = UI.Text("Pesquisar aplicativos",14);
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.IsHitTestVisible = false;
            hint.Foreground = UI.Muted;
            hint.Margin = new Thickness(47,0,0,0);
            header.Children.Add(hint);
            header.MouseLeftButtonDown += delegate { search.Focus(); };
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);
            DockPanel.SetDock(footer, Dock.Bottom);
            footer.Height=39;
            layout.Children.Add(footer);
            DrawFooter();
            var mural = UI.Art("vigilia");
            mural.Opacity = zonai ? .95 : .86;
            mural.IsHitTestVisible = false;
            body.Children.Add(mural);
            scroll.Content = content;
            body.Children.Add(scroll);
            layout.Children.Add(body);
            search.TextChanged += delegate {
                hint.Visibility = search.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
                Redraw();
            };
            search.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Enter && first != null) { e.Handled=true; Open(first); }
                if (e.Key == Key.Down) { e.Handled=true; search.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); }
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key==Key.Escape) {
                    if (search.Text.Length > 0) { search.Clear(); category=null; Redraw(); search.Focus(); }
                    else if (category!=null) { category=null; Redraw(); }
                    else Dismiss();
                    e.Handled=true;
                }
            };
            try { if (File.Exists(pinFile)) pins = File.ReadAllLines(pinFile).ToList(); }
            catch (IOException) { }
            Loaded += delegate {
                columns = ColumnCount();
                Updated += Redraw;
                IconReady += OnIcon;
                LoadCatalog();
                Redraw();
                if (focusSearch) search.Focus();
                else Keyboard.Focus(search);
            };
            Closed += delegate { Updated -= Redraw; IconReady -= OnIcon; };
            SizeChanged += delegate {
                if (IsLoaded && columns != ColumnCount()) { columns=ColumnCount(); Redraw(); }
            };
        }
        int ColumnCount() { return Math.Max(3, Math.Min(8,(int)((ActualWidth-92)/90))); }
        void Open(Entry entry)
        {
            Close();
            try
            {
                if (entry == files) App.OpenFolder(null);
                else if (Path.IsPathRooted(entry.Id) && Directory.Exists(entry.Id)) App.OpenFolder(entry.Id);
                else Apps(entry);
            }
            catch (Exception e) { refreshed = DateTime.MinValue; App.Report(e.GetBaseException().Message); }
        }

        TextBlock Heading(string title)
        {
            var label = UI.Text(title,20);
            label.Foreground=UI.Gold;
            label.FontWeight=FontWeights.SemiBold;
            if (zonai) label.FontFamily = new FontFamily("Cambria");
            label.Margin=new Thickness(12,7,0,7);
            return label;
        }
        void Header(string title, string action, Action handler)
        {
            var row = new Grid { Margin = new Thickness(0,0,5,4) };
            row.Children.Add(Heading(title));
            if (handler != null)
            {
                var toggle = UI.Button(action,handler);
                toggle.HorizontalAlignment=HorizontalAlignment.Right;
                row.Children.Add(toggle);
            }
            content.Children.Add(row);
        }
        void Redraw()
        {
            if (seal != null && seal.Parent is Grid) ((Grid)seal.Parent).Children.Remove(seal);
            content.Children.Clear();
            waiting.Clear();
            scroll.ScrollToHome();
            first=null;
            var apps = new List<Entry> { files };
            if (catalog!=null) apps.AddRange(catalog);
            var pinned = pins == null
                ? favorites.Select(f=>apps.FirstOrDefault(a=>a.Key==f || (a==files && f=="arquivos"))).Where(e=>e!=null).Take(12).ToList()
                : pins.Select(id=>apps.FirstOrDefault(a=>a.Id==id)).Where(e=>e!=null).ToList();
            string q=KeyOf(search.Text.Trim());
            if (q.Length!=0)
            {
                var matches=apps.Where(a=>a.Key.Contains(q)).OrderBy(a=>!a.Key.StartsWith(q)).ThenBy(a=>a.Name).ToList();
                Header("Resultados · " + matches.Count, "Limpar", delegate { search.Clear(); search.Focus(); });
                AddApps(matches,pinned);
                if(matches.Count==0 && catalog!=null) content.Children.Add(UI.Text("Nenhum aplicativo encontrado.",14));
            }
            else if (category != null)
            {
                Header(category, "Voltar", delegate { category=null; Redraw(); });
                AddApps(apps.Where(a=>a.Category==category).ToList(),pinned);
            }
            else
            {
                if (!alphabetical && pinned.Count!=0) { Header("Fixados",null,null); AddApps(pinned,pinned); }
                Header("Todos", alphabetical?"Por categoria":"Ordem alfabética",delegate { alphabetical=!alphabetical; Redraw(); });
                if (alphabetical) AddApps(apps.OrderBy(a=>a.Name).ToList(),pinned);
                else
                {
                    var groups = new UniformGrid { Columns = columns/2 };
                    content.Children.Add(groups);
                    foreach (var section in categories)
                    {
                        var subset = apps.Where(a=>a.Category==section).ToList();
                        if (subset.Count==0) continue;
                        string current=section;
                        var card=new StackPanel { Margin=new Thickness(6,3,6,10) };
                        var box=UI.Panel();
                        var tint=UI.Surface.Clone();
                        tint.Opacity=.54;
                        box.Background=tint;
                        box.Padding=new Thickness(4);
                        var preview=new UniformGrid { Columns=2, Rows=2 };
                        foreach(var item in subset.Take(4)) preview.Children.Add(Tile(item,pinned,false));
                        box.Child=preview;
                        card.Children.Add(box);
                        var more=UI.Button(current+"  ›", delegate { category=current; Redraw(); UI.Enter(content); });
                        more.Background=Brushes.Transparent;
                        more.BorderThickness=new Thickness(0);
                        more.FontSize=12;
                        more.Padding=new Thickness(1,5,1,5);
                        card.Children.Add(more);
                        groups.Children.Add(card);
                    }
                }
            }
            if (catalog==null) content.Children.Add(UI.Text(pending ? "Carregando aplicativos…" : "Catálogo indisponível. Reabra o menu para tentar novamente.",13));
        }
        void AddApps(List<Entry> list,List<Entry> pinned)
        {
            var grid = new UniformGrid { Columns=columns };
            foreach(var e in list) grid.Children.Add(Tile(e,pinned,true));
            content.Children.Add(grid);
        }
        Button Tile(Entry e, List<Entry> pinned, bool label)
        {
            if (first==null) first=e;
            var b=UI.Button("",delegate { Open(e); });
            b.ToolTip=e.Name;
            AutomationProperties.SetName(b,e.Name);
            b.Margin=b.Padding=b.BorderThickness=new Thickness(0);
            b.Height=label ? 82 : 57;
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Background=Brushes.Transparent;
            var g=new Grid();
            var center = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
            var pic=new Grid();
            if (e.Image!=null) pic.Children.Add(new Image { Source=e.Image });
            else {
                var letter=UI.Text(e==files ? "\uE8B7" : e.Name.Substring(0,1).ToUpperInvariant(),22);
                if (e==files) letter.FontFamily=new FontFamily("Segoe MDL2 Assets");
                letter.Foreground=UI.Accent;
                letter.TextAlignment=TextAlignment.Center;
                pic.Children.Add(letter);
                List<Grid> holders;
                if (!waiting.TryGetValue(e,out holders)) waiting[e]=holders=new List<Grid>();
                holders.Add(pic);
            }
            pic.Width=pic.Height=32;
            var lift=new TranslateTransform();
            pic.RenderTransform=lift;
            center.Children.Add(pic);
            if (label) {
                var text=UI.Text(e.Name,11.5);
                text.TextAlignment=TextAlignment.Center;
                text.TextWrapping=TextWrapping.Wrap;
                text.TextTrimming=TextTrimming.CharacterEllipsis;
                text.Margin=new Thickness(2,6,2,0);
                text.Height=31;
                center.Children.Add(text);
            }
            g.Children.Add(center);
            b.Content=g;
            b.MouseEnter+=delegate {
                if (seal==null) { seal=UI.Art("selo"); seal.IsHitTestVisible=false; seal.Opacity=.72; }
                if (seal.Parent is Grid) ((Grid)seal.Parent).Children.Remove(seal);
                seal.Height=seal.Width=label?80:53;
                g.Children.Insert(0,seal);
                if (Prefs.Lift && Prefs.Motion && SystemParameters.ClientAreaAnimation)
                    lift.BeginAnimation(TranslateTransform.YProperty,UI.Timed(new DoubleAnimation(-4, TimeSpan.FromMilliseconds(120))));
            };
            b.MouseLeave+=delegate {
                if (seal!=null && seal.Parent==g) g.Children.Remove(seal);
                if (lift.HasAnimatedProperties)
                    lift.BeginAnimation(TranslateTransform.YProperty,UI.Timed(new DoubleAnimation(0,TimeSpan.FromMilliseconds(120))));
            };
            var popup = UI.Menu();
            var pin=new MenuItem { Header=pinned.Contains(e) ? "Desafixar do Iniciar" : "Fixar no Iniciar", Icon=UI.Glyph("\uE80F",16) };
            pin.Click+=delegate {
                var ids=pinned.Select(a=>a.Id).ToList();
                if (!ids.Remove(e.Id)) ids.Add(e.Id);
                try { File.WriteAllLines(pinFile,ids); pins=ids; Redraw(); }
                catch(Exception problem) { App.Report(problem.Message); }
            };
            popup.Items.Add(pin);
            if(e!=files){
                var target=new BarPin{Id=e.Id,Exe=e.Target,Name=e.Name,Icon=e.Image};
                var bar=new MenuItem();
                Action refresh=delegate{
                    bool fixedHere=BarPins.Find(target)!=null;
                    bar.Header=fixedHere?"Desafixar da barra de tarefas":"Fixar na barra de tarefas";
                    bar.Icon=UI.Glyph(fixedHere?"\uE77A":"\uE718",16);
                };
                refresh();
                popup.Opened+=delegate{refresh();};
                bar.Click+=delegate{BarPins.Toggle(target);refresh();};
                popup.Items.Add(bar);
            }
            b.ContextMenu=popup;
            return b;
        }

        void DrawFooter()
        {
            footer.Children.Clear();
            var left=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Left };
            var pulse=UI.Art("pulso");
            pulse.Width=pulse.Height=32;
            left.Children.Add(pulse);
            var name=UI.Text(Environment.UserName,13);
            name.Margin=new Thickness(9,0,0,0);
            name.VerticalAlignment=VerticalAlignment.Center;
            name.MaxWidth=130;
            name.TextTrimming=TextTrimming.CharacterEllipsis;
            left.Children.Add(name);
            footer.Children.Add(left);
            var right=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
            right.Children.Add(UI.Button("Arquivos",delegate { Open(files); }));
            right.Children.Add(UI.Button("Configurações",delegate { Close(); App.Settings(); }));
            right.Children.Add(UI.Button("Energia",Power));
            footer.Children.Add(right);
        }
        void Power()
        {
            footer.Children.Clear();
            var row=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center };
            row.Children.Add(UI.Button("Voltar",DrawFooter));
            foreach(string op in new [] { "Bloquear", "Suspender", "Reiniciar", "Desligar" })
                row.Children.Add(UI.Button(op,delegate { Confirm(op); }));
            footer.Children.Add(row);
            UI.Enter(row);
        }
        void Confirm(string op)
        {
            footer.Children.Clear();
            var row=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center };
            var title=UI.Text(op+" o computador?  ",14);
            title.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(title);
            row.Children.Add(UI.Button("Cancelar",DrawFooter));
            row.Children.Add(UI.Button(op,delegate {
                Close();
                try {
                    if (op=="Bloquear") { if (!LockWorkStation()) App.Report("Não foi possível bloquear."); }
                    else if (op=="Suspender") { if (!SetSuspendState(0,0,0)) App.Report("Suspensão indisponível."); }
                    else Process.Start(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),op=="Reiniciar" ? "/r /t 0" : "/s /t 0");
                } catch (Exception ex) { App.Report(ex.Message); }
            }));
            footer.Children.Add(row);
            UI.Enter(row);
        }
    }
}
