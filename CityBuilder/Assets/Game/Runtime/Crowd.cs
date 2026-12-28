using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flutwerk
{
    // Viele Exemplare eines Modells mit eigener Farbe und Bewegung; gezeichnet in Paketen zu höchstens 1023.
    public sealed class Crowd
    {
        public const float Whole=1,Part=2,Walk=3,Fly=4;
        const int Batch=1023;
        static readonly int tintId=Shader.PropertyToID("_FwTint"),moveId=Shader.PropertyToID("_FwMove");
        static readonly Matrix4x4[] upload=new Matrix4x4[Batch];
        static readonly Vector4[] tints=new Vector4[Batch],moves=new Vector4[Batch];
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        readonly List<Matrix4x4> matrices=new List<Matrix4x4>();
        readonly List<Vector4> tint=new List<Vector4>(),move=new List<Vector4>();
        public int Count=>matrices.Count;
        public void Clear(){matrices.Clear();tint.Clear();move.Clear();}
        public void Add(Matrix4x4 m)=>Add(m,Vector4.zero,Vector4.zero);
        public void Add(Matrix4x4 m,Vector4 color,Vector4 motion=default){matrices.Add(m);tint.Add(color);move.Add(motion);}
        public static Vector4 Tint(string hex,float mode){Vector4 c=ModelLibrary.ColorOf(hex).linear;c.w=mode;return c;}
        public void Draw(Mesh mesh,Material material,bool shadow=true,bool lit=true){
            var rp=new RenderParams(material){matProps=block,shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=lit,lightProbeUsage=LightProbeUsage.Off};
            for(int i=0;i<matrices.Count;i+=Batch){
                int n=Mathf.Min(Batch,matrices.Count-i);
                matrices.CopyTo(i,upload,0,n);tint.CopyTo(i,tints,0,n);move.CopyTo(i,moves,0,n);
                block.SetVectorArray(tintId,tints);block.SetVectorArray(moveId,moves);
                Graphics.RenderMeshInstanced(rp,mesh,0,upload,n);
            }
        }
    }
}
