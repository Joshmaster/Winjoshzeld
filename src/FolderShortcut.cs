using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
namespace Winjoshzeld {
    // Only the unmodified Win+E combination is handled. Windows owns this
    // shortcut on some builds (RegisterHotKey returns 1409). No input history.
    internal static class FolderShortcut {
        delegate IntPtr Handler(int code,IntPtr message,IntPtr data);
        [DllImport("user32",SetLastError=true)]static extern IntPtr SetWindowsHookEx(int type,Handler fn,IntPtr module,uint thread);
        [DllImport("user32")]static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32")]static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr message,IntPtr data);
        [DllImport("user32")]static extern short GetAsyncKeyState(int key);
        [DllImport("user32")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
        [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string name);
        static readonly Handler handler=Check;
        static Dispatcher ui,worker;
        static Thread thread;
        static IntPtr hook;
        static bool held;
        static bool Down(int key){return GetAsyncKeyState(key)<0;}
        static IntPtr Check(int code,IntPtr msg,IntPtr data){
            if(code==0 && Marshal.ReadInt32(data)==0x45){
                bool up=msg.ToInt64()==0x101||msg.ToInt64()==0x105;
                if(held){if(up)held=false;return new IntPtr(1);}
                if(!up && (Down(0x5b)||Down(0x5c)) && !Down(0x10)&&!Down(0x11)&&!Down(0x12)){
                    if(!ui.HasShutdownStarted){
                        held=true;
                        // The shell otherwise sees a lone Win key on release and
                        // opens its own Start panel over the new folder window.
                        // VK 0xE8 is unassigned and carries no text or command.
                        keybd_event(0xE8,0,0,UIntPtr.Zero);
                        keybd_event(0xE8,0,2,UIntPtr.Zero);
                        ui.BeginInvoke(new Action(delegate{if(Integration.Folders)App.OpenFolder(null);}));
                        return new IntPtr(1);
                    }
                }
            }
            return CallNextHookEx(IntPtr.Zero,code,msg,data);
        }
        public static void Set(bool enabled){
            if(!enabled){
                if(thread!=null){
                    worker.BeginInvokeShutdown(DispatcherPriority.Send);
                    thread.Join(1000);thread=null;
                }
                return;
            }
            if(thread!=null||App.Test)return;
            ui=Dispatcher.CurrentDispatcher;
            using(var ready=new ManualResetEventSlim()){
                thread=new Thread(delegate(){
                    worker=Dispatcher.CurrentDispatcher;held=false;
                    hook=SetWindowsHookEx(13,handler,GetModuleHandle(null),0);
                    ready.Set();
                    if(hook==IntPtr.Zero)return;
                    try{Dispatcher.Run();}finally{UnhookWindowsHookEx(hook);}
                }){IsBackground=true,Name="Winjoshzeld Win+E"};
                thread.Start();ready.Wait();
            }
            if(hook==IntPtr.Zero){thread=null;App.Report("O Win + E está indisponível. Use Ctrl + Alt + E com a barra ativa.");}
        }
    }
}
