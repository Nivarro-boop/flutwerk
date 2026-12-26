using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public sealed class Facility
    {
        public string Key,Name,Category,Cover,Info;
        public int Price,Upkeep,W,D,Jobs,Range,Dirt,Noise,Bonus,Drain;
        public int[] Output;
        public bool Shore;
        public Facility(string line){
            var v=line.Split('|');int N(int i)=>int.Parse(v[i]);
            Key=v[0];Name=v[1];Category=v[2];Price=N(3);Upkeep=N(4);W=N(5);D=N(6);Jobs=N(7);
            Output=new[]{N(8),N(9),N(10),N(11)};Cover=v[12];Range=N(13);Dirt=N(14);Noise=N(15);
            Shore=N(16)>0;Bonus=N(17);Drain=N(18);Info=v[19];
        }
        public static Dictionary<string,Facility> Read(string data)=>data.Trim().Split('\n').Select(l=>new Facility(l.Trim())).ToDictionary(f=>f.Key);
    }
    public sealed class Lot
    {
        public int Id,StreetId,Side,Level,Style,Residents,Staff,Age,Inventory,Vacant;
        public float S,Y,Width,Depth,Damage,Mood=65,Value=40,Pollution,WaterDepth,Progress,Profit;
        public Point P,Front;
        public string Key,District="";
        public bool Dense,Linked,Fire;
        public bool[] Supply={true,true,true,true};
        public Facility Service;
        public bool Built=>Level>0;
        public bool Home=>Key=="R";
        public int Capacity=>Level==0?0:Service!=null?Service.Jobs*Level:
            (Dense?new[]{0,26,40,58,77,104}[Level]:4+2*Level)*(Key=="I"?2:1);
        public string Model=>Service!=null?Key:Key+(Dense?"1":"0")+Level+(Style%3);
        public float Distance(Point p){
            Point d=p-P;
            float a=Max(0,Abs(d.Dot(Front))-Depth*.5f),b=Max(0,Abs(d.Dot(Front.Left))-Width*.5f);
            return MathF.Sqrt(a*a+b*b);
        }
        public bool Overlaps(Lot b){
            var delta=b.P-P;
            if(delta.Squared>5000)return false;
            bool Separated(Point axis)=>Abs(delta.Dot(axis))>.5f*(Abs(axis.Dot(Front))*Depth+Abs(axis.Dot(Front.Left))*Width+
                Abs(axis.Dot(b.Front))*b.Depth+Abs(axis.Dot(b.Front.Left))*b.Width)-.24f;
            return !Separated(Front)&&!Separated(Front.Left)&&!Separated(b.Front)&&!Separated(b.Front.Left);
        }
    }

    public sealed partial class Town
    {
        public readonly Dictionary<string,Facility> Catalog;
        public Landscape Land;
        public string Name="Marschhafen";
        public bool Sandbox;
        public int Hours=10,Next=1,Version,TerrainVersion;
        public double Money=130000;
        public int[] Tax={9,9,9,9};
        public List<Road> Roads=new List<Road>();
        public List<Lot> Lots=new List<Lot>();
        public Network Graph=new Network();
        public string Status="";
        public const string Zones="RCIO";
        public Town(Dictionary<string,Facility> catalog,int seed=11,int map=0){
            Catalog=catalog;Land=new Landscape(seed,map);
        }
        public Road Link(int id)=>Roads.Find(r=>r.Id==id);
        public Lot Plot(int id)=>Lots.Find(l=>l.Id==id);
        public bool CanPay(int amount)=>Sandbox||Money>=amount;
        public void Pay(int amount){if(!Sandbox)Money-=amount;}
        public Road Near(Point p,float range,out float s,bool access=false){
            Road best=null;s=0;
            foreach(var r in Roads){
                if(access&&!r.Lots)continue;
                float loc=r.Closest(p,out float dist);
                if(dist<range){best=r;s=loc;range=dist;}
            }
            return best;
        }
        public Point Snap(Point p){
            var node=Graph.Nodes.Find(n=>(n.P-p).Length<13);
            if(node!=null)return node.P;
            var r=Near(p,10,out float s);
            return r==null?p:r.At(s,out _,out _);
        }
        public Road Plan(Point a,Point ctrl,Point b,Street type,int replace=0){
            var road=new Road(Land,a,ctrl,b,type);
            if(road.Error!=null)return road;
            foreach(var other in Roads){
                if(other.Id==replace)continue;
                foreach(var hit in Network.Intersections(road,other)){
                    if(road.Elevated(hit.a)||other.Elevated(hit.b)){
                        road.Error="Keine Kreuzung auf Brücke oder Rampe";return road;
                    }
                    road.At(hit.a,out var h1,out var t1);other.At(hit.b,out var h2,out var t2);
                    if(Abs(h1-h2)>.65f){road.Error="Höhenunterschied an der Kreuzung";return road;}
                    if(Abs(t1.Dot(t2))>.94f && hit.a>2 && hit.a<road.Length-2){road.Error="Kreuzungswinkel zu klein";return road;}
                }
                int close=0;
                for(int i=0;i<=road.Last;i+=2){
                    var s=other.Closest(road.Points[i],out var d);
                    if(s>.1f && s<other.Length-.1f && d<other.Half+road.Half-.3f){
                        other.At(s,out _,out var dir);
                        if(Abs(dir.Dot(road.Tangent(i)))>.95f && ++close>=3){road.Error="Straßen überlappen";return road;}
                    }else close=0;
                }
            }
            foreach(var l in Lots)foreach(var p in road.Points)if(l.Distance(p)<road.Half-.1f){
                road.Error="Grundstück im Weg";return road;
            }
            if(!CanPay(road.Cost))road.Error="Budget reicht nicht";
            return road;
        }
        public bool AddRoad(Road r){
            if(r.Error!=null||r.Id!=0||!CanPay(r.Cost)){Status=r.Error??"Straße nicht baubar";return false;}
            r.Id=Next++;Roads.Add(r);Pay(r.Cost);Rebuild();return true;
        }
        public bool Upgrade(Road old,Street type){
            if(old==null || old.Outside || old.Type==type)return false;
            var r=Plan(old.A,old.Control,old.B,type,old.Id);
            if(r.Error!=null){Status=r.Error;return false;}
            if(!r.Lots && Lots.Any(l=>l.StreetId==old.Id)){Status="Gebäude brauchen eine Zufahrt";return false;}
            r.Id=old.Id;Pay(r.Cost);Roads[Roads.IndexOf(old)]=r;Rebuild();return true;
        }
        public void Rebuild(){
            Graph.Rebuild(Roads);Cars.Clear();Version++;
        }
        public bool CanSculpt(Point p,float radius){
            return Near(p,radius+17,out _)==null && Lots.All(l=>l.Distance(p)>radius+6);
        }
        public bool Terraform(Point p,float radius,float height){
            if(!CanSculpt(p,radius)){Status="Abstand zu Straßen und Gebäuden halten";return false;}
            if(!CanPay(320)){Status="Budget reicht nicht";return false;}
            Land.Sculpt(new Brush{At=p,Radius=radius,Height=height});TerrainVersion++;Version++;Pay(320);return true;
        }
        public Lot Proposal(Road r,float s,int side,string key,bool dense,out string error){
            Catalog.TryGetValue(key,out var service);
            float w=service?.W??16,d=service?.D??24;
            var edge=r.At(s,out _,out var dir);
            var front=dir.Left*(-side);
            var b=new Lot{Key=key,StreetId=r.Id,S=s,Side=side,Front=front,Service=service,Dense=dense,
                P=edge-front*(r.Half+d/2+.92f),Width=w-.45f,Depth=d-.45f,Level=service==null?0:1};
            error=null;
            if(r.Elevated(s)||!r.Lots)error="Keine Zufahrt auf Brücke oder Schnellstraße";
            if(s<w*.5f || s>r.Length-w*.5f)error="Zu nah am Straßenende";
            float lo=999,hi=-999;
            for(float i=-w/2;i<=w/2;i+=4)for(float j=-d/2;j<=d/2;j+=4){
                var p=b.P+front*j+front.Left*i;
                if(Max(Abs(p.X),Abs(p.Z))>1016)error="Außerhalb der Karte";
                float h=Land.Height(p);lo=Min(lo,h);hi=Max(hi,h);
            }
            b.Y=hi+.045f;
            if(lo<.35f||hi-lo>2.95f)error="Zu steil oder zu nass";
            if(service!=null && service.Shore){
                bool shore=false;
                for(int i=0;i<20;i++)if(Land.Height(b.P+new Point(MathF.Cos(i*.31416f),MathF.Sin(i*.31416f))*(48+d))<0)shore=true;
                if(!shore)error="Standort am Wasser nötig";
            }
            if(error==null)foreach(var other in Roads)foreach(var p in other.Points)
                if(b.Distance(p)<other.Half-.2f){error="Straße im Weg";break;}
            if(error==null && Lots.Exists(b.Overlaps))error="Grundstück belegt";
            if(service!=null && !CanPay(service.Price))error="Budget reicht nicht";
            if(service?.Category=="gross" && Lots.Exists(l=>l.Key==key))error="Wahrzeichen bereits gebaut";
            return b;
        }
        public Lot Preview(Point p,string key,bool dense,out string error){
            var r=Near(p,62,out var s,true);
            if(r==null){error="An einer Stadtstraße platzieren";return null;}
            var edge=r.At(s,out _,out var dir);
            if(!Catalog.ContainsKey(key))s=FloorToPlot(s);
            return Proposal(r,s,(p-edge).Dot(dir.Left)>0?1:-1,key,dense,out error);
        }
        float FloorToPlot(float s)=>MathF.Floor(s/16)*16+8;
        public void Insert(Lot l){
            l.Id=Next++;l.Style=(int)(Landscape.Hash(l.Id,4,Land.Seed)*999);
            Lots.Add(l);Pay(l.Service?.Price??0);Version++;
        }
        public int Zone(Point p,string key,bool dense,float radius){
            int n=0;
            foreach(var r in Roads)if(r.Lots){
                for(float s=8;s<r.Length;s+=16){
                    Point at=r.At(s,out _,out var dir);
                    if((at-p).Length>radius+28)continue;
                    for(int side=-1;side<=1;side+=2){
                        var mid=at+dir.Left*(side*(r.Half+13));
                        if((mid-p).Length>radius)continue;
                        var b=Proposal(r,s,side,key,dense,out var error);
                        if(error!=null)continue;Insert(b);n++;
                    }
                }
            }
            Status=n>0?n+" Grundstücke ausgewiesen":"Keine freien Bauflächen im Pinsel";
            return n;
        }
        public bool Remove(Point p){
            var b=Lots.Find(l=>l.Distance(p)<1.5f);
            if(b!=null){
                Lots.Remove(b);Pay(-(b.Service?.Price??0)/4);
                People.RemoveAll(a=>a.Home==b.Id);
                foreach(var a in People)if(a.Work==b.Id)a.Work=0;
                Version++;return true;
            }
            var r=Near(p,13,out _);
            if(r==null||r.Outside){Status="Kein abreißbares Objekt";return false;}
            if(Lots.Any(l=>l.StreetId==r.Id)){Status="Erst die angrenzenden Grundstücke abreißen";return false;}
            Roads.Remove(r);Pay(-r.Cost/5);Rebuild();return true;
        }
    }
}
