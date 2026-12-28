using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
namespace Flutwerk
{
    public sealed class Resident
    {
        public int Id,Home,Work,Age,Education,Household;
        public float Health=95,Mood=70,Income,Trip;
        public string Name=>new[]{"Lea","Karim","Pia","Finn","Lina","Max","Ari","Alex","Kim","Tom","Mira","Oskar"}[Id%12]+" "+
            new[]{"Hansen","Falk","Beck","Roth","Sahin","Anh","Koch","Möller","Weber","Kruse","Abadi"}[Household%11];
    }
    public sealed class Vehicle
    {
        public int Id,Kind,Owner,Target,Index,Line,Lane;
        public float S,Speed,Delay,Wait;
        public Point P,Direction;
        public float Y;
        public List<Hop> Path;
        public Hop Leg=>Path[Index];
    }
    public sealed partial class Town
    {
        public List<Resident> People=new List<Resident>();
        public List<Vehicle> Cars=new List<Vehicle>();
        public int Arrivals,Commuters,LastRiders;
        public float TrafficClock,Delay;
        public double Fares;
        int tripId;
        // Aus einer Änderung des Straßennetzes darf kein kompletter Verkehrsreset werden.
        // Bestehende Fahrten bleiben ab ihrer aktuellen Position erhalten.
        void RemapTraffic()
        {
            if(Cars.Count==0)return;
            var streets=Roads.ToDictionary(r=>r.Id);
            for(int i=Cars.Count-1;i>=0;i--){
                var c=Cars[i];var target=Plot(c.Target);var current=c.Leg.Link;
                if(target==null||!streets.TryGetValue(current.Id,out var r)||!streets.TryGetValue(target.StreetId,out var end)){
                    Cars.RemoveAt(i);continue;
                }
                List<Hop> next;
                if(c.Line==0)next=Graph.Route(r,c.S,end,target.S,c.Kind==6);
                else{
                    // Teilstrecken erhalten, sonst würden noch ausstehende Halte übersprungen.
                    next=new List<Hop>();
                    for(int j=c.Index;j<c.Path.Count;j++){
                        var leg=c.Path[j];
                        if(!streets.TryGetValue(leg.Link.Id,out var link)||link.Type==Street.Radweg||
                           (link.Type==Street.Einbahn&&leg.Direction<0)||c.Kind==3&&link.Type!=Street.Allee&&link.Type!=Street.Boulevard){
                            next.Clear();break;
                        }
                        var node=leg.End==null?null:Graph.Marks[link.Id].Find(m=>Abs(m.s-leg.To)<.1f).node;
                        Graph.AppendSegment(next,link,j==c.Index?c.S:leg.From,leg.To,node);
                    }
                }
                if(next==null||next.Count==0){Cars.RemoveAt(i);continue;}
                c.Path=next;c.Index=0;c.S=c.Leg.From;c.Lane=LaneFor(c);Position(c);
            }
        }
        static int LaneFor(Vehicle car)=>car.Kind==0&&car.Leg.Link.Half>=10?car.Id%2:0;
        bool Launch(List<Hop> path,int dest,int kind,int owner,int line)
        {
            if(path==null||path.Count==0||Cars.Count>=1800)return false;
            var car=new Vehicle{Id=++tripId,Kind=kind,Owner=owner,Target=dest,Line=line,Path=path,S=path[0].From};
            car.Lane=LaneFor(car);
            if(kind!=6){
                foreach(var other in Cars){
                    if(other.Kind==6||other.Leg.Link!=car.Leg.Link||other.Lane!=car.Lane||other.Leg.Direction!=car.Leg.Direction)continue;
                    if(Abs(other.S-car.S)<Gap(other,car))return false;
                }
            }
            Position(car);Cars.Add(car);return true;
        }
        public bool Send(Lot from,Lot to,int kind,int owner=0,int line=0)
        {
            if(Cars.Count>=1800||from==null||to==null||from==to)return false;
            var path=Graph.Route(Link(from.StreetId),from.S,Link(to.StreetId),to.S,kind==6,kind==3);
            return Launch(path,to.Id,kind,owner,line);
        }
        void Commute(Resident a,Lot from,Lot to)
        {
            if(from==null||to==null)return;
            a.Trip=(from.P-to.P).Length;
            foreach(var l in Lines){
                if(!l.Active||l.Passengers>=(int)(l.Capacity*Fund(Department.Transport)))continue;
                int fare=Active(Policy.FreeTransit)?0:l.Fare;
                if(a.Id%10>=Clamp(10-fare-l.Interval+1,1,10))continue;
                int first=-1,last=-1;float d1=140*140,d2=d1;
                foreach(int id in l.Stops){
                    var stop=Plot(id);float x=(stop.P-from.P).Squared,y=(stop.P-to.P).Squared;
                    if(x<d1){first=id;d1=x;}if(y<d2){last=id;d2=y;}
                }
                if(first<0||last<0||first==last)continue;
                l.Passengers++;Fares+=fare;return;
            }
            Send(from,to,a.Trip<210&&a.Id%4!=0?6:0,a.Id);
        }
        void Dispatch()
        {
            int hour=Hours%24;
            foreach(var l in Lines){
                if(!l.Active||l.Mode==TransitMode.Ferry||hour%l.Interval!=0)continue;
                int have=Cars.Count(c=>c.Line==l.Id);
                int kind=l.Mode==TransitMode.Tram?3:2;
                for(int d=0;d<2&&have<l.Fleet;d++){
                    bool forward=(Hours/l.Interval+d)%2==0;
                    if(Launch(new List<Hop>(forward?l.Outbound:l.Inbound),forward?l.End:l.Start,kind,0,l.Id))have++;
                }
            }
            foreach(var a in People){
                int workHour=6+a.Id%4;
                if(a.Work==0||(hour!=workHour&&hour!=workHour+9))continue;
                var x=Plot(a.Home);var y=Plot(a.Work);
                if(hour==workHour)Commute(a,x,y);else Commute(a,y,x);
            }
            if(hour>=10&&hour<=21&&Shops.Count>0&&Homes.Count>0){
                int n=Min(45,1+People.Count/90);
                for(int i=0;i<n;i++){
                    var x=Homes[(i*71+Hours)%Homes.Count];var y=Shops[(i*13+Hours)%Shops.Count];
                    Send(x,y,(x.P-y.P).Length<250?6:0);
                }
            }
        }
        void Position(Vehicle c){
            var leg=c.Leg;var road=leg.Link;
            var p=road.At(c.S,out c.Y,out var forward);
            c.Direction=forward*leg.Direction;
            float offset=c.Kind==6?road.Half-.78f:road.Type==Street.Einbahn?0:road.Half>=10?1.95f+3.45f*c.Lane:road.Half*.34f;
            c.P=p-c.Direction.Left*offset; // Rechtsverkehr
        }
        // Der Vordermann wird anhand der echten Position ermittelt, auch innerhalb desselben 8-m-Bereichs.
        readonly List<Vehicle> orderedCars=new List<Vehicle>();
        readonly Dictionary<int,float> headway=new Dictionary<int,float>();
        static float BodyLength(int kind)=>kind==3?21.2f:kind==2?10.56f:kind==1||kind==4?8.1f:4.24f;
        static float Gap(Vehicle a,Vehicle b)=>(BodyLength(a.Kind)+BodyLength(b.Kind))*.5f+1.15f;
        static int Order(Vehicle a,Vehicle b)
        {
            int cmp=a.Leg.Link.Id.CompareTo(b.Leg.Link.Id);
            if(cmp==0)cmp=a.Lane.CompareTo(b.Lane);
            if(cmp==0)cmp=a.Leg.Direction.CompareTo(b.Leg.Direction);
            if(cmp==0)cmp=a.Leg.Direction*a.S.CompareTo(b.S);
            return cmp==0?a.Id.CompareTo(b.Id):cmp;
        }
        void MeasureGaps()
        {
            headway.Clear();orderedCars.Clear();
            foreach(var car in Cars)if(car.Kind!=6)orderedCars.Add(car);
            orderedCars.Sort(Order);
            for(int i=1;i<orderedCars.Count;i++){
                var a=orderedCars[i-1];var b=orderedCars[i];
                if(a.Lane==b.Lane&&a.Leg.Link==b.Leg.Link&&a.Leg.Direction==b.Leg.Direction)
                    headway[a.Id]=Max(0,Abs(a.S-b.S)-Gap(a,b));
            }
        }
        public void Move(float seconds){
            while(seconds>0){
                float dt=Min(seconds,.1f);seconds-=dt;TrafficClock+=dt;
                MeasureGaps();
                int queued=0,motorized=0;
                for(int i=Cars.Count-1;i>=0;i--){
                    var c=Cars[i];var leg=c.Leg;var r=leg.Link;int dir=leg.Direction;
                    float left=Abs(leg.To-c.S);
                    float limit=c.Kind==6?1.52f:r.Speed*Max(.4f,r.Condition)*(Weather==3?.6f:Weather==2?.8f:Weather==4?.64f:1);
                    if(c.Kind==4)limit*=1.24f;
                    if(c.Kind==1||c.Kind==2)limit*=.83f;
                    float gap=float.PositiveInfinity;
                    if(c.Kind!=6){
                        motorized++;
                        if(headway.TryGetValue(c.Id,out float ahead)){
                            gap=ahead;limit=Min(limit,ahead*.87f);
                        }
                        if(c.Kind!=4&&leg.End!=null&&leg.End.Arms>=3&&left<32){
                            var tangent=r.Tangent(Clamp((int)(c.S/r.Step),0,r.Last));
                            var node=leg.End;
                            if(node.Rule==JunctionRule.Roundabout)limit=Min(limit,5.55f);
                            else if(!node.Green(tangent,TrafficClock)&&left>node.Radius){
                                gap=Min(gap,Max(0,left-node.Radius-2));limit=Min(limit,gap*1.35f);
                            }else if(!node.Signals&&r.Half<node.Radius)limit=Min(limit,4.2f);
                        }
                    }
                    if(r.Type!=Street.Deich&&UnderWater(c.P,c.Y+.06f))limit=0;
                    c.Speed=Clamp(limit,Max(0,c.Speed-dt*7),c.Speed+dt*(c.Kind==1?1.45f:3.1f));
                    if(gap<dt*c.Speed)c.Speed=gap/dt;
                    if(c.Speed<.4f){c.Wait+=dt;if(c.Kind!=6)queued++;}else c.Wait=0;
                    c.Delay+=dt;
                    if(c.Wait>90){Cars.RemoveAt(i);continue;}
                    float advance=c.Speed*dt;
                    if(advance+.005f>=left){
                        if(c.Index+1>=c.Path.Count){
                            if(c.Kind==4){var target=Plot(c.Target);if(target!=null)target.Fire=false;}
                            Cars.RemoveAt(i);Arrivals++;continue;
                        }
                        if(c.Line!=0&&leg.End==null)c.Speed=0;
                        c.Index++;c.S=c.Leg.From;c.Lane=LaneFor(c);
                    }else c.S+=advance*dir;
                    Position(c);
                }
                Delay=motorized==0?0:Clamp((float)queued/motorized,0,1);
            }
        }
    }
}
