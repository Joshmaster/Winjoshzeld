using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
namespace Winjoshzeld {
 internal sealed class DesktopVerbs : IDisposable {
    [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Services{void QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Browser browser);}
    [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Browser{
        void GetWindow(out IntPtr hwnd);void Help();void Menus();void SetMenu();void RemoveMenus();
        void SetStatus();void Enable();void Translate();void Browse();void GetStream();void GetControl();void Send();
        void QueryActiveShellView(out View view);
    }
    [ComImport,Guid("000214E3-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface View{
        void GetWindow(out IntPtr hwnd);void Help();void Translate();void Modeless();void Activate();
        void Refresh();void Create();void Destroy();void Settings();void Property();void Save();void Select();
        void GetItemObject(uint kind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Commands menu);
    }
    [ComImport,Guid("000214E4-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Commands{
        [PreserveSig]int QueryContextMenu(IntPtr menu,uint pos,uint first,uint last,uint flags);
        void InvokeCommand(ref InvokeInfo cmd);
        void GetCommandString();
    }
    [ComImport,Guid("000214F4-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Commands2{
        void Query();void Invoke();void GetCommandString();
        [PreserveSig]int HandleMenuMsg(uint msg,IntPtr w,IntPtr l);
    }
    [StructLayout(LayoutKind.Sequential)]struct InvokeInfo{
        public int size,mask;
        public IntPtr hwnd,verb,parameters,dir;
        public int show,hotkey;
        public IntPtr icon;
    }
    [DllImport("user32")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32")] static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32")] static extern int GetMenuItemCount(IntPtr menu);
    [DllImport("user32")] static extern uint GetMenuItemID(IntPtr menu,int i);
    [DllImport("user32")] static extern uint GetMenuState(IntPtr menu,uint i,uint flags);
    [DllImport("user32")] static extern IntPtr GetSubMenu(IntPtr menu,int i);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetMenuString(IntPtr menu,uint i,StringBuilder text,int cap,uint flags);
    [DllImport("user32")] static extern uint TrackPopupMenuEx(IntPtr menu,uint flags,int x,int y,IntPtr hwnd,IntPtr opt);
    View view;Commands commands;IntPtr menu,owner;
    public sealed class Verb{
        public string label;public uint id;public bool enabled,marked,separator;public IntPtr child;public int index;
    }
    public DesktopVerbs(bool selection=false){
        object shell=null,windows=null,desktop=null;Browser browser=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            windows=((dynamic)shell).Windows();
            object loc=0,root=0;int handle;
            desktop=((dynamic)windows).FindWindowSW(ref loc,ref root,8,out handle,1);
            Guid service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(Browser).GUID;
            ((Services)desktop).QueryService(ref service,ref iid,out browser);
            browser.QueryActiveShellView(out view);
            view.GetWindow(out owner);
            Guid cm=typeof(Commands).GUID;
            // SVGIO_BACKGROUND (0) supplies the desktop background verbs, while
            // SVGIO_SELECTION (1) supplies the real verbs of the selected icons.
            // Keeping the shell as the command owner preserves third-party verbs
            // such as WinRAR instead of trying to imitate them in our UI.
            view.GetItemObject(selection?1u:0u,ref cm,out commands);
            menu=CreatePopupMenu();
            if(menu==IntPtr.Zero)throw new InvalidOperationException("Menu indisponível");
            Marshal.ThrowExceptionForHR(commands.QueryContextMenu(menu,0,1,0x6fff,0));
        }catch{Dispose();throw;}
        finally{Release(browser);Release(desktop);Release(windows);Release(shell);}
    }
    static void Release(object o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
    public List<Verb> Items(Verb parent=null){
        IntPtr h=parent==null?menu:parent.child;
        if(parent!=null){
            var ext=commands as Commands2;
            if(ext!=null)ext.HandleMenuMsg(0x117,h,new IntPtr(parent.index));
        }
        var list=new List<Verb>();
        for(int i=0;i<GetMenuItemCount(h);i++){
            var name=new StringBuilder(512);GetMenuString(h,(uint)i,name,512,0x400);
            uint flags=GetMenuState(h,(uint)i,0x400);
            var label=name.ToString().Replace("&","").Trim();
            bool separator=(flags&0x800)!=0;
            if(label.Length==0&&!separator)continue;
            list.Add(new Verb{label=label,id=GetMenuItemID(h,i),child=GetSubMenu(h,i),enabled=(flags&3)==0,marked=(flags&8)!=0,separator=separator,index=i});
        }
        return list;
    }
    public void Invoke(uint id){
        if(id<1||id>0x6fff)return;
        var info=new InvokeInfo{size=Marshal.SizeOf(typeof(InvokeInfo)),hwnd=owner,verb=new IntPtr(id-1),show=1};
        commands.InvokeCommand(ref info);
    }
    public void More(IntPtr hwnd,int x,int y){Invoke(TrackPopupMenuEx(menu,0x102,x,y,hwnd,IntPtr.Zero));}
    public void Dispose(){
        if(menu!=IntPtr.Zero){DestroyMenu(menu);menu=IntPtr.Zero;}
        Release(commands);commands=null;Release(view);view=null;
    }
 }
}
