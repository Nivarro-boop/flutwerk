using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Flutwerk
{
    // Liest das Modellpaket aus Tools/modelle.mjs. Aufbau und Oberflächenarten stehen dort und in ArchitectureLook.hlsl.
    public sealed class ModelLibrary : IDisposable
    {
        const int Magic=0x32305746,Stride=28;
        static readonly VertexAttributeDescriptor[] layout={
            new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.SNorm8,4),
            new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)};
        readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
        readonly Dictionary<string,Mesh> distant=new Dictionary<string,Mesh>();
        public Mesh Distant(string key)=>distant.TryGetValue(key,out var m)?m:null;
        public readonly Material Surface;
        public readonly Thumbnails Previews;
        public Mesh this[string key]=>meshes[key];
        public bool Has(string key)=>meshes.ContainsKey(key);
        // Für diese Modelle entstehen Vorschaubilder.
        public ModelLibrary(byte[] data,ICollection<string> previews){
            var kept=new Dictionary<string,(byte[],byte[])>();
            Surface=new Material(Resources.Load<Material>("Architecture")){enableInstancing=true};
            using var source=new GZipStream(new MemoryStream(data),CompressionMode.Decompress);
            using var input=new BinaryReader(source);
            if(input.ReadInt32()!=Magic)throw new InvalidDataException("Delta.bytes ist veraltet, bitte Tools/modelle.mjs ausführen");
            int count=input.ReadInt32();
            Vector3 Vector()=>new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            for(int i=0;i<count;i++){
                string name=Encoding.ASCII.GetString(input.ReadBytes(input.ReadInt32()));
                int n=input.ReadInt32();
                var low=Vector();var high=Vector();Vector();
                var bounds=new Bounds();bounds.SetMinMax(low,high);
                var vertices=Bytes(input,n*Stride);
                int triangles=input.ReadInt32();
                var indices=Bytes(input,triangles*4);
                if(previews.Contains(name))kept[name]=(vertices,indices);
                var m=new Mesh{name=name};
                const MeshUpdateFlags quiet=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
                m.SetVertexBufferParams(n,layout);m.SetVertexBufferData(vertices,0,0,vertices.Length,0,quiet);
                m.SetIndexBufferParams(triangles,IndexFormat.UInt32);m.SetIndexBufferData(indices,0,0,indices.Length,quiet);
                m.subMeshCount=1;m.SetSubMesh(0,new SubMeshDescriptor(0,triangles){bounds=bounds,vertexCount=n},quiet);
                m.bounds=bounds;m.UploadMeshData(true);meshes[name]=m;
                if(name.StartsWith("far_"))distant[name.Substring(4)]=m;
            }
            Previews=new Thumbnails(kept);
        }
        static byte[] Bytes(BinaryReader input,int size){
            var b=input.ReadBytes(size);
            if(b.Length!=size)throw new EndOfStreamException("Delta.bytes ist unvollständig");
            return b;
        }
        public static Color ColorOf(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        // Eckenfarbe wie im Modellpaket: Wurzel der linearen Farbe, Alpha = Oberflächenart·16
        public static Color32 Paint(string hex,int skin){
            var c=ColorOf(hex).linear;
            return new Color(Mathf.Sqrt(c.r),Mathf.Sqrt(c.g),Mathf.Sqrt(c.b),skin*16/255f);
        }
        public void Dispose(){
            Previews.Dispose();
            foreach(var m in meshes.Values)Object.Destroy(m);
            Object.Destroy(Surface);
        }
    }
}
