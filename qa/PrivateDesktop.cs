using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

public static class WinjoshzeldPrivateDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb; public string lpReserved,lpDesktop,lpTitle;
        public int dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags;
        public short wShowWindow,cbReserved2; public IntPtr lpReserved2,hStdInput,hStdOutput,hStdError;
    }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess,hThread; public int processId,threadId; }
    [StructLayout(LayoutKind.Sequential)] struct SECURITY_ATTRIBUTES { public int length; public IntPtr descriptor; [MarshalAs(UnmanagedType.Bool)] public bool inherit; }

    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr devmode,int flags,uint access,IntPtr attributes);
    [DllImport("user32.dll",SetLastError=true)] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateFile(string name,uint access,uint share,ref SECURITY_ATTRIBUTES security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcess(string app,StringBuilder command,IntPtr processAttributes,IntPtr threadAttributes,
        bool inheritHandles,uint flags,IntPtr environment,string directory,ref STARTUPINFO startup,out PROCESS_INFORMATION process);
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    public static int Run(string executable,string log,string desktopName)
    {
        IntPtr desktop=CreateDesktop(desktopName,IntPtr.Zero,IntPtr.Zero,0,0x000F01FF,IntPtr.Zero);
        if(desktop==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"CreateDesktop");
        var security=new SECURITY_ATTRIBUTES{length=Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)),inherit=true};
        IntPtr output=CreateFile(log,0x40000000,3,ref security,2,0x80,IntPtr.Zero);
        if(output==new IntPtr(-1)){CloseDesktop(desktop);throw new Win32Exception(Marshal.GetLastWin32Error(),"CreateFile");}
        var startup=new STARTUPINFO{cb=Marshal.SizeOf(typeof(STARTUPINFO)),lpDesktop="WinSta0\\"+desktopName,
            dwFlags=0x100,hStdInput=IntPtr.Zero,hStdOutput=output,hStdError=output};
        PROCESS_INFORMATION process;
        var command=new StringBuilder("\""+executable+"\"");
        try
        {
            if(!CreateProcess(executable,command,IntPtr.Zero,IntPtr.Zero,true,0,IntPtr.Zero,
                System.IO.Path.GetDirectoryName(executable),ref startup,out process))
                throw new Win32Exception(Marshal.GetLastWin32Error(),"CreateProcess");
            try
            {
                WaitForSingleObject(process.hProcess,0xffffffff);
                uint code;if(!GetExitCodeProcess(process.hProcess,out code))throw new Win32Exception(Marshal.GetLastWin32Error());
                return unchecked((int)code);
            }
            finally{CloseHandle(process.hThread);CloseHandle(process.hProcess);}
        }
        finally{CloseHandle(output);CloseDesktop(desktop);}
    }
}
