using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Xml.Linq;

namespace Winjoshzeld {
 internal sealed class BarPin {
    public string Name,Id,Exe;
    public ImageSource Icon;
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetApplicationUserModelId(IntPtr process,ref uint size,StringBuilder value);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder value,ref uint size);
    static bool Equal(string a,string b){return !String.IsNullOrEmpty(a)&&String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    public bool Matches(BarPin other){
        if(other==null)return false;
        if(Equal(Id,other.Id))return true;
        if(!String.IsNullOrEmpty(Id)&&!String.IsNullOrEmpty(other.Id))return false;
        return Equal(Exe,other.Exe);
    }
    public static BarPin FromWindow(IntPtr window){
        int pid;GetWindowThreadProcessId(window,out pid);
        IntPtr process=OpenProcess(0x1000,false,pid);
        if(process==IntPtr.Zero)return null;
        try{
            var value=new StringBuilder(1024);uint n=(uint)value.Capacity;
            string id=GetApplicationUserModelId(process,ref n,value)==0?value.ToString():"";
            n=(uint)value.Capacity;value.Clear();
            string path=QueryFullProcessImageName(process,0,value,ref n)?value.ToString():"";
            if(Equal(path,Prefs.Exe)||Equal(Path.GetFileName(path),"ApplicationFrameHost.exe"))return null;
            if(String.IsNullOrEmpty(id)&&!LocalExe(path))return null;
            string name=Path.GetFileNameWithoutExtension(path);
            if(String.IsNullOrEmpty(name))name=id;
            return new BarPin{Name=name,Id=id,Exe=path};
        }catch{return null;}finally{CloseHandle(process);}
    }
    public static bool LocalExe(string path){
        return !String.IsNullOrEmpty(path)&&path.Length>3&&path[1]==':'&&path[2]=='\\'&&
               path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path);
    }
    public ImageSource Image(){
        if(Icon==null&&!String.IsNullOrEmpty(Id))Icon=Launcher.GetIcon(Id);
        if(Icon==null&&LocalExe(Exe))Icon=UI.Icon(Exe,32);
        return Icon;
    }
    public void Open(){
        try{
            if(!String.IsNullOrEmpty(Id)){Launcher.StartPinned(Id);return;}
            if(!LocalExe(Exe))throw new FileNotFoundException("Aplicativo indisponível. Desafixe o ícone e abra o aplicativo novamente.");
            using(var p=Process.Start(new ProcessStartInfo(Exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Exe)})){}
        }catch(Exception e){App.Report(e.GetBaseException().Message);}
    }
 }
 internal static class BarPins {
    static string FileName{get{return Path.Combine(Prefs.Dir,"barra.xml");}}
    static List<BarPin> list;
    public static IList<BarPin> Items{
        get{
            if(list==null){
                list=new List<BarPin>();
                if(File.Exists(FileName))try{
                    foreach(var item in XElement.Load(FileName).Elements("app")){
                        var pin=new BarPin{Id=(string)item.Attribute("id"),Name=(string)item.Attribute("name"),Exe=(string)item.Attribute("exe")};
                        if(!String.IsNullOrWhiteSpace(pin.Name)&&(!String.IsNullOrWhiteSpace(pin.Id)||!String.IsNullOrWhiteSpace(pin.Exe))&&!list.Any(pin.Matches))list.Add(pin);
                    }
                }catch(Exception e){App.Report("Erro ao ler os atalhos da barra. "+e.Message);}
            }
            return list;
        }
    }
    public static BarPin Find(BarPin pin){return pin==null?null:Items.FirstOrDefault(pin.Matches);}
    public static void Toggle(BarPin pin){
        if(pin==null)return;
        var next=Items.ToList();
        if(next.RemoveAll(pin.Matches)==0)next.Add(pin);
        try{
            var data=new XElement("bar",next.Select(p=>new XElement("app",
                new XAttribute("name",p.Name),new XAttribute("id",p.Id??""),new XAttribute("exe",p.Exe??""))));
            string temp=FileName+".tmp";
            data.Save(temp);
            if(File.Exists(FileName))File.Replace(temp,FileName,null);else File.Move(temp,FileName);
            list=next;
        }catch(Exception e){App.Report(e.Message);}
    }
 }
}
