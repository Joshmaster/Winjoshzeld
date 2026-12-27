using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Winjoshzeld {
    // Only the current interactive session. No service, scheduled task or login changes.
    internal static class BarRecovery {
        static EventWaitHandle cancelled;
        static Process assistant;
        internal static int Attempts;
        internal static bool Active { get { return assistant!=null&&!assistant.HasExited; } }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        static string Signal(string token){return @"Local\"+App.id+".Bar."+token;}

        internal static void Configure(bool enabled){
            if(!enabled){Stop();return;}
            if(Active||App.Test)return;
            Stop();
            var token=Guid.NewGuid().ToString("N");
            try {
                cancelled=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(token));
                using(var self=Process.GetCurrentProcess()){
                    string args="--bar-recovery "+self.Id+" "+self.StartTime.ToFileTimeUtc()+" "+token+" "+Attempts;
                    assistant=Process.Start(new ProcessStartInfo(Prefs.Exe,args){UseShellExecute=false});
                }
            }catch(Exception error){
                Stop();
                App.Report("A recuperação da barra está indisponível. "+error.Message);
            }
        }
        internal static void Stop(){
            if(cancelled!=null){cancelled.Set();cancelled.Dispose();cancelled=null;}
            if(assistant!=null){assistant.Dispose();assistant=null;}
        }
        sealed class ProcessEnded : WaitHandle {
            internal ProcessEnded(Process process){SafeWaitHandle=new SafeWaitHandle(process.Handle,false);}
        }
        internal static int Watch(string[] args){
            int pid,attempts;long started;Guid token;
            if(args.Length!=5 || !int.TryParse(args[1],out pid) || !long.TryParse(args[2],out started)
                || !Guid.TryParseExact(args[3],"N",out token) || !int.TryParse(args[4],out attempts)
                || attempts<0 || attempts>3)return 2;
            try {
                using(var stop=EventWaitHandle.OpenExisting(Signal(args[3])))
                using(var owner=Process.GetProcessById(pid))
                using(var self=Process.GetCurrentProcess()){
                    if(owner.SessionId!=self.SessionId || owner.StartTime.ToFileTimeUtc()!=started ||
                        !String.Equals(owner.MainModule.FileName,Prefs.Exe,StringComparison.OrdinalIgnoreCase))return 2;
                    var lifetime=Stopwatch.StartNew();
                    using(var ended=new ProcessEnded(owner)){
                        if(WaitHandle.WaitAny(new WaitHandle[]{stop,ended})==0 || stop.WaitOne(180))return 0;
                    }
                    if(GetSystemMetrics(0x2000)!=0)return 0; // SM_SHUTTINGDOWN
                    Mutex other;
                    if(Mutex.TryOpenExisting(@"Local\"+App.id,out other)){other.Dispose();return 0;}
                    Prefs.Read();
                    if(lifetime.Elapsed.TotalSeconds>=60)attempts=0;
                    if(Prefs.Resident && Prefs.RecoverBar && attempts<3){
                        try{
                            using(var next=Process.Start(new ProcessStartInfo(Prefs.Exe,"--resume-bar "+(attempts+1)){UseShellExecute=false})){
                                return 0;
                            }
                        }catch(System.ComponentModel.Win32Exception){}
                    }
                    // Do not strand the user without either taskbar on repeated startup failures.
                    if(Prefs.Replace)TaskDock.Recover();
                    return 1;
                }
            }catch(WaitHandleCannotBeOpenedException){return 0;}
            catch(ArgumentException){return 0;}
            catch(Exception error){
                try{File.AppendAllText(Path.Combine(Prefs.Dir,"erros.log"),DateTime.Now+" "+error.Message+Environment.NewLine);}catch{}
                return 2;
            }
        }
    }
}
