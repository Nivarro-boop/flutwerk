using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Flutwerk
{
    // On Windows, DPAPI binds the compressed payload to the current
    // profile and authenticates it before decompression. No bundled secret.
    // It does not establish a trusted client or prevent rollback by its owner.
    // Elsewhere (macOS) the payload is stored openly behind a SHA-256 checksum.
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

        internal static byte[] Checked(byte[] data,bool write)
        {
            const int size=32;
            using var sha=SHA256.Create();
            if(write){
                var packed=new byte[size+data.Length];
                sha.ComputeHash(data).CopyTo(packed,0);data.CopyTo(packed,size);
                return packed;
            }
            if(data.Length>size){
                var plain=new byte[data.Length-size];Array.Copy(data,size,plain,0,plain.Length);
                var sum=sha.ComputeHash(plain);bool same=true;
                for(int i=0;i<size;i++)same&=sum[i]==data[i];
                if(same)return plain;
            }
            throw new InvalidDataException("Spielstand verändert, beschädigt oder von einem anderen Computer.");
        }

        public static byte[] Transform(byte[] data,bool write)
        {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return Checked(data,write);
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
