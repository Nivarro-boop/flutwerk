using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Flutwerk
{
    // Windows player only. DPAPI binds the compressed payload to the current
    // profile and authenticates it before decompression. No bundled secret.
    // It does not establish a trusted client or prevent rollback by its owner.
    internal static class ProfileProtection
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int Length; public IntPtr Data; }

        [DllImport("crypt32.dll",ExactSpelling=true,SetLastError=true)]
        static extern int CryptProtectData(ref Blob input,IntPtr description,IntPtr extra,
            IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("crypt32.dll",ExactSpelling=true,SetLastError=true)]
        static extern int CryptUnprotectData(ref Blob input,IntPtr description,IntPtr extra,
            IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern IntPtr LocalFree(IntPtr pointer);

        public static byte[] Transform(byte[] data,bool write)
        {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)
                throw new PlatformNotSupportedException("Diese Spielstände benötigen ein Windows-Profil.");
            const int noDialog=1;
            var none=IntPtr.Zero;
            var pinned=GCHandle.Alloc(data,GCHandleType.Pinned);
            var input=new Blob{Length=data.Length,Data=pinned.AddrOfPinnedObject()};
            Blob result=default;
            try{
                int ok=write?CryptProtectData(ref input,none,none,none,none,noDialog,out result):
                             CryptUnprotectData(ref input,none,none,none,none,noDialog,out result);
                if(ok==0||result.Length<=0||result.Data==none)
                    throw new InvalidDataException(write?"Windows konnte die Stadt nicht schützen.":
                        "Spielstand verändert, beschädigt oder aus einem anderen Windows-Profil.");
                var bytes=new byte[result.Length];
                Marshal.Copy(result.Data,bytes,0,result.Length);
                return bytes;
            }finally{
                if(result.Data!=none)LocalFree(result.Data);
                pinned.Free();
            }
        }
    }
}
