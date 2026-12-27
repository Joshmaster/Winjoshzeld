using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using ShellData=System.Runtime.InteropServices.ComTypes.IDataObject;

namespace Winjoshzeld {
 internal static class FileDrag {
    [ComImport,Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Items {
        void BindToHandler(IntPtr context,ref Guid handler,ref Guid iid,out ShellData data);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
    static extern void SHParseDisplayName(string name,IntPtr context,out IntPtr pidl,uint attrs,IntPtr result);
    [DllImport("shell32.dll",PreserveSig=false)]
    static extern void SHCreateShellItemArrayFromIDLists(uint count,IntPtr[] ids,out Items items);
    [DllImport("shell32.dll")]
    static extern int SHDoDragDrop(IntPtr window,ShellData data,IntPtr source,uint allowed,out uint result);

    static ShellData CreateData(string[] paths){
        var ids=new IntPtr[paths.Length];
        Items items=null;
        try{
            for(int i=0;i<ids.Length;i++)SHParseDisplayName(paths[i],IntPtr.Zero,out ids[i],0,IntPtr.Zero);
            SHCreateShellItemArrayFromIDLists((uint)ids.Length,ids,out items);
            Guid handler=new Guid("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4"),iid=typeof(ShellData).GUID;
            ShellData data;
            items.BindToHandler(IntPtr.Zero,ref handler,ref iid,out data);
            return data;
        }finally{
            if(items!=null)Marshal.ReleaseComObject(items);
            foreach(var id in ids)if(id!=IntPtr.Zero)Marshal.FreeCoTaskMem(id);
        }
    }
    internal static void Start(Window owner,string[] paths){
        if(paths.Length==0)return;
        ShellData data;
        try{data=CreateData(paths);}
        catch(COMException){
            // Some virtual file systems expose paths but no Shell data object.
            DragDrop.DoDragDrop(owner,new DataObject(DataFormats.FileDrop,paths),
                DragDropEffects.Copy|DragDropEffects.Move|DragDropEffects.Link);
            return;
        }
        try{
            uint effect;
            int hr=SHDoDragDrop(new WindowInteropHelper(owner).Handle,data,IntPtr.Zero,7,out effect);
            if(hr<0)Marshal.ThrowExceptionForHR(hr);
        }finally{Marshal.ReleaseComObject(data);}
    }

    // A direct icon drop is an explicit "Open with", restricted to registered handlers.
    [ComImport,Guid("973810AE-9599-4B88-9E4D-6EE98C9552DA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Handlers {
        [PreserveSig]int Next(uint count,out Handler item,out uint fetched);
    }
    [ComImport,Guid("F04061AC-1659-4A3F-A954-775AA57FC083"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Handler {
        [PreserveSig]int GetName([MarshalAs(UnmanagedType.LPWStr)]out string name);
        void GetUIName();void GetIconLocation();void IsRecommended();void MakeDefault();
        void Invoke(ShellData data);
    }
    [DllImport("shell32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern int SHAssocEnumHandlers(string extension,uint filter,out Handlers handlers);

    internal static bool OpenWith(BarPin app,string[] paths,bool invoke){
        if(app==null||paths==null||paths.Length==0)return false;
        string ext=Path.GetExtension(paths[0]);
        if(String.IsNullOrEmpty(ext)||paths.Any(p=>!String.Equals(ext,Path.GetExtension(p),StringComparison.OrdinalIgnoreCase)))return false;
        Handlers handlers;
        if(SHAssocEnumHandlers(ext,0,out handlers)<0||handlers==null)return false;
        try{
            Handler item;uint fetched;
            while(handlers.Next(1,out item,out fetched)==0 && fetched==1){
                try{
                    string name;
                    if(item.GetName(out name)<0||String.IsNullOrEmpty(name))continue;
                    if(!String.Equals(name,app.Exe,StringComparison.OrdinalIgnoreCase)&&
                       !String.Equals(name,app.Id,StringComparison.OrdinalIgnoreCase))continue;
                    if(invoke){
                        if(!paths.All(File.Exists))return false;
                        var data=CreateData(paths);
                        try{item.Invoke(data);}finally{Marshal.ReleaseComObject(data);}
                    }
                    return true;
                }finally{Marshal.ReleaseComObject(item);}
            }
        }finally{Marshal.ReleaseComObject(handlers);}
        return false;
    }
 }
}
