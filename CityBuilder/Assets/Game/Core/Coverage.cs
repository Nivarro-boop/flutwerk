using System;
using System.Collections.Generic;
using static System.Math;

namespace Flutwerk
{
    // Pro Einrichtung die kürzesten Straßendistanzen berechnen. Nur ein Umbau des
    // Netzes ändert die Wege. Auslastung und Budget verändern die Wirkung live.
    public sealed partial class Town
    {
        readonly Dictionary<int,Dictionary<Junction,float>> serviceDistances=new Dictionary<int,Dictionary<Junction,float>>();
        int distanceRevision=-1;
        Dictionary<Junction,float> Reach(Lot service)
        {
            if(distanceRevision!=Graph.Revision){distanceRevision=Graph.Revision;serviceDistances.Clear();}
            if(serviceDistances.TryGetValue(service.Id,out var costs))return costs;
            costs=new Dictionary<Junction,float>(); serviceDistances.Add(service.Id,costs);
            var queue=new Queue<Junction>();
            void Offer(Junction j,float d){
                if(d>service.Service.Range*2||costs.TryGetValue(j,out float old)&&old<=d)return;
                costs[j]=d;queue.Enqueue(j);
            }
            var street=Link(service.StreetId);
            foreach(var m in Graph.Marks[service.StreetId])
                if(street.Type!=Street.Einbahn||m.s>=service.S)Offer(m.node,Abs(m.s-service.S));
            while(queue.Count>0){
                var j=queue.Dequeue();
                foreach(var e in j.Exits)if(e.Link.Type!=Street.Radweg&&!e.Link.Flooded)Offer(e.End,costs[j]+e.Length);
            }
            return costs;
        }
        public float ServiceDistance(Lot service,Lot target)
        {
            if(service?.Service==null||target==null||Link(service.StreetId)?.Flooded!=false||Link(target.StreetId)?.Flooded!=false)
                return float.PositiveInfinity;
            var costs=Reach(service);var r=Link(target.StreetId);
            float best=r.Id==service.StreetId&&(r.Type!=Street.Einbahn||target.S>=service.S)?
                Abs(target.S-service.S):float.PositiveInfinity;
            foreach(var m in Graph.Marks[r.Id]){
                if(r.Type==Street.Einbahn&&m.s>target.S)break;
                if(costs.TryGetValue(m.node,out float d))best=Min(best,d+Abs(m.s-target.S));
            }
            return best;
        }
        public static bool Operational(Lot f)=>f.Built&&f.Linked&&!f.Fire&&f.Supply[0]&&f.WaterDepth<=.15f&&f.Damage<85;
        public float ServiceRange(Facility service,int level=1)=>
            service.Range*(level==2?1.4f:1)*(.6f+.4f*Fund(service));
        public float Coverage(Lot b,string cover)
        {
            if(!b.Linked)return 0;
            float best=0;
            foreach(var f in Services){
                if(f.Service.Cover!=cover||!Operational(f))continue;
                float radius=ServiceRange(f.Service,f.Level);
                if(radius<=0||(b.P-f.P).Squared>(radius+70)*(radius+70))continue;
                float staff=f.Capacity==0?1:.6f+.4f*f.Staff/f.Capacity;
                float quality=(1-ServiceDistance(f,b)/radius)*staff;
                best=Max(best,quality);
            }
            return best;
        }
    }
}
