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
        public bool Signals=>Arms>=3&&(Rule==JunctionRule.Signals||Rule==JunctionRule.Automatic&&Arms>=4);
        public bool Green(Point tangent,float clock){
            if(!Signals)return true;
            bool horizontal=Abs(tangent.X)>Abs(tangent.Z);
            return ((int)((clock+Abs(P.X+P.Z)*.023f)/9)%2==0)==horizontal;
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
        readonly Dictionary<(int x,int z),JunctionRule> rules=new Dictionary<(int,int),JunctionRule>();
        static (int,int) Key(Point p)=>((int)Round(p.X*10),(int)Round(p.Z*10));
        public void SetRule(Junction node,JunctionRule rule){
            if(node==null||node.Arms<3||!Nodes.Contains(node))return;
            node.Rule=rule;
            if(rule==JunctionRule.Automatic)rules.Remove(Key(node.P));else rules[Key(node.P)]=rule;
        }
        public int Component(int road)=>Marks.TryGetValue(road,out var list)?list[0].node.Component:-2;
        public bool Connected(int road)=>Component(road)==Mainland;
        public static IEnumerable<(float a,float b,Point p)> Intersections(Road a,Road b){
            for(int i=0;i<a.Last;i++){
                var p=a.Points[i];var r=a.Points[i+1]-p;
                for(int j=0;j<b.Last;j++){
                    var delta=b.Points[j]-p;
                    if(Abs(delta.X)>6.1f || Abs(delta.Z)>6.1f) continue;
                    var s=b.Points[j+1]-b.Points[j];float den=r.Cross(s);
                    if(Abs(den)<.00001f)continue;
                    float t=delta.Cross(s)/den,u=delta.Cross(r)/den;
                    if(t<-.00001f||u<-.00001f||t>1.00001f||u>1.00001f)continue;
                    yield return (Clamp((i+t)*a.Step,0,a.Length),Clamp((j+u)*b.Step,0,b.Length),p+r*t);
                }
            }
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
        public void Rebuild(List<Road> roads){
            Revision++;Nodes.Clear();Marks.Clear();Mainland=-1;
            foreach(var r in roads){
                Marks[r.Id]=new List<(float,Junction)>();
                Attach(r,0,r.A);Attach(r,r.Length,r.B);
            }
            for(int i=0;i<roads.Count;i++)for(int j=0;j<i;j++){
                var a=roads[i];var b=roads[j];if(!a.BoundsIntersect(b))continue;
                foreach(var hit in Intersections(a,b))Attach(b,hit.b,hit.p,Attach(a,hit.a,hit.p));
                // Ein gerundeter Endpunkt an einer Kurve kann eine kleine Lücke lassen.
                void Touch(Road line,Point tip){
                    float s=line.Closest(tip,out var distance);
                    if(distance<.45f) Attach(line,s,tip);
                }
                Touch(a,b.A);Touch(a,b.B);Touch(b,a.A);Touch(b,a.B);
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
            foreach(var n in Nodes)if(n.Arms>=3&&rules.TryGetValue(Key(n.P),out var rule))n.Rule=rule;
            var current=Nodes.Where(n=>n.Arms>=3).Select(n=>Key(n.P)).ToHashSet();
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
            foreach(var r in roads)if(r.Outside)Mainland=Component(r.Id);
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
        public List<Hop> Route(Road start,float from,Road target,float to,bool walk=false,bool tram=false){
            if(start==null||target==null||!Marks.ContainsKey(start.Id)||!Marks.ContainsKey(target.Id)||Component(start.Id)!=Component(target.Id))return null;
            bool Allowed(Road r)=>!r.Flooded&&(tram?r.Type==Street.Allee||r.Type==Street.Boulevard:walk?r.Type!=Street.Schnellstrasse:r.Type!=Street.Radweg);
            float Cost(Road r,float d)=>Abs(d)*(1+Min(4,r.Flow*.045f))/(walk?1.55f:r.Speed*Max(.38f,r.Condition));
            if(!Allowed(start)||!Allowed(target))return null;
            if(start==target && (walk||to>=from||start.Type!=Street.Einbahn)){
                var direct=new List<Hop>();AppendSegment(direct,start,from,to,null);
                return direct.Count==0?null:direct;
            }
            var open=new List<Junction>();var score=new Dictionary<Junction,float>();
            var prev=new Dictionary<Junction,(Junction node,Hop via)>();
            var end=target.At(to,out _,out _);
            void Offer(Junction prior,Hop leg,float cost){
                if(score.TryGetValue(leg.End,out var old) && old<=cost)return;
                score[leg.End]=cost;prev[leg.End]=(prior,leg);
                if(!open.Contains(leg.End))open.Add(leg.End);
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
                    float f=score[open[i]]+(open[i].P-end).Length/40;
                    if(f<low){low=f;pick=i;}
                }
                if(low>=best)break;
                var n=open[pick];open.RemoveAt(pick);
                if(n.Streets.Contains(target.Id)){
                    float s=Marks[target.Id].Find(m=>m.node==n).s;
                    float sum=score[n]+Cost(target,s-to);
                    if(sum<best && (walk || target.Type!=Street.Einbahn || s<=to)){best=sum;last=n;lastS=s;}
                }
                foreach(var hop in n.Exits)if(Allowed(hop.Link))
                    Offer(n,hop,score[n]+Cost(hop.Link,hop.Length)+(n.Exits.Count>2?2:0));
                if(walk)foreach(int id in n.Streets){
                    var list=Marks[id];int i=list.FindIndex(m=>m.node==n);
                    if(i<=0)continue;
                    foreach(var reverse in list[i-1].node.Exits)if(reverse.End==n && reverse.Link.Type==Street.Einbahn)
                        Offer(n,new Hop(reverse.Link,reverse.To,reverse.From,list[i-1].node),score[n]+Cost(reverse.Link,reverse.Length));
                }
            }
            if(last==null)return null;
            var path=new List<Hop>();
            while(last!=null){var step=prev[last];path.Add(step.via);last=step.node;}
            path.Reverse();path.RemoveAll(h=>h.Length<.001f);
            AppendSegment(path,target,lastS,to,null);
            return path.Count==0?null:path;
        }
    }
}
