using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Winjoshzeld {
 internal static class Machine {
#if SANDBOX
    internal static readonly string TestId="Winjoshzeld-Test-"+Guid.NewGuid().ToString("N");
    internal static readonly string Local=Path.Combine(Path.GetTempPath(),TestId,"Usuário teste");
    static readonly string Programs=Path.Combine(Local,"Iniciar");
    internal static readonly RegistryKey User=Registry.CurrentUser.CreateSubKey(@"Software\"+TestId);
#else
    internal static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    internal static readonly RegistryKey User=Registry.CurrentUser;
#endif
    internal static readonly string Target=Path.Combine(Local,"Programs","Winjoshzeld","Winjoshzeld.exe");
    internal static readonly string Link=Path.Combine(Programs,"Winjoshzeld.lnk");
    internal const string Cv=@"Software\Microsoft\Windows\CurrentVersion\";
    internal const string Product=Cv+@"Uninstall\Winjoshzeld";
    const string Theme=Cv+@"Themes\Personalize", Explorer=Cv+@"Explorer\Advanced";
    static string History {get{return Path.Combine(Prefs.Dir,"windows.xml");}}
    internal static string Version {get{return typeof(Machine).Assembly.GetName().Version.ToString(4);}}
    internal static bool Installed {get{return File.Exists(Target)&&Equals(Read(Product,"InstallLocation"),Path.GetDirectoryName(Target));}}
    internal static object Read(string path,string name){
        using(var k=User.OpenSubKey(path))return k==null?null:k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    }
    internal static void Check(){
        if(String.IsNullOrEmpty(Local)||String.IsNullOrEmpty(Programs)||!Path.IsPathRooted(Local)||!Path.IsPathRooted(Programs))
            throw new IOException("O perfil do Windows não tem as pastas de instalação disponíveis.");
        using(var os=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
        using(var fx=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")){
            if(os==null||Convert.ToInt32(os.GetValue("CurrentBuildNumber"))<22000||!Environment.Is64BitOperatingSystem||!Environment.Is64BitProcess)
                throw new Exception("Use o Windows 11 de 64 bits.");
            if(fx==null||Convert.ToInt32(fx.GetValue("Release"))<528040)
                throw new Exception("Repare o .NET Framework 4.8 pelo Windows Update e tente novamente.");
        }
        if(Type.GetTypeFromProgID("WScript.Shell")==null||Type.GetTypeFromProgID("Shell.Application")==null)
            throw new Exception("O componente de atalhos ou aplicativos do Windows está indisponível.");
        foreach(string file in new[]{"explorer.exe","System32\\dwmapi.dll","System32\\shell32.dll","System32\\mmdevapi.dll"})
            if(!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),file)))
                throw new Exception("Componente do Windows ausente. Repare a instalação do Windows. "+file);
    }
    class Setting{
        public string Path,Name;
        public object Value;
        public Setting(string path,string name,object value){Path=path;Name=name;Value=value;}
    }
    static readonly Setting[] settings={
        new Setting(Theme,"AppsUseLightTheme",0),new Setting(Theme,"SystemUsesLightTheme",0),
        new Setting(Theme,"EnableTransparency",1),new Setting(Explorer,"TaskbarAl",1),
        new Setting(Explorer,"TaskbarDa",0),new Setting(Explorer,"ShowTaskViewButton",0),
        new Setting(Explorer,"Hidden",1),new Setting(Explorer,"HideFileExt",0),
        new Setting(Explorer,"ShowSuperHidden",0),new Setting(Explorer,"TaskbarAnimations",1),
        new Setting(Explorer,"TaskbarGlomLevel",0),new Setting(Explorer,"DisablePreviewDesktop",1),
        new Setting(Explorer,"ShowStatusBar",1),new Setting(Explorer,"IconsOnly",0),
        new Setting(Explorer,"AutoCheckSelect",0),new Setting(Cv+"Search","SearchboxTaskbarMode",1),
        new Setting(@"Software\Microsoft\Windows\DWM","ColorPrevalence",0),
        new Setting(@"Software\Microsoft\Windows\DWM","EnableAeroPeek",1),
        new Setting(@"Control Panel\Desktop\WindowMetrics","MinAnimate","1")
    };
    [DllImport("user32",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string l,uint flags,uint timeout,out IntPtr result);
    static void Notify(){
#if !SANDBOX
        IntPtr result;
        foreach(string area in new[]{"ImmersiveColorSet","TraySettings","ShellState"})
            SendMessageTimeout(new IntPtr(65535),26,IntPtr.Zero,area,2,120,out result);
#endif
    }
    static void Appearance(bool enable){
        if(enable){
            if(File.Exists(History))return;
            var saved=new XElement("windows");
            foreach(var setting in settings){
                var old=Read(setting.Path,setting.Name);
                if(old!=null&&old.GetType()!=setting.Value.GetType())throw new Exception("Valor incompatível no Windows para "+setting.Name);
                if(!Equals(old,setting.Value))saved.Add(new XElement("item",new XAttribute("name",setting.Name),
                    old==null?null:new XAttribute("previous",old)));
            }
            saved.Save(History+".tmp");File.Move(History+".tmp",History);
            foreach(var setting in settings)if(!Equals(Read(setting.Path,setting.Name),setting.Value))
                using(var k=User.CreateSubKey(setting.Path))k.SetValue(setting.Name,setting.Value);
        }else if(File.Exists(History)){
            foreach(var e in XElement.Load(History).Elements("item")){
                var setting=settings.FirstOrDefault(x=>x.Name==(string)e.Attribute("name"));
                if(setting==null||!Equals(Read(setting.Path,setting.Name),setting.Value))continue;
                using(var k=User.OpenSubKey(setting.Path,true)){
                    if(e.Attribute("previous")==null)k.DeleteValue(setting.Name,false);
                    else if(setting.Value is string)k.SetValue(setting.Name,(string)e.Attribute("previous"));
                    else k.SetValue(setting.Name,(int)e.Attribute("previous"));
                }
            }
            File.Delete(History);
        }
    }
    // Keep a short-lived rollback journal separate from the persistent Windows preferences.
    static void Capture(List<Action> undo,string path,string name){
        using(var key=User.OpenSubKey(path)){
            bool existed=key!=null;
            object data=Read(path,name);
            var kind=data==null?RegistryValueKind.None:key.GetValueKind(name);
            undo.Add(delegate{
                if(data!=null){using(var k=User.CreateSubKey(path))k.SetValue(name,data,kind);return;}
                bool empty;
                using(var k=User.OpenSubKey(path,true)){
                    if(k==null)return;
                    k.DeleteValue(name,false);empty=k.ValueCount==0&&k.SubKeyCount==0;
                }
                if(empty&&!existed)User.DeleteSubKey(path,false);
            });
        }
    }
    static void Shortcut(bool remove){
        if(remove&&!File.Exists(Link))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(Link);
        try{
            if(File.Exists(Link)&&!String.Equals((string)link.TargetPath,Target,StringComparison.OrdinalIgnoreCase)){
                if(remove)return;
                throw new IOException("Já existe outro atalho Winjoshzeld no menu Iniciar.");
            }
            if(remove){File.Delete(Link);return;}
            link.TargetPath=Target;link.WorkingDirectory=Path.GetDirectoryName(Target);
            link.Description="Winjoshzeld";link.IconLocation=Target+",0";link.Save();
            if(!File.Exists(Link))throw new IOException("Falha ao criar atalho.");
        }finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
    }
    internal static bool Visuals {get{return File.Exists(History);}}
    static void CopyExecutable(){
        // A just-finished validation process or an antivirus scanner can retain
        // a short-lived handle. Retry sharing violations, but still report a
        // genuinely running installation instead of replacing it unsafely.
        for(int attempt=0;;attempt++){
            try{File.Copy(Prefs.Exe,Target,true);return;}
            catch(IOException){if(attempt>=20)throw;System.Threading.Thread.Sleep(150);}
        }
    }
    internal static void Change(bool remove,bool visuals,bool folders,bool startup,bool trust=false){
        Check();
        bool update=Installed;
        if(!update&&!remove&&File.Exists(Path.Combine(Prefs.Dir,"perfil.ini"))){
            string chosen=Prefs.Theme;
            Prefs.Read();
            Prefs.Theme=chosen;
        }
        if(remove&&!update)throw new IOException("Instalação não encontrada neste perfil.");
        if(!update&&(File.Exists(Target)||Read(Product,"DisplayName")!=null))throw new IOException("O destino já está ocupado.");
        Directory.CreateDirectory(Prefs.Dir);
        Directory.CreateDirectory(Path.GetDirectoryName(Target));
        Directory.CreateDirectory(Programs);
        var undo=new List<Action>();
        var values=new Dictionary<string,object>{
            {"DisplayName","Winjoshzeld"},{"DisplayVersion",Version},{"Publisher","Josh"},
            {"DisplayIcon",Target+",0"},{"InstallLocation",Path.GetDirectoryName(Target)},
            {"UninstallString","\""+Target+"\" --uninstall"},{"NoModify",1},{"NoRepair",1},
            {"EstimatedSize",(int)(new FileInfo(Prefs.Exe).Length/1024)}
        };
        foreach(var key in values.Keys)Capture(undo,Product,key);
        Capture(undo,Cv+"Run","Winjoshzeld");
        foreach(var path in Integration.paths){Capture(undo,path,"");Capture(undo,path,"DelegateExecute");}
        foreach(var setting in settings)Capture(undo,setting.Path,setting.Name);
        foreach(string file in new[]{Link,Target,BarRecovery.Helper,History,History+".tmp",Path.Combine(Prefs.Dir,"pastas.xml"),
                Path.Combine(Prefs.Dir,"pastas.xml.tmp"),Path.Combine(Prefs.Dir,"perfil.ini"),
                Path.Combine(Prefs.Dir,"perfil.ini.tmp"),Path.Combine(Prefs.Dir,"perfil.ini.bak")}){
            var data=File.Exists(file)?File.ReadAllBytes(file):null;
            undo.Add(delegate{if(data==null)File.Delete(file);else File.WriteAllBytes(file,data);});
        }
        bool notify=Visuals!=(!remove&&visuals);
        try{
            if(!remove){
                CopyExecutable();
                Signature.Verify(Target);
            }
            Shortcut(remove);
            Integration.Executable=Target;
            if(!update&&Integration.Folders){
                // Migrate a portable profile without retaining its old executable path.
                Integration.Set(false,false);
            }
            Integration.Set(!remove&&startup,!remove&&folders);
            Appearance(!remove&&visuals);
            if(!update&&!File.Exists(Path.Combine(Prefs.Dir,"perfil.ini"))){
                Prefs.Fps=75;Prefs.NewWindow=false;
                Prefs.Motion=Prefs.Multi=Prefs.Lift=Prefs.Resident=Prefs.Replace=Prefs.DesktopMenuEnabled=true;
            }
            if(remove)Prefs.Resident=Prefs.Replace=false;
            Prefs.Save();
            Signature.Set(!remove&&trust,undo);
            using(var key=User.CreateSubKey(Product)){
                foreach(var pair in values)if(remove)key.DeleteValue(pair.Key,false);else key.SetValue(pair.Key,pair.Value);
            }
            if(remove){
                using(var key=User.OpenSubKey(Product)){
                    if(key.ValueCount==0&&key.SubKeyCount==0)User.DeleteSubKey(Product,false);
                }
                File.Delete(Target);
                File.Delete(BarRecovery.Helper);
            }
        }catch(Exception err){
            int failed=0;
            for(int i=undo.Count-1;i>=0;i--)try{undo[i]();}catch{failed++;}
            if(failed!=0)throw new IOException(err.Message+" Falhas ao reverter alterações: "+failed);
            throw;
        }
        if(notify)Notify();
    }
 }
}
