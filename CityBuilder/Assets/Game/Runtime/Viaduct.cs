using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    // Geometry is built once on topology changes. Positive offsets follow the local road normal.
    public sealed class Viaduct
    {
        readonly List<Vector3> pos=new List<Vector3>();
        readonly List<Color32> paint=new List<Color32>();
        readonly List<int> ix=new List<int>();
        readonly Dictionary<string,Color32> colors=new Dictionary<string,Color32>();
        const string Steel="34616a",Cement="b8b6a9",Paint="e1dfcf",Paving="afa99b",Asphalt="4c5154";
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,string color){
            if(!colors.TryGetValue(color,out var u)){
                int skin=color[0]=='*'?2:color==Asphalt||color=="646664"||color=="9f5646"?7:color==Paving?9:0;
                colors[color]=u=ModelLibrary.Paint(color.TrimStart('*'),skin);
            }
            int i=pos.Count;pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
            for(int j=0;j<4;j++)paint.Add(u);
            ix.Add(i);ix.Add(i+1);ix.Add(i+2);ix.Add(i);ix.Add(i+2);ix.Add(i+3);
        }
        public Mesh Finish(){
            var mesh=new Mesh{name="Straßenbau",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(pos);mesh.SetColors(paint);mesh.SetTriangles(ix,0);mesh.RecalculateNormals();
            mesh.RecalculateBounds();mesh.UploadMeshData(true);return mesh;
        }
        public static Vector3 V(Point p,float y)=>new Vector3(p.X,y,p.Z);
        static Vector3 At(Road road,float s,float side,float height){
            var p=road.At(s,out var y,out var dir);
            return V(p+dir.Left*side,height+y);
        }
        void Strip(Road r,float a,float b,float x,float width,float height,string color){
            float w=width*.5f;
            Face(At(r,a,x-w,height),At(r,a,x+w,height),At(r,b,x+w,height),At(r,b,x-w,height),color);
        }
        void Beam(Road r,float a,float b,float x,float width,float bottom,float height,string color,float rise=0,bool cap=true){
            float w=width*.5f;
            var up=Vector3.up*height;
            var p=At(r,a,x-w,bottom);var q=At(r,a,x+w,bottom);
            var u=At(r,b,x+w,bottom+rise);var v=At(r,b,x-w,bottom+rise);
            Face(p+up,q+up,u+up,v+up,color);Face(p,v,u,q,color);
            Face(p,p+up,v+up,v,color);Face(q,u,u+up,q+up,color);
            if(cap){Face(p,q,q+up,p+up,color);Face(v,v+up,u+up,u,color);}
        }
        public void Add(Town city,Road r,bool plan=false){
            var marks=plan?null:city.Graph.Marks[r.Id];
            float w=r.Half;
            float walk=r.Type==Street.Schnellstrasse?.9f:r.Type==Street.Radweg?.15f:w>=6?1.8f:1.04f;
            float curb=w-walk;
            string asphalt=r.Type==Street.Radweg?"9f5646":r.Type==Street.Wohnweg?"646664":Asphalt;
            bool separated=r.Type==Street.Schnellstrasse || r.Type==Street.Boulevard;
            for(int i=0;i<r.Last;i++){
                float a=i*r.Step,b=(i+1)*r.Step,mid=(a+b)*.5f;
                bool deck=r.Deck[i]&&r.Deck[i+1];
                float junction=999;
                if(marks!=null)foreach(var m in marks)if(m.node.Crossing)junction=Min(junction,Abs(mid-m.s)-m.node.Radius);
                Strip(r,a,b,0,w*2,0,asphalt);
                if(junction>0){
                    if(w>=5 && r.Type!=Street.Einbahn){
                        if(separated)Beam(r,a,b,0,.7f,0,.27f,Cement,0,false);
                        else if(i%3==0)Strip(r,a,b,0,.15f,.022f,Paint);
                    }
                    for(int side=-1;side<=1;side+=2){
                        Beam(r,a,b,side*(w-walk/2),walk,-.1f,.24f,Paving,0,false);
                        Strip(r,a,b,side*(curb+.065f),.13f,.155f,"d5d0c4");
                        if(w>=5)Strip(r,a,b,side*(curb-.25f),.13f,.027f,Paint);
                        if(w>=10 && i%3==0)Strip(r,a,b,side*curb*.5f,.14f,.023f,Paint);
                        if(w>=13 && i%3==0)Strip(r,a,b,side*curb*.77f,.125f,.023f,Paint);
                    }
                    if(junction<r.Step && r.Type!=Street.Schnellstrasse)
                        for(float x=-curb+.6f;x<curb;x+=1.02f)Strip(r,a+.3f,b-.3f,x,.45f,.038f,Paint);
                }
                if(deck)continue;
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 Base(float s){
                        var top=At(r,s,w*sign,0);
                        float ground=city.Land.Height(top.x,top.z);
                        float outwards=Max(.5f,top.y-ground)*(r.Type==Street.Deich?1.72f:.7f);
                        var p=At(r,s,(w+outwards)*sign,0);
                        p.y=city.Land.Height(p.x,p.z)-.25f;return p;
                    }
                    var aa=At(r,a,w*sign,0);var bb=At(r,b,w*sign,0);
                    var la=Base(a);var lb=Base(b);
                    string rock=r.Type==Street.Deich?"7e9858":"817966";
                    if(sign>0)Face(aa,la,lb,bb,rock);else Face(aa,bb,lb,la,rock);
                }
            }
            foreach(var span in r.Spans)Bridge(city,r,span.first,span.last);
        }
        void Bridge(Town city,Road r,int first,int last){
            float w=r.Half,start=first*r.Step,end=last*r.Step,len=end-start;
            for(int i=first;i<last;i++){
                float a=i*r.Step,b=(i+1)*r.Step;
                Beam(r,a,b,0,w*2,-.63f,.61f,Cement,0,false);
                for(int side=-1;side<=1;side+=2){
                    float x=side*(w-.2f);
                    Beam(r,a,b,side*w*.58f,w*.37f,-1.47f,.88f,Steel,0,false);
                    Beam(r,a,b,x,.35f,0,.45f,Cement,0,false);
                    Beam(r,a,b,x,.11f,1.22f,.13f,Steel,0,false);
                    Beam(r,a,b,x,.07f,.84f,.07f,Steel,0,false);
                    Beam(r,a-.07f,a+.07f,x,.13f,.45f,.82f,Steel);
                }
            }
            foreach(float s in new[]{start,end}){
                Beam(r,s-1.6f,s+1.6f,0,w*2,-9,8.85f,"968e82");
                Strip(r,s-.12f,s+.12f,0,w*2,.03f,Steel);
            }
            bool arch=len>=86 && w>=5;
            int bays=Max(1,CeilToInt(len/(arch?156:38)));
            float bay=len/bays;
            for(int i=1;i<bays;i++){
                float s=start+bay*i;
                Beam(r,s-1.4f,s+1.4f,0,w*1.72f,-2.36f,.93f,Cement);
                for(int side=-1;side<=1;side+=2){
                    float x=w*.48f*side;
                    var p=At(r,s,x,0);
                    float baseY=Min(-3,city.Land.Height(p.x,p.z)-p.y-1);
                    Beam(r,s-1.1f,s+1.1f,x,1.62f,baseY,-baseY-2.28f,Cement);
                    Beam(r,s-1.7f,s+1.7f,x,2.7f,baseY,1.45f,"7a827f");
                }
            }
            if(!arch)return;
            for(int j=0;j<bays;j++){
                float a=start+j*bay;
                float Arc(float u)=>4*u*(1-u)*Min(26,bay*.173f);
                for(int i=0;i<40;i++){
                    float u=i/40f,v=(i+1)/40f,h=Arc(u),s=a+u*bay;
                    for(int side=-1;side<=1;side+=2){
                        float x=side*(w-.34f);
                        Beam(r,s,a+v*bay,x,.86f,h,.94f,"387882",Arc(v)-h,false);
                        if(i%2==0&&h>1)Beam(r,s-.063f,s+.063f,x,.13f,.54f,h-.5f,"c7d4d0");
                        if(i%4==0)Beam(r,s-.125f,s+.125f,x,.26f,h+.94f,.19f,"*ffe6be");
                    }
                    if(i%5==0&&h>6.5f)Beam(r,s-.26f,s+.26f,0,2*w-.54f,h,.55f,Steel);
                }
            }
        }
        public void Crossings(Network network){
            foreach(var node in network.Nodes){
                if(!node.Crossing)continue;
                var center=V(node.P,node.H+.05f);
                Vector3 Edge(int i)=>center+new Vector3(Sin(i*PI/12),0,Cos(i*PI/12))*(node.Radius+.28f);
                for(int i=0;i<24;i++)Face(center,Edge(i),Edge(i+1),center,Asphalt);
            }
        }
    }
}
