using System;
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace Winjoshzeld {
 internal static class Integration {
    const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string backup {get{return Path.Combine(Prefs.Dir,"pastas.xml");}}
    internal static string Executable=Prefs.Exe;
    static string quote {get{return "\""+Executable+"\"";}}
    internal static readonly string[] paths={
        @"Software\Classes\Directory\shell\open\command",
        @"Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command",
        @"Software\Classes\Folder\shell\open\command",
        @"Software\Classes\Folder\shell\explore\command",
        @"Software\Classes\Directory\shell"
    };
    static string Value(string key,string name){
        using(var k=Machine.User.OpenSubKey(key))return k==null?null:k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
    public static bool Login{get{return Value(run,"Winjoshzeld")==quote+" --dock";}}
    // Detect a portable installation only when the backed-up shell command
    // and the Run value refer to the very same executable.
    internal static bool PortableLogin{
        get{
            var command=Value(run,"Winjoshzeld");
            if(!Folders||command==null||!command.EndsWith("\" --dock",StringComparison.OrdinalIgnoreCase))return false;
            var path=command.Substring(0,command.Length-" --dock".Length);
            return String.Equals(Value(paths[0],""),path+" --folder \"%1\"",StringComparison.OrdinalIgnoreCase);
        }
    }
    public static bool Folders{get{return File.Exists(backup);}}
    [DllImport("shell32")]static extern void SHChangeNotify(uint ev,uint flags,IntPtr a,IntPtr b);
    public static void Set(bool startup,bool folders){
        if(Login!=startup||(!startup&&PortableLogin))using(var k=Machine.User.CreateSubKey(run)){
            if(startup)k.SetValue("Winjoshzeld",quote+" --dock");else k.DeleteValue("Winjoshzeld",false);
        }
        if(folders==Folders)return;
        if(folders){
            var saved=new XElement("folders");
            for(int i=0;i<paths.Length;i++){
                string old=Value(paths[i],"");
                // Only migrate generic shell verbs explicitly owned by the previous file manager.
                if((i==2||i==3)&&(old==null||old.IndexOf("rustyfiles.exe",StringComparison.OrdinalIgnoreCase)<0)) continue;
                string command=i==4?"open":quote+(i==1?" --files":" --folder \"%1\"");
                var entry=new XElement("entry",new XAttribute("index",i),new XAttribute("command",command));
                using(var k=Machine.User.OpenSubKey(paths[i])){
                    if(k!=null){
                        entry.Add(new XAttribute("existing",true));
                        foreach(string name in i==4?new[]{""}:new[]{"","DelegateExecute"}){
                            string data=Value(paths[i],name);
                            if(data!=null)entry.Add(new XElement("value",new XAttribute("name",name),new XAttribute("type",k.GetValueKind(name)),data));
                        }
                    }
                }
                saved.Add(entry);
            }
            saved.Save(backup+".tmp");File.Move(backup+".tmp",backup);
            try {
                foreach(var item in saved.Elements())using(var k=Machine.User.CreateSubKey(paths[(int)item.Attribute("index")])){
                    k.SetValue("",(string)item.Attribute("command"));
                    if((int)item.Attribute("index")!=4)k.SetValue("DelegateExecute","");
                }
            }catch{Restore();throw;}
        }else Restore();
#if !SANDBOX
        SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
#endif
    }
    static void Restore(){
        foreach(var e in XElement.Load(backup).Elements("entry")){
            string path=paths[(int)e.Attribute("index")];
            if(Value(path,"")!=(string)e.Attribute("command"))continue;
            bool empty;
            using(var k=Machine.User.OpenSubKey(path,true)){
                k.DeleteValue("",false);if((int)e.Attribute("index")!=4)k.DeleteValue("DelegateExecute",false);
                foreach(var v in e.Elements("value"))k.SetValue((string)v.Attribute("name"),v.Value,(RegistryValueKind)Enum.Parse(typeof(RegistryValueKind),(string)v.Attribute("type")));
                empty=k.ValueCount==0&&k.SubKeyCount==0;
            }
            if(empty&&e.Attribute("existing")==null)Machine.User.DeleteSubKey(path,false);
        }
        File.Delete(backup);
    }
 }
}
