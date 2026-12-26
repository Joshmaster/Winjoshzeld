using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Collections.Generic;

namespace Winjoshzeld {
 internal static class Signature {
    // SHA-256 of Josh's public DER certificate. A display name cannot identify a key.
    internal const string Fingerprint="CF912772EC5D83E802E76F27B7649BFFDB6A2D74A12EEBAE56EEC3EB19EDA205";
    internal static bool Release {
        get{
#if SIGNED
            return true;
#else
            return false;
#endif
        }
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfo {
        public uint size;
        [MarshalAs(UnmanagedType.LPWStr)] public string path;
        public IntPtr file,knownSubject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData {
        public uint size;
        public IntPtr callback,client;
        public uint ui,revocation,choice;
        public IntPtr file;
        public uint action;
        public IntPtr state,url;
        public uint flags,context;
        public IntPtr settings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
    static string Digest(X509Certificate2 cert){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(cert.RawData)).Replace("-","");
    }
    internal static void Verify(string path){
        if(!Release)return;
        using(var handle=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var info=new FileInfo{size=(uint)Marshal.SizeOf(typeof(FileInfo)),path=path,file=handle.SafeFileHandle.DangerousGetHandle()};
            var data=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,flags=0x1000};
            data.file=Marshal.AllocHGlobal((int)info.size);
            try{
                Marshal.StructureToPtr(info,data.file,false);
                int hr=WinVerifyTrust(new IntPtr(-1),ref action,ref data);
                // A pinned self-signed leaf normally reports CERT_E_UNTRUSTEDROOT.
                // Never translate that result into public trust or alter the root store.
                if(hr!=0 && hr!=unchecked((int)0x800B0109))
                    throw new InvalidDataException("Falha na verificação Authenticode. Código "+hr.ToString("X8"));
                using(var cert=Signer(path)){
                    if(DateTime.Now<cert.NotBefore||DateTime.Now>cert.NotAfter)
                        throw new InvalidDataException("Certificado fora do período de validade.");
                }
            }finally{
                Marshal.DestroyStructure(data.file,typeof(FileInfo));Marshal.FreeHGlobal(data.file);
            }
        }
    }
    static X509Certificate2 Signer(string path){
        using(var source=X509Certificate.CreateFromSignedFile(path)){
            var cert=new X509Certificate2(source.GetRawCertData());
            if(Digest(cert)==Fingerprint)return cert;
            cert.Dispose();throw new InvalidDataException("O certificado difere do publicado por Josh.");
        }
    }
    const string Marker="AddedTrustedPeopleSHA256";
    internal static bool Managed {get{return Equals(Machine.Read(Machine.Product,Marker),Fingerprint);}}
    internal static void Set(bool requested,List<Action> undo){
        bool managed=Managed;
        if(!managed&&!requested)return;
        if(requested&&!Release)throw new InvalidOperationException("Compilação de desenvolvimento sem assinatura.");
        if(requested)Verify(Machine.Target);
        using(var store=new X509Store(StoreName.TrustedPeople,StoreLocation.CurrentUser)){
            store.Open(OpenFlags.ReadWrite);
            var existing=store.Certificates.Cast<X509Certificate2>().FirstOrDefault(c=>Digest(c)==Fingerprint);
            if(requested){
                if(existing!=null)return; // A pre-existing certificate belongs to the user.
                using(var cert=Signer(Machine.Target)){
                    byte[] bytes=cert.RawData;
                    store.Add(cert);
                    undo.Add(delegate{ChangeStore(false,bytes);});
                    using(var key=Machine.User.CreateSubKey(Machine.Product))key.SetValue(Marker,Fingerprint);
                }
            }else if(managed){
                if(existing!=null){
                    byte[] bytes=existing.RawData;
                    store.Remove(existing);
                    undo.Add(delegate{ChangeStore(true,bytes);});
                }
                using(var key=Machine.User.OpenSubKey(Machine.Product,true))key.DeleteValue(Marker,false);
            }
            undo.Add(delegate{
                using(var key=Machine.User.CreateSubKey(Machine.Product)){
                    if(managed)key.SetValue(Marker,Fingerprint);else key.DeleteValue(Marker,false);
                }
            });
        }
    }
    static void ChangeStore(bool add,byte[] bytes){
        using(var store=new X509Store(StoreName.TrustedPeople,StoreLocation.CurrentUser))
        using(var cert=new X509Certificate2(bytes)){
            store.Open(OpenFlags.ReadWrite);
            if(add)store.Add(cert);else store.Remove(cert);
        }
    }
 }
}
