using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    // A7 Marschhafen. The surveyed right-of-way is applied only to new maps.
    // Older towns keep their original terrain, roads and access point.
    public enum RegionalRoad { None, Feeder, Main, Slip, Flyover }

    public sealed partial class Town
    {
        public static readonly Point Gateway = new Point(-336,-384);
        public bool HasInterchange { get; private set; }
        public bool HasAccess => Roads.Any(r=>r.Lots && Graph.Connected(r.Id));
        public bool NeedsEntrance=>HasInterchange&&!HasAccess&&!Roads.Any(r=>r.Flooded&&r.Lots&&UsesGate(r));
        public const string AccessError = "Erste Stadtstraße am markierten Autobahnzubringer beginnen";
        public const string RampError = "Autobahn geschützt – am Ende des Zubringers anschließen";

        void GradeInterchange()
        {
            HasInterchange=true;
            // Keep the river and western channel open below the motorway bridges.
            for(int j=0;j<Landscape.Side;j++){
                float z=j*Landscape.Cell-Landscape.Half;
                if(z< -766 || z> -404)continue;
                for(int i=0;i<Landscape.Side;i++){
                    int k=j*Landscape.Side+i;
                    float x=i*Landscape.Cell-Landscape.Half;
                    float strip=1-Landscape.Smooth(27,104,Abs(z+600));
                    float junction=(1-Landscape.Smooth(175,223,Abs(x+336)))*
                        (1-Landscape.Smooth(111,166,Abs(z+600)));
                    float y=Land.Grid[k];
                    // Stay clear of water in the interchange itself. Outside it,
                    // existing banks determine the bridge abutments.
                    float weight=Max(junction,strip*Landscape.Smooth(-1,2.1f,y));
                    Land.Grid[k]=y+(3.85f-y)*weight;
                }
            }
        }

        internal IEnumerable<Road> RegionalLayout()
        {
            Road Part(RegionalRoad role,Point a,Point b,Point? control=null){
                bool pair=role==RegionalRoad.Feeder||role==RegionalRoad.Flyover;
                var r=new Road(Land,a,control??Point.Mix(a,b,.5f),b,pair?Street.Strasse:Street.Einbahn){
                    Outside=true,Region=role,SpeedLimit=role==RegionalRoad.Main?100:role==RegionalRoad.Slip?60:50
                };
                if(role==RegionalRoad.Flyover){
                    int first=r.Last,last=0;
                    for(int i=0;i<=r.Last;i++){
                        float distance=Abs(r.Points[i].Z+600);
                        float rise=Min(7.5f,Max(0,96-distance)*.095f);
                        r.H[i]+=rise;
                        if(distance<29){r.Deck[i]=true;first=Min(first,i);last=Max(last,i);}
                    }
                    r.Spans.Add((first,last));r.BridgeLength=(last-first)*r.Step;
                }
                return r;
            }
            var north=new Point(-336,-504);var south=new Point(-336,-696);
            yield return Part(RegionalRoad.Feeder,north,Gateway);
            yield return Part(RegionalRoad.Flyover,south,north);
            // Right-hand traffic. The carriageways have independent routes, no
            // artificial junction at the deck crossing and no U-turn across the median.
            for(int sign=-1;sign<=1;sign+=2){
                float z=-600+sign*7;
                var hub=sign>0?north:south;
                yield return Part(RegionalRoad.Main,new Point(sign*1012,z),new Point(-sign*1012,z));
                yield return Part(RegionalRoad.Slip,new Point(-336+sign*167,z),hub,new Point(-336+sign*72,z+sign*13));
                yield return Part(RegionalRoad.Slip,hub,new Point(-336-sign*167,z),new Point(-336-sign*72,z+sign*13));
            }
        }

        void BuildInterchange()
        {
            GradeInterchange();
            foreach(var r in RegionalLayout()){
                if(r.Error!=null)throw new InvalidOperationException(r.Region+" "+r.Error);
                r.Id=Next++;Roads.Add(r);
            }
            Rebuild();
        }

        bool AtGate(Point p)=>(p-Gateway).Squared<.16f;
        bool UsesGate(Road r)=>AtGate(r.A)||AtGate(r.B);
        bool Restricted(Road road,Road other)
        {
            if(other.Region==RegionalRoad.None)return false;
            if(other.Region==RegionalRoad.Feeder && UsesGate(road)){
                // Vehicles leave the junction towards the buildable side.
                var t=AtGate(road.A)?road.Tangent(0):road.Tangent(road.Last)*-1;
                if(t.Z<-.01f)return true;
            }
            foreach(var p in road.Points){
                if(!other.NearBounds(p,road.Half+1))continue;
                float s=other.Closest(p,out float dist);
                if(dist>=road.Half+other.Half)continue;
                if(other.Region==RegionalRoad.Feeder && UsesGate(road) && s>other.Length-1)continue;
                return true;
            }
            return false;
        }
    }
}
