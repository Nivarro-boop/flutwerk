using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Flutwerk.Viaduct;

namespace Flutwerk
{
    public sealed partial class CityRenderer
    {
        readonly Crowd vapour=new Crowd();
#if FLUTWERK_PREVIEW || UNITY_EDITOR
        public int PuffCount=>vapour.Count;
#endif
        readonly List<Vector4> meadow=new List<Vector4>();
        readonly List<Matrix4x4> grass=new List<Matrix4x4>();
        readonly List<Matrix4x4> redSignals=new List<Matrix4x4>(),greenSignals=new List<Matrix4x4>();
        readonly Dictionary<int,Road> roadIndex=new Dictionary<int,Road>();
        Mesh fronts;int frontState;Town frontsOf;
        float rotorClock,rotation;
        float RotorAngle(Town t,Lot b){
            // Integrate speed so a wind change never sends the blades backwards.
            float dt=Clamp(t.TrafficClock-rotorClock,0,.5f);
            rotorClock=t.TrafficClock;
            rotation=Repeat(rotation+dt*t.Wind*76,360);
            return rotation+b.Id*39;
        }
        void BuildFronts(Town t){
            roadIndex.Clear();
            foreach(var r in t.Roads)roadIndex.Add(r.Id,r);
            // Ein Ausbau ändert die Vorflächen nicht, nur neue oder verschwundene Häuser tun das.
            int state=t.RoadVersion;foreach(var l in t.Lots)if(l.Built)state=state*31+l.Id;
            if(fronts&&state==frontState&&frontsOf==t)return;
            frontState=state;frontsOf=t;
            if(fronts)Object.Destroy(fronts);
            if(t.Lots.Count>0)fronts=Frontages(t.Lots.FindAll(l=>l.Built&&roadIndex.ContainsKey(l.StreetId)),roadIndex);
        }
        void SeedGrass(Town t,bool[] blocked,int side){
            meadow.Clear();
            if(Quality==0)return;
            int seed=t.Land.Seed;
            void Scatter(float x,float z,float size){
                if(Abs(x)>1020||Abs(z)>1020||blocked[(int)((x+1024)/4)+side*(int)((z+1024)/4)])return;
                float y=t.Land.Height(x,z);
                if(y>1.3f)meadow.Add(new Vector4(x,y,z,size));
            }
            int count=Quality==1?4400:9400;
            for(int i=0;i<count;i++){
                float x=2040*Landscape.Hash(i,27,seed)-1020,z=2040*Landscape.Hash(i,28,seed)-1020;
                Scatter(x,z,.64f+Landscape.Hash(i,29,seed));
            }
            foreach(var r in t.Roads)for(int i=2;i<r.Last;i+=2){
                if(r.Deck[i])continue;
                var dir=r.Tangent(i);
                for(int sign=-1;sign<=1;sign+=2){
                    float u=Landscape.Hash(i*sign,r.Id,seed);
                    var p=r.Points[i]+dir.Left*((r.Half+5.25f+u*5.5f)*sign);
                    Scatter(p.X,p.Z,.8f+u*.44f);
                }
            }
        }
        void DrawStreetscape(Town t){
            if(fronts&&fronts.vertexCount>0)Graphics.RenderMesh(new RenderParams(Library.Surface),fronts,0,Matrix4x4.identity);
            if(Distance<330&&Quality>0){
                grass.Clear();
                float radius=Min(365,Distance*1.35f+118);
                foreach(var p in meadow){
                    float d=(Look.x-p.x)*(Look.x-p.x)+(Look.z-p.z)*(Look.z-p.z);
                    if(d>=radius*radius)continue;
                    float h=Clamp01((1-d/(radius*radius))*4)*Clamp01((330-Distance)/85);
                    grass.Add(Matrix4x4.TRS(p,Quaternion.Euler(0,p.w*831,0),new Vector3(p.w,p.w*h,p.w)));
                }
                Draw(Library["wiese"],Library.Surface,grass,false);
            }
            redSignals.Clear();greenSignals.Clear();
            foreach(var node in t.Graph.Nodes){
                if(!node.Signals)continue;
                foreach(int id in node.Streets){
                    var r=roadIndex[id];
                    if(r.Region==RegionalRoad.Main||r.Type==Street.Radweg||r.Type==Street.Schnellstrasse)continue;
                    float at=0;
                    foreach(var mark in t.Graph.Marks[id])if(mark.node==node){at=mark.s;break;}
                    for(int sign=r.Type==Street.Einbahn?1:-1;sign<=1;sign+=2){
                        float stop=at-sign*(node.Radius+3.46f);
                        if(stop<0||stop>r.Length)continue;
                        var p=r.At(stop,out var y,out var dir);
                        dir=dir*sign;p-=dir.Left*(r.Half-.74f);
                        var group=node.Green(dir,t.TrafficClock,r)?greenSignals:redSignals;
                        group.Add(Matrix4x4.TRS(V(p,y+.14f),Facing(dir*-1),Vector3.one));
                    }
                }
            }
            Draw(Library["signal_red"],Library.Surface,redSignals,Quality>0);
            Draw(Library["signal_green"],Library.Surface,greenSignals,Quality>0);
            vapour.Clear();
            var facing=Sky.Data.transform.rotation*Quaternion.Euler(90,0,0);
            foreach(var lot in t.Lots){
                if(!lot.Built)continue;
                if(lot.Fire){
                    Plume(lot,0,Library[lot.Model].bounds.max.y*.8f,0,5,32,true);
                    continue;
                }
                if(lot.Service==null||!Town.Operational(lot)||t.Output(lot,0)<=0)continue;
                switch(lot.Key){
                    case "heizkraft":
                        Plume(lot,12,32,-7,14,48);
                        Plume(lot,-8,40,-10,2.1f,21);Plume(lot,-16,40,-10,2.1f,19);break;
                    case "gas":Plume(lot,-6,27,8,2,23);Plume(lot,-14,27,8,2,21);break;
                    case "bio":Plume(lot,.8f,22,-12,1.8f,18);break;
                }
            }
            vapour.Draw(square,steam,false,false);
            void Plume(Lot l,float x,float y,float z,float diameter,float rise,bool smoke=false){
                var origin=V(l.P,l.Y)+Facing(l.Front)*new Vector3(x,y,z);
                int count=Quality==0?7:15;
                for(int i=0;i<count;i++){
                    float age=Repeat(t.TrafficClock/(rise*.28f)+l.Id*.37f+x*.16f+(float)i/count,1);
                    float drift=age*age*rise*t.Wind;
                    var p=origin+new Vector3(drift*.77f+Sin(i*23.4f)*age*2,age*rise,drift*.41f+Cos(i*12.6f)*age*1.8f);
                    float scale=diameter*(.83f+.46f*age)+age*rise*.5f;
                    float alpha=Clamp01(age*8)*(1-age)*(1-age)*8.6f/count;
                    var tint=smoke?new Vector4(.09f,.074f,.06f,alpha*1.75f):new Vector4(.86f,.91f,.93f,alpha);
                    vapour.Add(Matrix4x4.TRS(p,facing,Vector3.one*scale),tint);
                }
            }
        }
    }
}
