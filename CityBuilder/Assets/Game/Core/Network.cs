using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public enum JunctionRule { Automatic, Signals, Roundabout, Priority }
    public sealed class Junction
    {
        public Point P;
        public float H,Radius;
        public int Component;
        public JunctionRule Rule;
        public int Arms;
        public int EastGreen=9,NorthGreen=9;
        public bool Signals=>Arms>=3&&(Rule==JunctionRule.Signals||Rule==JunctionRule.Automatic&&Arms>=4);
        // Kreisverkehr: Halbmesser der äußeren und der inneren Spur und der Mittelinsel
        public bool Circle=>Arms>=3&&Rule==JunctionRule.Roundabout;
        public float Ring;
        public float Inner=>Radius>=10&&Ring>6?Ring-3.3f:Ring;
        public float Island=>Max(.8f,Inner-1.95f);
        // Mit Vorfahrtsregeln. Auf der Autobahn wird nur eingefädelt, dort hält niemand an.
        internal bool Managed;
        internal List<(float angle,Road road,int sign,float curb)> Rays=new List<(float,Road,int,float)>(); // Zufahrten gegen den Uhrzeigersinn
        internal readonly Dictionary<(int,int,bool),Way> Ways=new Dictionary<(int,int,bool),Way>();
        internal readonly List<(Vehicle car,Way path)> Busy=new List<(Vehicle,Way)>();
        internal readonly List<Vehicle> Near=new List<Vehicle>(),Walkers=new List<Vehicle>();
        internal Vehicle Eager;
        // Zwischenstand der Wegsuche, gilt nur für die Suche mit dieser Nummer
        internal int Search;
        internal float Score,Rest;
        internal bool Open;
        internal Junction Prior;
        internal Hop Via;
        public bool Green(Point tangent,float clock,Road incoming=null){
            if(!Signals)return true;
            bool horizontal=incoming?.Region==RegionalRoad.Slip||Abs(tangent.X)>Abs(tangent.Z);
            float phase=(clock+Abs(P.X+P.Z)*.023f)%(EastGreen+NorthGreen);
            return (phase<EastGreen)==horizontal;
        }
        public List<Hop> Exits=new List<Hop>();
        public HashSet<int> Streets=new HashSet<int>();
        public bool Crossing=>Streets.Count>1;
    }
    public struct Hop{
        public Road Link;
        public float From,To;
        public Junction End;
        public float Length=>Abs(To-From);
        public int Direction=>To>=From?1:-1;
        public Hop(Road road,float a,float b,Junction end){Link=road;From=a;To=b;End=end;}
    }

    public sealed class Network
    {
        public readonly List<Junction> Nodes=new List<Junction>();
        public readonly Dictionary<int,List<(float s,Junction node)>> Marks=new Dictionary<int,List<(float,Junction)>>();
        public int Mainland=-1;
        public int Revision{get;private set;}
        internal int Changes{get;private set;} // zählt auch geänderte Kreuzungsregeln
        readonly Dictionary<(int x,int z),JunctionRule> rules=new Dictionary<(int,int),JunctionRule>();
        readonly Dictionary<(int,int),(int east,int north)> timings=new Dictionary<(int,int),(int,int)>();
        public void SetTiming(Junction node,int east,int north){
            if(node==null||node.Arms<3||!Nodes.Contains(node)||node.Streets.All(id=>index[id].Outside))return;
            node.EastGreen=Clamp(east,5,30);node.NorthGreen=Clamp(north,5,30);
            timings[Key(node.P)]=(node.EastGreen,node.NorthGreen);
        }
        static (int,int) Key(Point p)=>((int)Round(p.X*10),(int)Round(p.Z*10));
        public void SetRule(Junction node,JunctionRule rule){
            if(node==null||node.Arms<3||!Nodes.Contains(node)||!Enum.IsDefined(typeof(JunctionRule),rule)||
               node.Streets.All(id=>index[id].Outside))return;
            node.Rule=rule;node.Ways.Clear();Changes++;
            if(rule==JunctionRule.Automatic)rules.Remove(Key(node.P));else rules[Key(node.P)]=rule;
        }
        public int Component(int road)=>Marks.TryGetValue(road,out var list)?list[0].node.Component:-2;
        readonly Dictionary<int,Road> index=new Dictionary<int,Road>();
        readonly HashSet<int> accessible=new HashSet<int>();
        readonly HashSet<Junction> entry=new HashSet<Junction>(),exit=new HashSet<Junction>();
        public Road Link(int id)=>index.TryGetValue(id,out var r)?r:null;
        public bool Connected(int road)=>accessible.Contains(road);
        public bool Connected(int road,float s){
            if(!Connected(road))return false;
            if(index[road].Type!=Street.Einbahn)return true;
            var list=Marks[road];
            for(int i=1;i<list.Count;i++)
                if(s<=list[i].s&&s>=list[i-1].s&&entry.Contains(list[i-1].node)&&exit.Contains(list[i].node))return true;
            return false;
        }
        public static IEnumerable<(float a,float b,Point p)> Intersections(Road a,Road b){
            for(int i=0;i<a.Last;i++){
                var p=a.Points[i];var r=a.Points[i+1]-p;
                for(int j=0;j<b.Last;j++){
                    var delta=b.Points[j]-p;
                    // Punkte liegen höchstens eine Schrittweite auseinander, die nächsten können also übersprungen werden.
                    float far=Max(Abs(delta.X),Abs(delta.Z))-6.1f;
                    if(far>0){j+=(int)(far/(b.Step*1.01f+.001f));continue;}
                    var s=b.Points[j+1]-b.Points[j];float den=r.Cross(s);
                    if(Abs(den)<.00001f)continue;
                    float t=delta.Cross(s)/den,u=delta.Cross(r)/den;
                    if(t<-.00001f||u<-.00001f||t>1.00001f||u>1.00001f)continue;
                    yield return (Clamp((i+t)*a.Step,0,a.Length),Clamp((j+u)*b.Step,0,b.Length),p+r*t);
                }
            }
        }
        // Wo sich zwei Straßen schneiden oder berühren, bleibt gleich, solange beide stehen.
        // Deshalb wird nach einem Bauschritt nur für die neue Straße gesucht.
        sealed class Contact{public (float a,float b,Point p)[] Hits;public float[] Tips;}
        Dictionary<(Road,Road),Contact> contacts=new Dictionary<(Road,Road),Contact>();
        static Contact Find(Road a,Road b){
            // Ein gerundeter Endpunkt an einer Kurve kann eine kleine Lücke lassen. NaN heißt: Dieses Ende berührt die andere Straße nicht.
            static float Touch(Road line,Point tip){
                if(!line.NearBounds(tip,.5f))return float.NaN;
                float s=line.Closest(tip,out var distance);return distance<.45f?s:float.NaN;
            }
            return new Contact{Hits=Intersections(a,b).ToArray(),Tips=new[]{Touch(a,b.A),Touch(a,b.B),Touch(b,a.A),Touch(b,a.B)}};
        }
        Junction Attach(Road r,float s,Point p,Junction node=null){
            if(node==null)node=Nodes.Find(j=>(j.P-p).Squared<1.44f);
            if(node==null){node=new Junction{P=p};Nodes.Add(node);}
            if(node.Streets.Add(r.Id)){
                r.At(s,out float h,out _);node.H=Max(h,node.H);node.Radius=Max(node.Radius,r.Half);
                Marks[r.Id].Add((s,node));
            }
            return node;
        }
        // Platz für einen Kreisverkehr: Abstand der Mitte zum nächsten Bordstein zwischen zwei benachbarten Zufahrten
        void Measure(Junction node){
            var rays=node.Rays;
            foreach(int id in node.Streets){
                var r=index[id];var marks=Marks[id];int k=marks.FindIndex(m=>m.node==node);if(k<0)continue;
                float s=marks[k].s;
                for(int sign=-1;sign<=1;sign+=2){
                    if(k+sign<0||k+sign>=marks.Count)continue;
                    r.At(s+sign*Min(node.Radius,Abs(marks[k+sign].s-s)*.5f),out _,out var dir);dir=dir*sign;
                    rays.Add((MathF.Atan2(dir.Z,dir.X),r,sign,r.Half-r.Walk));
                }
            }
            rays.Sort((a,b)=>a.angle.CompareTo(b.angle));
            float clear=node.Radius*2;
            for(int i=0;i<rays.Count;i++){
                var a=rays[i];var b=rays[(i+1)%rays.Count];
                float turn=b.angle-a.angle;if(turn<=0)turn+=2*MathF.PI;
                clear=Min(clear,turn>2.7f?Min(a.curb,b.curb):MathF.Sqrt(Max(0,a.curb*a.curb+b.curb*b.curb+2*a.curb*b.curb*MathF.Cos(turn)))/Max(.1f,MathF.Sin(turn)));
            }
            node.Ring=Max(2.2f,clear-1.15f);
            node.Managed=node.Streets.All(id=>index[id].Region!=RegionalRoad.Main);
        }
        public void Rebuild(List<Road> roads){
            Changes++;Nodes.Clear();Marks.Clear();index.Clear();
            foreach(var r in roads){
                index.Add(r.Id,r);Marks[r.Id]=new List<(float,Junction)>();
                Attach(r,0,r.A);Attach(r,r.Length,r.B);
            }
            var known=contacts;contacts=new Dictionary<(Road,Road),Contact>();
            for(int i=0;i<roads.Count;i++)for(int j=0;j<i;j++){
                var a=roads[i];var b=roads[j];if(!a.BoundsIntersect(b))continue;
                if((a.Region==RegionalRoad.Main&&b.Region==RegionalRoad.Flyover)||
                   (b.Region==RegionalRoad.Main&&a.Region==RegionalRoad.Flyover))continue;
                if(!known.TryGetValue((a,b),out var contact))contact=Find(a,b);
                contacts[(a,b)]=contact;
                foreach(var hit in contact.Hits)Attach(b,hit.b,hit.p,Attach(a,hit.a,hit.p));
                void Touch(int tip,Road line,Point p){if(!float.IsNaN(contact.Tips[tip]))Attach(line,contact.Tips[tip],p);}
                Touch(0,a,b.A);Touch(1,a,b.B);Touch(2,b,a.A);Touch(3,b,a.B);
            }
            foreach(var r in roads){
                var m=Marks[r.Id];m.Sort((a,b)=>a.s.CompareTo(b.s));
                for(int i=1;i<m.Count;i++){
                    var a=m[i-1];var b=m[i];
                    a.node.Arms++;b.node.Arms++;
                    a.node.Exits.Add(new Hop(r,a.s,b.s,b.node));
                    if(r.Type!=Street.Einbahn)b.node.Exits.Add(new Hop(r,b.s,a.s,a.node));
                }
            }
            foreach(var n in Nodes)if(n.Arms>=3){Measure(n);if(rules.TryGetValue(Key(n.P),out var rule))n.Rule=rule;
                if(timings.TryGetValue(Key(n.P),out var timing)){n.EastGreen=timing.east;n.NorthGreen=timing.north;}}
            var current=Nodes.Where(n=>n.Arms>=3).Select(n=>Key(n.P)).ToHashSet();
            foreach(var k in timings.Keys.ToList())if(!current.Contains(k))timings.Remove(k);
            foreach(var k in rules.Keys.ToList())if(!current.Contains(k))rules.Remove(k);
            int component=0;
            var queue=new Queue<Junction>();
            foreach(var node in Nodes)if(node.Component==0){
                node.Component=++component;queue.Enqueue(node);
                while(queue.Count>0){
                    var n=queue.Dequeue();
                    foreach(int id in n.Streets)foreach(var m in Marks[id])if(m.node.Component==0){
                        m.node.Component=component;queue.Enqueue(m.node);
                    }
                }
            }
            RefreshAccess();
        }
        // A service or household needs both an inbound and an outbound route.
        // Traverse the directed graph and its transpose once per road change.
        public void RefreshAccess(){
            Revision++;Mainland=-1;
            entry.Clear();exit.Clear();accessible.Clear();
            var incoming=new Dictionary<Junction,List<Junction>>();
            var queue=new Queue<Junction>();
            foreach(var n in Nodes)incoming.Add(n,new List<Junction>());
            bool Drive(Road r)=>r.Type!=Street.Radweg&&!r.Flooded;
            foreach(var n in Nodes){
                foreach(var h in n.Exits)if(Drive(h.Link))incoming[h.End].Add(n);
                if(!n.Streets.Any(id=>index[id].Outside&&Drive(index[id])))continue;
                Mainland=n.Component;
                entry.Add(n);exit.Add(n);queue.Enqueue(n);
            }
            while(queue.Count>0){
                var n=queue.Dequeue();
                foreach(var h in n.Exits)if(Drive(h.Link)&&entry.Add(h.End))queue.Enqueue(h.End);
            }
            foreach(var n in exit)queue.Enqueue(n);
            while(queue.Count>0){
                var n=queue.Dequeue();
                foreach(var prior in incoming[n])if(exit.Add(prior))queue.Enqueue(prior);
            }
            foreach(var n in entry)foreach(var h in n.Exits)
                if(Drive(h.Link)&&exit.Contains(h.End))accessible.Add(h.Link.Id);
        }
        // Als Teilstücke zurückgeben, damit auch auf derselben Straße jede Ampel beachtet wird.
        public void AppendSegment(List<Hop> path,Road road,float from,float to,Junction end){
            var marks=Marks[road.Id];int sign=to>=from?1:-1;
            for(int j=0;j<marks.Count;j++){
                var m=marks[sign>0?j:marks.Count-1-j];
                if((m.s-from)*sign<.01f||(to-m.s)*sign<.01f)continue;
                path.Add(new Hop(road,from,m.s,m.node));from=m.s;
            }
            if(Abs(from-to)>.001f)path.Add(new Hop(road,from,to,end));
        }
        int search;
        readonly List<Junction> open=new List<Junction>();
        public List<Hop> Route(Road start,float from,Road target,float to,bool walk=false,bool tram=false){
            if(start==null||target==null||!Marks.ContainsKey(start.Id)||!Marks.ContainsKey(target.Id)||Component(start.Id)!=Component(target.Id))return null;
            bool Allowed(Road r)=>!r.Flooded&&(tram?r.Type==Street.Allee||r.Type==Street.Boulevard:walk?!r.Outside&&r.Type!=Street.Schnellstrasse:r.Type!=Street.Radweg);
            float Cost(Road r,float d)=>Abs(d)*(1+Min(4,r.Flow*.045f))/(walk?1.55f:r.Speed*Max(.38f,r.Condition));
            if(!Allowed(start)||!Allowed(target))return null;
            if(start==target && (walk||to>=from||start.Type!=Street.Einbahn)){
                var direct=new List<Hop>();AppendSegment(direct,start,from,to,null);
                return direct.Count==0?null:direct;
            }
            open.Clear();search++;
            var end=target.At(to,out _,out _);
            void Offer(Junction prior,Hop leg,float cost){
                var node=leg.End;
                if(node.Search!=search){node.Search=search;node.Open=false;node.Rest=(node.P-end).Length/40;}
                else if(node.Score<=cost)return;
                node.Score=cost;node.Prior=prior;node.Via=leg;
                if(!node.Open){node.Open=true;open.Add(node);}
            }
            var begin=Marks[start.Id];
            for(int i=0;i<begin.Count;i++){
                var m=begin[i];
                if(m.s<from && (start.Type==Street.Einbahn&&!walk||i+1<begin.Count && begin[i+1].s<=from))continue;
                if(m.s>from && i>0 && begin[i-1].s>=from)continue;
                Offer(null,new Hop(start,from,m.s,m.node),Cost(start,from-m.s));
            }
            float best=float.MaxValue;Junction last=null;float lastS=0;
            while(open.Count>0){
                int pick=0;float low=float.MaxValue;
                for(int i=0;i<open.Count;i++){
                    float f=open[i].Score+open[i].Rest;
                    if(f<low){low=f;pick=i;}
                }
                if(low>=best)break;
                var n=open[pick];open.RemoveAt(pick);n.Open=false;
                if(n.Streets.Contains(target.Id)){
                    float s=Marks[target.Id].Find(m=>m.node==n).s;
                    float sum=n.Score+Cost(target,s-to);
                    if(sum<best && (walk || target.Type!=Street.Einbahn || s<=to)){best=sum;last=n;lastS=s;}
                }
                foreach(var hop in n.Exits)if(Allowed(hop.Link))
                    Offer(n,hop,n.Score+Cost(hop.Link,hop.Length)+(n.Exits.Count>2?2:0));
                if(walk)foreach(int id in n.Streets){
                    var list=Marks[id];int i=list.FindIndex(m=>m.node==n);
                    if(i<=0)continue;
                    foreach(var reverse in list[i-1].node.Exits)if(reverse.End==n && reverse.Link.Type==Street.Einbahn&&Allowed(reverse.Link))
                        Offer(n,new Hop(reverse.Link,reverse.To,reverse.From,list[i-1].node),n.Score+Cost(reverse.Link,reverse.Length));
                }
            }
            if(last==null)return null;
            var path=new List<Hop>();
            while(last!=null){path.Add(last.Via);last=last.Prior;}
            path.Reverse();path.RemoveAll(h=>h.Length<.001f);
            AppendSegment(path,target,lastS,to,null);
            return path.Count==0?null:path;
        }
    }
}
