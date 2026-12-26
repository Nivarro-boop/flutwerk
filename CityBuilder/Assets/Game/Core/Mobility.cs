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
    public sealed class BusLine
    {
        public int Id,Start,End,Interval=2,Fare=2,Passengers;
    }
    public sealed partial class Town
    {
        public List<Resident> People=new List<Resident>();
        public List<Vehicle> Cars=new List<Vehicle>();
        public List<BusLine> Lines=new List<BusLine>();
        public int Arrivals,Commuters,LastRiders;
        public float TrafficClock,Delay;
        public double Fares;
        int tripId;
        public bool CreateLine(int a,int b){
            var x=Plot(a);var y=Plot(b);
            if(a==b || x==null||y==null||!CanPay(1250)||Graph.Route(Link(x.StreetId),x.S,Link(y.StreetId),y.S)==null ||
                Graph.Route(Link(y.StreetId),y.S,Link(x.StreetId),x.S)==null){Status="Zwei erreichbare Haltestellen wählen";return false;}
            Lines.Add(new BusLine{Id=Next++,Start=a,End=b});Pay(1250);Version++;return true;
        }
        public bool Send(Lot from,Lot to,int kind,int owner=0,int line=0){
            if(Cars.Count>=1800 || from==null||to==null||from==to)return false;
            var path=Graph.Route(Link(from.StreetId),from.S,Link(to.StreetId),to.S,kind==6);
            if(path==null||path.Count==0)return false;
            var car=new Vehicle{Id=++tripId,Kind=kind,Owner=owner,Target=to.Id,Line=line,Path=path,S=path[0].From};
            car.Lane=(kind==0&&path[0].Link.Half>=10)?car.Id%2:0;
            Position(car);Cars.Add(car);return true;
        }
        void Commute(Resident a,Lot from,Lot to){
            if(from==null || to==null)return;
            foreach(var l in Lines){
                var x=Plot(l.Start);var y=Plot(l.End);
                if(x==null || y==null)continue;
                if(((x.P-from.P).Length<140 && (y.P-to.P).Length<140 || (y.P-from.P).Length<140 && (x.P-to.P).Length<140)
                    && a.Id%10<Clamp(9-l.Fare,1,9)&& l.Passengers<80*Max(1,6/l.Interval)){
                    l.Passengers++;Fares+=l.Fare;return;
                }
            }
            float distance=(from.P-to.P).Length;a.Trip=distance;
            Send(from,to,distance<210 && a.Id%4!=0?6:0,a.Id);
        }
        void Dispatch(){
            int hour=Hours%24;
            foreach(var l in Lines){
                if(hour==0){LastRiders+=l.Passengers;l.Passengers=0;}
                if(hour%l.Interval!=0)continue;
                var x=Plot(l.Start);var y=Plot(l.End);
                Send(x,y,2,0,l.Id);Send(y,x,2,0,l.Id);
            }
            foreach(var a in People){
                int workHour=6+a.Id%4;
                if(a.Work==0 || (hour!=workHour && hour!=workHour+9))continue;
                var x=Plot(a.Home);var y=Plot(a.Work);
                if(hour==workHour)Commute(a,x,y);else Commute(a,y,x);
            }
            if(hour>=10 && hour<=21 && Shops.Count>0 && Homes.Count>0){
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
            c.P=p+c.Direction.Left*offset;
        }
        readonly Dictionary<(int road,int lane,int dir,int block),float> laneHeads=new Dictionary<(int,int,int,int),float>();
        public void Move(float seconds){
            while(seconds>0){
                float dt=Min(seconds,.1f);seconds-=dt;TrafficClock+=dt;
                laneHeads.Clear();
                foreach(var c in Cars){
                    if(c.Kind==6)continue;
                    var leg=c.Leg;int dir=leg.Direction;
                    var key=(leg.Link.Id,c.Lane,dir,(int)(c.S/8));
                    if(!laneHeads.TryGetValue(key,out var old)||old>c.S*dir)laneHeads[key]=c.S*dir;
                }
                int queued=0;
                for(int i=Cars.Count-1;i>=0;i--){
                    var c=Cars[i];var leg=c.Leg;var r=leg.Link;int dir=leg.Direction;
                    float left=Abs(leg.To-c.S);
                    float limit=c.Kind==6?1.52f:r.Speed*Max(.4f,r.Condition)*(Weather==3?.6f:Weather==2?.8f:Weather==4?.64f:1);
                    if(c.Kind==4)limit*=1.24f;
                    if(c.Kind==1||c.Kind==2)limit*=.83f;
                    if(c.Kind!=6){
                        for(int b=1;b<=3;b++){
                            if(!laneHeads.TryGetValue((r.Id,c.Lane,dir,(int)(c.S/8)+b*dir),out var next))continue;
                            float gap=next-c.S*dir-(c.Kind==2?10:5.5f);
                            limit=Min(limit,Max(0,gap*.78f));break;
                        }
                        if(c.Kind!=4 && leg.End!=null && leg.End.Exits.Count>=3 && left<28){
                            var tangent=r.Tangent(Clamp((int)(c.S/r.Step),0,r.Last));
                            bool phase=(int)(TrafficClock/9)%2==0;
                            if(phase!=(Abs(tangent.X)>Abs(tangent.Z)) && left>r.Half)limit=Min(limit,Max(0,(left-r.Half-2)*.92f));
                        }
                    }
                    if(c.Y<Sea+.06f)limit=0;
                    c.Speed=Clamp(limit,Max(0,c.Speed-dt*7),c.Speed+dt*(c.Kind==1?1.45f:3.1f));
                    if(c.Speed<.4f){c.Wait+=dt;queued++;}else c.Wait=0;
                    c.Delay+=dt;
                    if(c.Wait>90){Cars.RemoveAt(i);continue;}
                    float advance=c.Speed*dt;
                    if(advance+.005f>=left){
                        if(c.Index+1>=c.Path.Count){
                            if(c.Kind==4){var target=Plot(c.Target);if(target!=null)target.Fire=false;}
                            Cars.RemoveAt(i);Arrivals++;continue;
                        }
                        c.Index++;c.S=c.Leg.From;c.Lane=c.Leg.Link.Half>=10&&c.Kind==0?c.Id%2:0;
                    }else c.S+=advance*dir;
                    Position(c);
                }
                Delay=Cars.Count==0?0:Clamp((float)queued/Cars.Count,0,1);
            }
        }
    }
}
