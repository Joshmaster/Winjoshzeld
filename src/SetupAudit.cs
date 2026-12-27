#if SANDBOX
using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
namespace Winjoshzeld {
 internal static class SetupAudit {
    static string log=Path.Combine(Path.GetDirectoryName(Prefs.Exe),"setup-test.log");
    static void Assert(bool ok,string name){
        if(!ok)throw new Exception(name);
        File.AppendAllText(log,"OK "+name+Environment.NewLine);
    }
    [STAThread] public static int Main(){
        File.WriteAllText(log,"");
        const string theme=Machine.Cv+@"Themes\Personalize", advanced=Machine.Cv+@"Explorer\Advanced";
        try{
            Prefs.Read();
            using(var k=Machine.User.CreateSubKey(theme))k.SetValue("AppsUseLightTheme",1);
            using(var k=Machine.User.CreateSubKey(Integration.paths[0]))k.SetValue("","%SystemRoot%\\explorer.exe",RegistryValueKind.ExpandString);
            bool failed=false;
            using(var k=Machine.User.CreateSubKey(advanced))k.SetValue("Hidden","unexpected");
            try{Machine.Change(false,true,true,true);}catch(Exception ex){failed=ex.Message.Contains("Hidden");}
            Assert(failed&&!File.Exists(Machine.Target)&&!File.Exists(Machine.Link)&&!Integration.Login&&!Integration.Folders,"rollback");
            using(var k=Machine.User.CreateSubKey(advanced))k.DeleteValue("Hidden");
            Machine.Change(false,true,true,false);
            Assert(Machine.Installed&&File.Exists(Machine.Link)&&File.ReadAllBytes(Prefs.Exe).SequenceEqual(File.ReadAllBytes(Machine.Target)),"install and Start shortcut");
            Assert(Prefs.Theme=="Zonai"&&Prefs.Fps==75&&Prefs.Multi&&Prefs.Motion&&Prefs.Lift&&Prefs.DesktopMenuEnabled&&Prefs.Resident&&Prefs.Replace&&!Prefs.NewWindow,"profile defaults");
            Assert(!Integration.Login&&Integration.Folders&&((string)Machine.Read(Integration.paths[0],"")).Contains(Machine.Target),"folder target");
            Assert(Equals(Machine.Read(theme,"AppsUseLightTheme"),0)&&Equals(Machine.Read(advanced,"Hidden"),1),"Windows appearance");
            using(var k=Machine.User.OpenSubKey(advanced,true))k.SetValue("Hidden",2);
            Prefs.Theme="Sheikah";Prefs.Fps=60;Prefs.Save();
            Machine.Change(false,true,true,true);
            Prefs.Read();
            Assert(Prefs.Theme=="Sheikah"&&Prefs.Fps==60&&Integration.Login&&Equals(Machine.Read(advanced,"Hidden"),2),"preserve settings on update");
            File.WriteAllText(BarRecovery.Helper,"recovery helper test");
            Machine.Change(true,false,false,false);
            Assert(!File.Exists(Machine.Target)&&!File.Exists(Machine.Link)&&!File.Exists(BarRecovery.Helper)&&!Integration.Login&&!Integration.Folders&&Machine.Read(Machine.Product,"DisplayName")==null,"uninstall and recovery helper");
            Assert(Equals(Machine.Read(theme,"AppsUseLightTheme"),1)&&Machine.Read(theme,"EnableTransparency")==null&&Equals(Machine.Read(advanced,"Hidden"),2),"restore and respect later changes");
            Assert(Equals(Machine.Read(Integration.paths[0],""),"%SystemRoot%\\explorer.exe"),"restore original verb");
            Machine.Change(false,false,false,false);
            Assert(!Integration.Folders&&!Machine.Visuals&&Equals(Machine.Read(theme,"AppsUseLightTheme"),1),"opt out");
            Machine.Change(true,false,false,false);
            Integration.Executable=Prefs.Exe;
            Integration.Set(true,true);
            Integration.Executable=Machine.Target;
            Assert(!Integration.Login&&Integration.PortableLogin,"portable startup recognized");
            Prefs.Motion=false;Prefs.Fps=30;Prefs.Save();
            Machine.Change(false,true,true,Integration.PortableLogin);
            Prefs.Read();
            Assert(Integration.Login&&!Prefs.Motion&&Prefs.Fps==30,"portable startup and profile preserved");
            Machine.Change(false,true,true,Integration.Login);
            Assert(Integration.Login,"update preserves startup");
            Assert(((string)Machine.Read(Integration.paths[0],"")).Contains(Machine.Target),"portable migration");
            Machine.Change(true,false,false,false);
            Assert(!Integration.Login&&Equals(Machine.Read(Integration.paths[0],""),"%SystemRoot%\\explorer.exe"),"restore after migration");
            return 0;
        }catch(Exception e){File.AppendAllText(log,e.ToString());return 1;}
        finally{
            Machine.User.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\"+Machine.TestId,false);
            string path=Path.GetFullPath(Path.Combine(Path.GetTempPath(),Machine.TestId));
            if(Directory.Exists(path)&&Path.GetFileName(path)==Machine.TestId&&Directory.GetParent(path).FullName==Path.GetTempPath().TrimEnd('\\'))
                Directory.Delete(path,true);
        }
    }
 }
}
#endif
