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
        public float LaneTime,LaneCooldown;
        public Point P,Direction;
        public float Y;
        public List<Hop> Path;
        public Hop Leg=>Path[Index];
        // Wege über die nächste und die letzte Kreuzung, werden bei Bedarf neu bestimmt und nicht gespeichert
        internal Way Ahead,Behind;
        internal List<Hop> Known;
        internal int KnownIndex,KnownGraph;
        internal bool Entered;
        internal float Stretch
        {
            get{
                float d=Math.Abs(Leg.To-S);if(Ahead!=null&&Ahead.Turns&&d<Ahead.Reach)return 2*Ahead.Reach/Ahead.Length;
                d=Math.Abs(S-Leg.From);return Behind!=null&&Behind.Turns&&d<Behind.Reach?2*Behind.Reach/Behind.Length:1;
            }
        }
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
                var destination=c.Path[c.Path.Count-1];
                bool export=c.Target==0&&c.Kind==1&&destination.Link.Region==RegionalRoad.Main;
                if(!streets.TryGetValue(current.Id,out var r)||(!export&&target==null)||
                   !streets.TryGetValue(export?destination.Link.Id:target.StreetId,out var end)){
                    Cars.RemoveAt(i);continue;
                }
                if(current!=r)c.S=r.Closest(c.P,out _);
                List<Hop> next;
                if(c.Line==0)next=Graph.Route(r,c.S,end,export?destination.To:target.S,c.Kind==6);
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
                c.Path=next;c.Index=0;c.S=c.Leg.From;c.LaneTime=0;c.Lane=LaneOn(c,0);Position(c);
            }
        }
        // Household moves and freight use the actual one-way slip roads.
        // Through traffic on the A7 is rendered independently of local journeys.
        void RegionalTraffic(){
            if(!HasInterchange||!HasAccess||Cars.Count>=1750)return;
            var routes=Roads.Where(r=>r.Region==RegionalRoad.Main).ToArray();
            if(routes.Length!=2)return;
            for(int i=0;i<routes.Length;i++){
                var main=routes[(i+Hours)%2];
                float junction=main.Closest(new Point(-336,-600),out _);
                Lot inbound=null;
                if(i==1&&Imports>0)inbound=Shops.FirstOrDefault(b=>Operational(b)&&b.Staff>0);
                if(inbound==null&&Homes.Count>0){
                    var h=Homes[(Hours*7+i)%Homes.Count];
                    if(h.Residents>0&&Operational(h))inbound=h;
                }
                if(inbound!=null)
                    Launch(Graph.Route(main,junction-260,Link(inbound.StreetId),inbound.S),inbound.Id,inbound.Home?0:1,0,0);
                if(Exports<=0||Industry.Count==0)continue;
                var origin=Industry[(Hours+i)%Industry.Count];
                if(Operational(origin))
                    Launch(Graph.Route(Link(origin.StreetId),origin.S,main,junction+260),0,1,0,0);
            }
        }
        bool Launch(List<Hop> path,int dest,int kind,int owner,int line)
        {
            if(path==null||path.Count==0||Cars.Count>=1800)return false;
            var car=new Vehicle{Id=++tripId,Kind=kind,Owner=owner,Target=dest,Line=line,Path=path,S=path[0].From};
            car.Lane=LaneOn(car,0);
            if(kind!=6){
                StartBefore(car);
                foreach(var other in Cars){
                    if(other.Kind==6||other.Leg.Link!=car.Leg.Link||other.Lane!=car.Lane&&other.LaneTime<=0||other.Leg.Direction!=car.Leg.Direction)continue;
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
        // Nächster in der Reihe derer, die in dieser Stunde noch losgehen: erst die Pendler, dann die Einkäufe.
        // Alle auf einen Schlag loszuschicken wäre ein Ruckler im Bild und ein Pulk auf der Straße.
        int leaving=int.MaxValue;
        void Depart(float share)
        {
            if(leaving==int.MaxValue)return;
            int hour=Hours%24,trips=hour>=10&&hour<=21&&Shops.Count>0&&Homes.Count>0?Min(45,1+People.Count/90):0;
            int all=People.Count+trips,until=share>=1?all:(int)(share*all);
            for(;leaving<until;leaving++){
                if(leaving<People.Count){
                    var a=People[leaving];int workHour=6+a.Id%4;
                    if(a.Work==0||hour!=workHour&&hour!=workHour+9)continue;
                    var x=Plot(a.Home);var y=Plot(a.Work);if(IsSheltered(a))continue;
                    if(hour==workHour)Commute(a,x,y);else Commute(a,y,x);
                }else{
                    int i=leaving-People.Count;var x=Homes[(i*71+Hours)%Homes.Count];var y=Shops[(i*13+Hours)%Shops.Count];
                    Send(x,y,(x.P-y.P).Length<250?6:0);
                }
            }
            if(share>=1)leaving=int.MaxValue;
        }
        void Dispatch()
        {
            RegionalTraffic();leaving=0;
            int hour=Hours%24;
            foreach(var l in Lines){
                if(!l.Active||l.OnRails||l.Mode==TransitMode.Ferry||hour%l.Interval!=0)continue;
                int have=Cars.Count(c=>c.Line==l.Id);
                int kind=l.Mode==TransitMode.Tram?3:2;
                for(int d=0;d<2&&have<l.Fleet;d++){
                    bool forward=(Hours/l.Interval+d)%2==0;
                    if(Launch(new List<Hop>(forward?l.Outbound:l.Inbound),forward?l.End:l.Start,kind,0,l.Id))have++;
                }
            }
        }
        public void Move(float seconds){
            Depart(HourFraction/.85f);
            while(seconds>0){
                float dt=Min(seconds,.1f);seconds-=dt;TrafficClock+=dt;
                MeasureGaps();ChangeLanes(dt);Survey();
                int queued=0,motorized=0;
                for(int i=Cars.Count-1;i>=0;i--){
                    var c=Cars[i];Prepare(c);var leg=c.Leg;var r=leg.Link;int dir=leg.Direction;
                    float left=Abs(leg.To-c.S),gone=Abs(c.S-leg.From);
                    float limit=c.Kind==6?1.52f:r.Speed*Max(.4f,r.Condition)*(Weather==3?.6f:Weather==2?.8f:Weather==4?.64f:1);
                    if(c.Kind==4)limit*=1.24f;
                    if(c.Kind==0)limit*=.91f+.03f*(c.Id%6);
                    if(c.Kind==1||c.Kind==2)limit*=.83f;
                    float gap=float.PositiveInfinity;
                    if(c.Kind!=6){
                        motorized++;
                        if(headway.TryGetValue(c.Id,out var ahead)){gap=ahead.gap;limit=Min(limit,Follow(ahead.gap,ahead.speed));}
                        if(c.Behind!=null&&gone<c.Behind.Reach+6){
                            if(c.Behind.Turns&&gone<c.Behind.Reach)limit=Min(limit,c.Behind.Speed);
                            if(c.Behind.Node.Arms>=3)KeepClear(c,c.Behind,ref limit,ref gap);
                        }
                        if(c.Ahead!=null&&left<60)Approach(c,left,ref limit,ref gap);
                    }else if(c.Ahead?.Zebra!=null&&c.Ahead.Node.Signals){
                        // Zu Fuß: am Bordstein warten, solange der Querverkehr Grün hat
                        var (way,road)=c.Ahead.Zebra.Value;float curb=left-c.Ahead.Reach;
                        if(curb>-.05f&&curb<1.2f&&c.Ahead.Node.Green(way,TrafficClock,road))gap=Max(0,curb);
                    }
                    if(r.Type!=Street.Deich&&UnderWater(c.P,c.Y+.06f))limit=0;
                    c.Speed=Clamp(limit,Max(0,c.Speed-dt*7),c.Speed+dt*(c.Kind==1?1.45f:3.1f));
                    if(gap<dt*c.Speed)c.Speed=gap/dt;
                    // Kurz an der Haltelinie zu stehen ist noch kein Stau.
                    if(c.Speed<.4f){c.Wait+=dt;if(c.Kind!=6&&c.Wait>6)queued++;}else c.Wait=0;
                    c.Delay+=dt;
                    if(c.Wait>90){Cars.RemoveAt(i);continue;}
                    float advance=c.Speed*dt*c.Stretch;
                    if(advance+.005f>=left){
                        if(c.Index+1>=c.Path.Count){
                            if(c.Kind==4){var target=Plot(c.Target);if(target!=null)target.Fire=false;}
                            Cars.RemoveAt(i);Arrivals++;continue;
                        }
                        bool halt=c.Line!=0&&leg.End==null;if(halt)c.Speed=0;
                        c.Index++;c.Entered=false;c.LaneTime=0;var next=c.Leg;
                        c.S=next.From+next.Direction*(halt?0:Clamp(advance-left,0,next.Length*.5f));c.Lane=LaneOn(c,c.Index);
                    }else c.S+=advance*dir;
                    Position(c);
                    // Wer jetzt nicht mehr halten kann, hat die Kreuzung für alle anderen belegt.
                    if(c.Kind!=6&&!c.Entered&&c.Ahead!=null&&c.Ahead.Node.Managed&&Committed(c.Speed,StopLine(c,c.Ahead.Node,Abs(c.Leg.To-c.S)))){
                        Use(c.Ahead.Node).Busy.Add((c,c.Ahead));c.Entered=true;
                    }
                }
                Delay=motorized==0?0:Clamp((float)queued/motorized,0,1);
            }
        }
    }
}
