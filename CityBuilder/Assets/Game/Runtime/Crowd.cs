using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flutwerk
{
    // Viele Exemplare eines Modells mit eigener Farbe und Bewegung; gezeichnet in Paketen zu höchstens 1023.
    public sealed class Crowd
    {
        public const float Whole=1,Part=2,Walk=3,Fly=4,Info=5,Ghost=6;
        const int Batch=511;
        static readonly Plane[] view=new Plane[6];
        static Vector3 cameraPosition;
        public static void BeginView(Camera camera){
            cameraPosition=camera.transform.position;
            GeometryUtility.CalculateFrustumPlanes(camera,view);
        }
        public static float DistanceSquared(Vector3 center)=>(cameraPosition-center).sqrMagnitude;
        // A draw call containing hundreds of instances has just one culling box in
        // Unity. Reject individual off-screen instances, with room for their shadows.
        public static bool Visible(Vector3 center,float radius){
            for(int i=0;i<6;i++)if(view[i].GetDistanceToPoint(center)<-radius)return false;
            return true;
        }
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
            int n=0;
            float radius=mesh.bounds.extents.magnitude*2+8;
            for(int i=0;i<matrices.Count;i++){
                var m=matrices[i];
                if(lit&&!Visible(m.GetColumn(3),radius))continue;
                upload[n]=m;tints[n]=tint[i];moves[n]=move[i];n++;
                if(n==Batch){Send(rp,mesh,n);n=0;}
            }
            if(n!=0)Send(rp,mesh,n);
        }
        // Ein einzelnes Modell mit Farbe, etwa die Bauvorschau. Ohne Sichtprüfung, weil Straßen in Weltkoordinaten vorliegen.
        public void One(Mesh mesh,Material material,Matrix4x4 matrix,Vector4 color,bool shadow=true){
            upload[0]=matrix;tints[0]=color;moves[0]=Vector4.zero;
            Send(new RenderParams(material){matProps=block,shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off},mesh,1);
        }
        void Send(RenderParams rp,Mesh mesh,int n){
            block.SetVectorArray(tintId,tints);block.SetVectorArray(moveId,moves);
            Graphics.RenderMeshInstanced(rp,mesh,0,upload,n);
        }
    }
}
