using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    // Zeichnet Vorschaubilder der Baukarten direkt aus den Modelldaten, im Hintergrund und unabhängig von Wetter und Tageszeit.
    public sealed class Thumbnails:IDisposable
    {
        public const int Width=176,Height=124;
        const int Sample=2,W=Width*Sample,H=Height*Sample,Stride=28;
        readonly ConcurrentDictionary<string,Color32[]> ready=new ConcurrentDictionary<string,Color32[]>();
        readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
        volatile bool stop;
        public Thumbnails(Dictionary<string,(byte[] vertices,byte[] indices)> models){
            Task.Run(()=>{
                foreach(var m in models){
                    if(stop)return;
                    try{ready[m.Key]=Render(m.Value.vertices,m.Value.indices);}
                    catch(Exception e){Debug.LogWarning("Vorschau "+m.Key+": "+e.Message);}
                }
            });
        }
        public Texture2D Get(string key){
            if(textures.TryGetValue(key,out var t))return t;
            if(!ready.TryRemove(key,out var pixels))return null;
            t=new Texture2D(Width,Height,TextureFormat.RGBA32,false){name="Vorschau "+key,wrapMode=TextureWrapMode.Clamp};
            t.SetPixels32(pixels);t.Apply(false,true);return textures[key]=t;
        }
        static float Fract(float x)=>x-Mathf.Floor(x);
        static float Hash(float a,float b)=>Fract(Mathf.Sin(a*12.9898f+b*78.233f)*43758.5453f);
        static Color32[] Render(byte[] vertices,byte[] indices){
            int n=vertices.Length/Stride;
            const float yaw=.62f,pitch=.5f;
            float sy=Mathf.Sin(yaw),cy=Mathf.Cos(yaw),sp=Mathf.Sin(pitch),cp=Mathf.Cos(pitch);
            // Blick von vorn rechts oben. Die Vorderseite der Modelle zeigt nach +z.
            var right=new Vector3(-cy,0,sy);var toEye=new Vector3(sy*cp,sp,cy*cp);var up=Vector3.Cross(right,toEye);if(up.y<0)up=-up;
            var sun=new Vector3(-.35f,.78f,.52f).normalized;
            var p=new Vector3[n];float x0=9e9f,x1=-9e9f,y0=9e9f,y1=-9e9f;
            for(int i=0;i<n;i++){
                int o=i*Stride;var v=new Vector3(BitConverter.ToSingle(vertices,o),BitConverter.ToSingle(vertices,o+4),BitConverter.ToSingle(vertices,o+8));
                p[i]=new Vector3(Vector3.Dot(v,right),Vector3.Dot(v,up),Vector3.Dot(v,toEye));
                x0=Min(x0,p[i].x);x1=Max(x1,p[i].x);y0=Min(y0,p[i].y);y1=Max(y1,p[i].y);
            }
            float scale=Min((W-12)/(x1-x0),(H-12)/(y1-y0)),ox=W*.5f-(x0+x1)*.5f*scale,oy=H*.5f-(y0+y1)*.5f*scale;
            var depth=new float[W*H];var color=new Vector4[W*H];
            for(int i=0;i<depth.Length;i++)depth[i]=float.NegativeInfinity;
            for(int t=0;t<indices.Length;t+=12){
                int ia=BitConverter.ToInt32(indices,t),ib=BitConverter.ToInt32(indices,t+4),ic=BitConverter.ToInt32(indices,t+8);
                Vector3 a=p[ia],b=p[ib],c=p[ic];
                float ax=a.x*scale+ox,ay=a.y*scale+oy,bx=b.x*scale+ox,by=b.y*scale+oy,cx=c.x*scale+ox,cyy=c.y*scale+oy;
                float area=(bx-ax)*(cyy-ay)-(by-ay)*(cx-ax);if(Abs(area)<1e-5f)continue;
                int lx=Max(0,FloorToInt(Min(ax,Min(bx,cx)))),hx=Min(W-1,CeilToInt(Max(ax,Max(bx,cx))));
                int ly=Max(0,FloorToInt(Min(ay,Min(by,cyy)))),hy=Min(H-1,CeilToInt(Max(ay,Max(by,cyy))));
                if(lx>hx||ly>hy)continue;
                int q=ia*Stride;
                var normal=new Vector3((sbyte)vertices[q+12],(sbyte)vertices[q+13],(sbyte)vertices[q+14]).normalized;
                if(Vector3.Dot(normal,toEye)<0)normal=-normal;
                var paint=new Vector3(vertices[q+16],vertices[q+17],vertices[q+18])/255f;paint=Vector3.Scale(paint,paint);
                int skin=RoundToInt(vertices[q+19]/16f);
                float light=.38f+.30f*(normal.y*.5f+.5f)+.95f*Max(0,Vector3.Dot(normal,sun));
                Vector2 Uv(int k)=>new Vector2(BitConverter.ToSingle(vertices,k*Stride+20),BitConverter.ToSingle(vertices,k*Stride+24));
                Vector2 ta=Uv(ia),tb=Uv(ib),tc=Uv(ic);
                for(int y=ly;y<=hy;y++)for(int x=lx;x<=hx;x++){
                    float px=x+.5f,py=y+.5f;
                    float u=((bx-px)*(cyy-py)-(by-py)*(cx-px))/area,v=((cx-px)*(ay-py)-(cyy-py)*(ax-px))/area,w=1-u-v;
                    if(u<-.001f||v<-.001f||w<-.001f)continue;
                    float z=u*a.z+v*b.z+w*c.z;int k=x+y*W;if(z<=depth[k])continue;
                    depth[k]=z;var tone=paint;float shade=light;
                    if(skin==1||skin==3||skin==4){
                        var uv=u*ta+v*tb+w*tc;var cell=skin==1?new Vector2(2.6f,3.1f):skin==3?new Vector2(3.2f,3.6f):new Vector2(1.7f,3.5f);
                        float gx=uv.x/cell.x,gy=uv.y/cell.y,fx=Fract(gx),fy=Fract(gy);
                        bool pane=skin==1?fx>.235f&&fx<.765f&&fy>.295f&&fy<.785f:skin==3?fx>.07f&&fx<.93f&&fy>.11f&&fy<.71f:fx>.07f&&fy>.135f;
                        if(pane){
                            float h=Hash(Mathf.Floor(gx),Mathf.Floor(gy));
                            tone=Vector3.Lerp(new Vector3(.10f,.20f,.30f),new Vector3(.34f,.52f,.66f),fy*.6f+h*.4f);shade=.65f+.4f*light;
                        }
                    }else if(skin==5)tone=new Vector3(.20f,.36f,.46f);
                    else if(skin==2)shade=Max(shade,1.15f);
                    else if(skin==8)tone=Vector3.Scale(tone,new Vector3(.25f,.5f,.75f));
                    color[k]=new Vector4(tone.x*shade,tone.y*shade,tone.z*shade,1);
                }
            }
            var result=new Color32[Width*Height];
            for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){
                var sum=Vector4.zero;
                for(int j=0;j<Sample;j++)for(int i=0;i<Sample;i++)sum+=color[x*Sample+i+(y*Sample+j)*W];
                if(sum.w<=0)continue;
                float S(float l)=>LinearToGammaSpace(Clamp01(l/sum.w));
                result[x+y*Width]=new Color(S(sum.x),S(sum.y),S(sum.z),sum.w/(Sample*Sample));
            }
            return result;
        }
        public void Dispose(){stop=true;foreach(var t in textures.Values)UnityEngine.Object.Destroy(t);}
    }
}
