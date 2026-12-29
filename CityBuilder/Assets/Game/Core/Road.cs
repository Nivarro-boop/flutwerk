using System;
using System.Collections.Generic;
using static System.Math;

namespace Flutwerk
{
    public enum Street { Wohnweg, Strasse, Allee, Schnellstrasse, Deich, Einbahn, Boulevard, Radweg }
    public sealed class Road
    {
        public const float DikeCrest=4.5f;
        public static readonly int[] Widths={8,12,20,20,10,9,26,5};
        public static readonly int[] Prices={8,14,32,49,35,12,52,6};
        public static readonly float[] Speeds={8,13.9f,16.7f,25,11,11,19,5};
        public Street Type;
        public RegionalRoad Region { get; internal set; }
        public int Id,Cost;
        public bool Outside,Flooded,PowerLine=true,WaterLine=true; // Leitungen liegen automatisch unter jeder neuen Straße
        public Point A,Control,B;
        public Point[] Points;
        public float[] H,Ground;
        public bool[] Deck;
        public readonly List<(int first,int last)> Spans=new List<(int,int)>();
        public float Step,Length,BridgeLength,Condition=1,Flow;
        public int SpeedLimit;
        public string Error;
        float minX=float.PositiveInfinity,maxX=float.NegativeInfinity,minZ=float.PositiveInfinity,maxZ=float.NegativeInfinity;
        public bool NearBounds(Point p,float range)=>p.X>=minX-range&&p.X<=maxX+range&&p.Z>=minZ-range&&p.Z<=maxZ+range;
        public bool BoundsIntersect(Road other)=>minX<=other.maxX&&maxX>=other.minX&&minZ<=other.maxZ&&maxZ>=other.minZ;
        public float Half=>Widths[(int)Type]*.5f;
        // Abstand der Fahrspur von der Straßenmitte
        public float LaneCentre(int lane)=>Region==RegionalRoad.Main?1.98f:Type==Street.Einbahn?0:Half>=13?(Half-Walk)*(lane==0?.265f:.635f):
            Half>=10?(Half-Walk)*(lane==0?.25f:.75f):Half*.34f;
        public float Walk=>Type==Street.Schnellstrasse?.9f:Type==Street.Radweg?.15f:Half>=6?1.8f:1.04f; // Breite des Gehwegs
        public float Speed=>SpeedLimit>0?SpeedLimit/3.6f:Speeds[(int)Type];
        public bool Lots=>!Outside && Type!=Street.Schnellstrasse && Type!=Street.Deich && Type!=Street.Radweg;
        public int Last=>H.Length-1;
        public string Name=>Region==RegionalRoad.Main?"A 7 · Küstenautobahn":
            Region==RegionalRoad.Slip?"A 7 · Rampe":Region==RegionalRoad.Flyover?"Marschbrücke":
            Region==RegionalRoad.Feeder?"Zubringer Marschhafen":new[]{"Werft","Linden","Ufer","Garten","Mühlen","Kanal","Hafen","Nord","Markt","Berg","Salz","Fähr"}[Id%12]+
            (Type==Street.Allee?"allee":Type==Street.Boulevard?"ring":Type==Street.Wohnweg?"weg":"straße");
        public Point Tangent(int i)=>(Points[Min(Last,i+1)]-Points[Max(0,i-1)]).Unit;
        public Point At(float s,out float y,out Point forward){
            float f=Clamp(s/Step,0,Last);int i=Min(Last-1,(int)f);
            y=H[i]+(H[i+1]-H[i])*(f-i);
            forward=Point.Mix(Tangent(i),Tangent(i+1),f-i).Unit;
            return Point.Mix(Points[i],Points[i+1],f-i);
        }
        public float Closest(Point p,out float distance){
            float best=float.MaxValue,result=0;
            for(int i=0;i<Last;i++){
                var d=Points[i+1]-Points[i];float t=Clamp((p-Points[i]).Dot(d)/Max(.001f,d.Squared),0,1);
                var q=(Points[i]+d*t-p).Squared;
                if(q<best){best=q;result=(i+t)*Step;}
            }
            distance=MathF.Sqrt(best);return result;
        }
        public bool Elevated(float s){
            int i=Clamp((int)Round(s/Step),0,Last);
            return Deck[i] || H[i]-Ground[i]>1.15f;
        }
        // A preview remains selectable by the caller. Commit only geometry and
        // operating values derived from the verified quote.
        internal void Adopt(Road quote){
            Region=RegionalRoad.None;Outside=Flooded=false;PowerLine=WaterLine=true;SpeedLimit=0;
            Condition=1;Flow=0;
            Step=quote.Step;Length=quote.Length;BridgeLength=quote.BridgeLength;Cost=quote.Cost;
            Points=quote.Points;H=quote.H;Ground=quote.Ground;Deck=quote.Deck;
            Spans.Clear();Spans.AddRange(quote.Spans);
            minX=quote.minX;minZ=quote.minZ;maxX=quote.maxX;maxZ=quote.maxZ;
        }
        public Road(Landscape land,Point a,Point ctrl,Point b,Street type){
            Type=type;A=a;Control=ctrl;B=b;
            if((uint)type>=(uint)Widths.Length||!(a.Squared<1e8f&&b.Squared<1e8f&&ctrl.Squared<1e8f))
                throw new ArgumentOutOfRangeException(nameof(type),"Ungültige Straßenparameter");
            var raw=new Point[65];var arc=new float[65];raw[0]=a;
            for(int i=1;i<=64;i++){
                float f=i/64f;
                raw[i]=Point.Mix(Point.Mix(a,ctrl,f),Point.Mix(ctrl,b,f),f);
                arc[i]=arc[i-1]+(raw[i]-raw[i-1]).Length;
            }
            Length=Max(.01f,arc[64]);
            if((a-b).Length<12) Error="Mindestens 12 m Abstand";
            if(Length>3000) Error="Strecke in Abschnitte teilen";
            int n=Clamp((int)Ceiling(Length/3),2,512);
            Step=Length/n;Points=new Point[n+1];H=new float[n+1];Ground=new float[n+1];Deck=new bool[n+1];
            int k=0;
            for(int i=0;i<=n;i++){
                while(k<63 && arc[k+1]<i*Step)k++;
                Points[i]=Point.Mix(raw[k],raw[k+1],(i*Step-arc[k])/Max(.0001f,arc[k+1]-arc[k]));
            }
            Points[n]=b;
            bool dike=type==Street.Deich;
            var wet=new bool[n+1];
            for(int i=0;i<=n;i++){
                Point p=Points[i],normal=Tangent(i).Left*Half;
                minX=Min(minX,p.X-Half);maxX=Max(maxX,p.X+Half);minZ=Min(minZ,p.Z-Half);maxZ=Max(maxZ,p.Z+Half);
                if(Max(Abs(p.X),Abs(p.Z))>1016)Error="Außerhalb der Karte";
                if(i>0 && Tangent(i).Dot(Tangent(i-1))<.965f)Error="Kurve zu eng";
                float h=land.Height(p),l=land.Height(p+normal),r=land.Height(p-normal);
                Ground[i]=h;
                H[i]=Max(h,Max(l,r))+.18f;
                if(dike)H[i]=Max(H[i],Min(DikeCrest,Min(land.Height(a)+.18f+.115f*i*Step,land.Height(b)+.18f+.115f*(n-i)*Step)));
                wet[i]=Min(h,Min(l,r))<1.15f;
            }
            if(!dike)for(int i=0;i<=n;i++)if(wet[i]){
                int start=Max(0,i-2);
                while(i<n && wet[i+1])i++;
                if(Spans.Count>0 && (start-Spans[Spans.Count-1].last)*Step<35){
                    start=Spans[Spans.Count-1].first;Spans.RemoveAt(Spans.Count-1);
                }
                Spans.Add((start,Min(n,i+2)));
            }
            if(wet[0]||wet[n])Error="Beide Enden auf trockenes Land setzen"; // Widerlager auf Land – Rampen selbst sind frei formbar
            float endA=H[0],endB=H[n];
            // Brücken folgen dem Gelände glatt (keine flache Raster-Krone, keine Rampen-Fehler).
            foreach(var span in Spans){
                for(int i=span.first;i<=span.last;i++){Deck[i]=true;H[i]=Max(H[i],Max(6.4f,Ground[i]+.55f));}
                BridgeLength+=(span.last-span.first)*Step;
            }
            if(Spans.Count>0)for(int i=0;i<=n;i++)foreach(var span in Spans){
                if(i>=span.first&&i<=span.last)continue;
                float dEnd=(i<span.first?span.first-i:i-span.last)*Step,f=Clamp(1-dEnd/30,0,1),s=f*f*(3-2*f);
                if(s>0)H[i]=Max(H[i],H[i]+(6.4f-H[i])*s);
            }
            float grade=type==Street.Schnellstrasse?.055f:Spans.Count>0?.079f:.125f;
            for(int pass=0;pass<2;pass++){
                for(int i=1;i<=n;i++)H[i]=Max(H[i],H[i-1]-grade*Step);
                for(int i=n-1;i>=0;i--)H[i]=Max(H[i],H[i+1]-grade*Step);
                var copy=(float[])H.Clone();
                for(int i=1;i<n;i++)H[i]=Max(H[i],(copy[i-1]+2*copy[i]+copy[i+1])/4);
            }
            int blend=Min(n,Max(2,(int)Round(18/Step)));
            for(int j=0;j<blend;j++){float f=j/(float)blend,s=f*f*(3-2*f);H[j]=endA+(H[j]-endA)*s;}
            for(int j=0;j<blend;j++){int i=n-j;float f=j/(float)blend,s=f*f*(3-2*f);H[i]=endB+(H[i]-endB)*s;}
            H[0]=endA;H[n]=endB;
            Cost=(int)Round(Prices[(int)Type]*(Length+2.6f*BridgeLength));
        }
    }
}
