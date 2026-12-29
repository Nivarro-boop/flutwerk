using System;
using System.Collections.Generic;
using static System.Math;

namespace Flutwerk
{
    // Bogen durch eine Kreuzung, im Kreisverkehr außen herum
    readonly struct Passage
    {
        readonly Point a,b,da,db,centre;
        readonly bool circle;
        readonly float first,middle,last,start,sweep,ra,rb;
        public float Length=>first+middle+last;
        public Passage(Junction node,Point a,Point da,Point b,Point db,float ra,float rb)
        {
            this.a=a;this.b=b;this.da=da;this.db=db;this.ra=ra;this.rb=rb;centre=node.P;circle=false;first=last=start=sweep=0;
            middle=(b-a).Length*1.06f;
            if(!node.Circle)return;
            float oa=da.Left.Dot(centre-a),ob=db.Left.Dot(centre-b);
            if(Abs(oa)>ra*.92f||Abs(ob)>rb*.92f)return;
            float before=(centre-a).Dot(da)-MathF.Sqrt(ra*ra-oa*oa),after=(b-centre).Dot(db)-MathF.Sqrt(rb*rb-ob*ob);
            if(before<0||after<0)return;
            float into=MathF.Atan2(-da.Z,-da.X),turn=MathF.Atan2(db.Z,db.X)-into;
            while(turn<.2f)turn+=2*MathF.PI;
            float lean=MathF.Asin(oa/ra),arc=turn-lean-MathF.Asin(ob/rb);
            if(arc<.15f)return;
            circle=true;first=before;last=after;start=into+lean;sweep=arc;middle=arc*(ra+rb)*.5f;
        }
        public Point At(float d)
        {
            if(d<first)return a+da*d;
            d-=first;
            if(d>=middle)return b-db*(last-(d-middle));
            float t=d/Max(.01f,middle),i=1-t;
            if(circle){float w=start+sweep*t;return centre+new Point(MathF.Cos(w),MathF.Sin(w))*(ra*i+rb*t);}
            if(d<0)return a+da*d;
            float k=.39f*(b-a).Length;
            return a*(i*i*i)+(a+da*k)*(3*i*i*t)+(b-db*k)*(3*i*t*t)+b*(t*t*t);
        }
    }

    // Weg über eine Kreuzung. Zwei Wege kennen die Stelle, an der sie sich kreuzen oder zusammenlaufen.
    sealed class Way
    {
        public struct Meeting
        {
            public bool Any,Merge;public float From,To,OtherFrom,OtherTo;
            // Wo der andere auf diesem Weg steht. Innen und außen im Kreisverkehr sind verschieden lang.
            public float Here(float at)=>at<OtherFrom?From+at-OtherFrom:at>OtherTo?To+at-OtherTo:
                OtherTo-OtherFrom<.5f?From:From+(at-OtherFrom)*(To-From)/(OtherTo-OtherFrom);
        }
        public readonly Junction Node;
        public readonly Road In,Out;
        public readonly int InSign,OutSign,OutLane;
        public readonly float OutFrom;       // Stelle der Kreuzung auf der Ausfahrt
        public readonly float Reach,Length;  // Strecke vor und hinter der Mitte, wirkliche Weglänge
        public readonly bool Turns,Left,Major;
        public readonly float Speed=99;
        public readonly int Arm;             // Zufahrt mit Spur
        public readonly (Point dir,Road road)? Zebra; // zu Fuß: die zuerst überquerte Straße
        readonly Passage path;
        readonly Point[] dots;               // Stützpunkte im Abstand von einem Meter, zu Fuß die Ecken des Wegs
        readonly float[] marks;
        readonly Dictionary<Way,Meeting> met=new Dictionary<Way,Meeting>();

        public Way(Network graph,Junction node,Road a,int signA,int laneA,Road b,int signB,int laneB,bool walk)
        {
            Node=node;In=a;Out=b;InSign=signA;OutSign=signB;OutLane=laneB;Arm=a.Id*4+(signA>0?2:0)+laneA;Major=a.Half>=node.Radius-.1f;
            float room=99;
            float Mark(Road r,int side)
            {
                var list=graph.Marks[r.Id];int k=list.FindIndex(m=>m.node==node);
                float s=list[k].s,next=side<0?k>0?list[k-1].s:0:k+1<list.Count?list[k+1].s:r.Length;
                if(Abs(next-s)>1)room=Min(room,Abs(next-s)*.45f);
                return s;
            }
            float sa=Mark(a,-signA),sb=OutFrom=Mark(b,signB);
            Reach=Min(room,node.Radius+(walk?.5f:node.Circle?5:2.5f));
            Point Side(Road r,float s,int sign,int lane,out Point heading)
            {
                var p=r.At(s,out _,out var forward);heading=forward*sign;
                return p-heading.Left*(walk?r.Half-.78f:r.LaneCentre(lane)); // Rechtsverkehr
            }
            var from=Side(a,sa-signA*Reach,signA,laneA,out var da);var to=Side(b,sb+signB*Reach,signB,laneB,out var db);
            if(walk){
                Turns=node.Rays.Count>2;if(!Turns){Turns=a!=b;dots=new[]{from,to};marks=new[]{0,(to-from).Length};Length=Max(.1f,marks[1]);return;}
                var line=new List<Point>{from};
                int n=node.Rays.Count,i=node.Rays.FindIndex(v=>v.road==a&&v.sign==-signA),j=node.Rays.FindIndex(v=>v.road==b&&v.sign==signB);
                if(i>=0&&j>=0){
                    // Von der Ecke hinter der Zufahrt bis zur Ecke vor der Ausfahrt, jede Straße dazwischen auf dem Zebrastreifen
                    int ahead=((j-1-i)%n+n)%n,back=(n-ahead)%n;bool forward=ahead<=back;
                    for(int k=0;k<(forward?ahead:back);k++){
                        var ray=node.Rays[((forward?i+1+k:i-k)%n+n)%n];
                        var u=new Point(MathF.Cos(ray.angle),MathF.Sin(ray.angle));
                        var side=u.Left*((ray.road.Half-.9f)*(forward?1:-1));var foot=node.P+u*(node.Radius+2.05f);
                        line.Add(foot-side);line.Add(foot+side);
                        if(k==0)Zebra=(u,ray.road);
                    }
                }
                line.Add(to);dots=line.ToArray();marks=new float[dots.Length];
                for(int k=1;k<marks.Length;k++)marks[k]=marks[k-1]+(dots[k]-dots[k-1]).Length;
                Length=Max(.1f,marks[marks.Length-1]);return;
            }
            Turns=a!=b||signA!=signB||laneA!=laneB||node.Circle;
            if(Turns){
                float Orbit(Road r,int lane)=>r.Half>=10&&lane==0?node.Inner:node.Ring;
                path=new Passage(node,from,da,to,db,Orbit(a,laneA),Orbit(b,laneB));Length=Max(.1f,path.Length);
                float turn=da.Cross(db);Left=turn>.35f;
                if(node.Circle)Speed=6.2f;else if(da.Dot(db)<.8f)Speed=turn<0?5:7;
            }else Length=2*Reach;
            dots=new Point[Max(2,(int)Ceiling(Length)+1)];
            for(int k=0;k<dots.Length;k++){
                float d=k*Length/(dots.Length-1);
                dots[k]=Turns?path.At(d):Side(a,sa+signA*(d-Reach),signA,laneA,out _);
            }
        }
        // Wirklicher Weg entlang des Bogens, vor der Kreuzung negativ
        public float Before(float left)=>left>=Reach?Reach-left:(1-left/Reach)*.5f*Length;
        public float After(float gone)=>gone>=Reach?Length+gone-Reach:(.5f+.5f*gone/Reach)*Length;
        public Point At(float d)
        {
            if(marks==null)return path.At(d);
            int k=1;while(k<marks.Length-1&&marks[k]<d)k++;
            return Point.Mix(dots[k-1],dots[k],(d-marks[k-1])/Max(.01f,marks[k]-marks[k-1]));
        }
        // Stelle auf diesem Weg, der ein Fußgänger zu nahe kommt, sonst -1
        public float Touch(Point p)
        {
            for(int k=0;k<dots.Length;k++)if((dots[k]-p).Squared<2.6f)return k*Length/(dots.Length-1);
            return -1;
        }
        // Fester Rang, damit beide Wege dieselbe Rechnung benutzen, egal wer zuerst fragt
        (int,int,int,int,int) Rank=>(In.Id,InSign,Arm,Out.Id*2+(OutSign>0?1:0),OutLane+(marks==null||Zebra==null?0:2));
        public Meeting Meet(Way other)
        {
            if(met.TryGetValue(other,out var known))return known;
            if(other.Rank.CompareTo(Rank)<0){
                var o=other.Meet(this);
                return met[other]=new Meeting{Any=o.Any,Merge=o.Merge,From=o.OtherFrom,To=o.OtherTo,OtherFrom=o.From,OtherTo=o.To};
            }
            var near=new int[dots.Length];
            for(int i=0;i<near.Length;i++){
                near[i]=-1;float best=2.2f*2.2f;
                for(int j=0;j<other.dots.Length;j++){float d=(dots[i]-other.dots[j]).Squared;if(d<best){best=d;near[i]=j;}}
            }
            // Längstes zusammenhängendes Stück, auf dem beide dicht beieinander liegen
            int from=-1,to=-1;
            for(int i=0;i<near.Length;i++){
                if(near[i]<0)continue;
                int j=i;while(j+1<near.Length&&near[j+1]>=0&&Abs(near[j+1]-near[j])<=3)j++;
                if(from<0||j-i>to-from){from=i;to=j;}
                i=j;
            }
            var result=new Meeting();
            if(from>=0){
                float mine=Length/(dots.Length-1),theirs=other.Length/(other.dots.Length-1);
                int half=(from+to)/2;
                Point Heading(Point[] line,int k)=>(line[Min(line.Length-1,k+1)]-line[Max(0,k-1)]).Unit;
                result.Any=true;result.Merge=Heading(dots,half).Dot(Heading(other.dots,near[half]))>.72f;
                result.From=from*mine;result.To=to*mine;
                result.OtherFrom=Min(near[from],near[to])*theirs;result.OtherTo=Max(near[from],near[to])*theirs;
            }
            return met[other]=result;
        }
    }

    public sealed partial class Town
    {
        // Wer abbiegt, ordnet sich vorher ein: rechts außen, links innen. Alle anderen verteilen sich.
        static int LaneOn(Vehicle car,int i)
        {
            if(car.Kind!=0||car.Path[i].Link.Half<10)return 0;
            for(int j=i;j<i+2&&j+1<car.Path.Count;j++){
                var a=car.Path[j];var b=car.Path[j+1];if(a.Link==b.Link)continue;
                a.Link.At(a.To,out _,out var da);b.Link.At(b.From,out _,out var db);
                float turn=(da*a.Direction).Cross(db*b.Direction);
                if(Abs(turn)>.35f)return turn<0?1:0;
                break;
            }
            return car.Id%2;
        }
        Way WayOf(Vehicle c,int i)
        {
            if(i<0||i+1>=c.Path.Count)return null;
            var a=c.Path[i];var b=c.Path[i+1];var node=a.End;if(node==null)return null;
            bool walk=c.Kind==6;int la=i==c.Index?c.Lane:LaneOn(c,i),lb=i+1==c.Index?c.Lane:LaneOn(c,i+1);
            var key=(a.Link.Id*4+(a.Direction>0?2:0)+la,b.Link.Id*4+(b.Direction>0?2:0)+lb,walk);
            if(!node.Ways.TryGetValue(key,out var way))node.Ways[key]=way=new Way(Graph,node,a.Link,a.Direction,la,b.Link,b.Direction,lb,walk);
            return way;
        }
        void Prepare(Vehicle c)
        {
            if(c.Known==c.Path&&c.KnownIndex==c.Index&&c.KnownGraph==Graph.Changes)return;
            c.Known=c.Path;c.KnownIndex=c.Index;c.KnownGraph=Graph.Changes;
            c.Behind=WayOf(c,c.Index-1);c.Ahead=WayOf(c,c.Index);
        }
        static Point Track(Road road,float s,int sign,int kind,int lane,out float y,out Point heading)
        {
            var p=road.At(s,out y,out var forward);heading=forward*sign;
            return p-heading.Left*(kind==6?road.Half-.78f:road.LaneCentre(lane)); // Rechtsverkehr
        }
        void Position(Vehicle c)
        {
            Prepare(c);var leg=c.Leg;
            if(c.Ahead!=null&&c.Ahead.Turns){
                float left=Abs(leg.To-c.S);if(left<c.Ahead.Reach){Steer(c,c.Ahead,c.Ahead.Before(left));return;}
            }
            if(c.Behind!=null&&c.Behind.Turns){
                float gone=Abs(c.S-leg.From);if(gone<c.Behind.Reach){Steer(c,c.Behind,c.Behind.After(gone));return;}
            }
            c.P=Track(leg.Link,c.S,leg.Direction,c.Kind,c.Lane,out c.Y,out c.Direction);
            if(c.LaneTime>0){
                float f=1-c.LaneTime/LaneDuration;
                float shift=leg.Link.LaneCentre(c.Lane)-leg.Link.LaneCentre(1-c.Lane);
                c.P+=c.Direction.Left*(shift*(1-f*f*(3-2*f)));
                c.Direction=(c.Direction-c.Direction.Left*(shift*6*f*(1-f)/(LaneDuration*Max(5,c.Speed)))).Unit;
            }
        }
        // Vorder- und Hinterachse laufen auf dem Bogen, das Fahrzeug liegt dazwischen.
        static void Steer(Vehicle c,Way way,float d)
        {
            float axle=c.Kind==6?.3f:BodyLength(c.Kind)*.3f;
            var rear=way.At(d-axle);var front=way.At(d+axle);
            c.P=Point.Mix(rear,front,.5f);if((front-rear).Squared>.0001f)c.Direction=(front-rear).Unit;
            c.Leg.Link.At(c.S,out c.Y,out _);
        }

        // ── Abstand zum Vordermann ───────────────────────────────────────
        struct Slot{public int Link,Lane,Direction;public float S;public Vehicle Car;}
        readonly List<Slot> slots=new List<Slot>();
        readonly Dictionary<int,(float gap,float speed)> headway=new Dictionary<int,(float,float)>();
        // So schnell, dass man hinter dem Vordermann noch bequem halten kann, auch wenn er bremst
        static float Follow(float gap,float lead)=>Max(0,MathF.Sqrt(1.96f+lead*lead+7*gap)-1.4f);
        static float BodyLength(int kind)=>kind==3?21.2f:kind==2?10.56f:kind==1||kind==4?8.1f:4.24f;
        static float Gap(Vehicle a,Vehicle b)=>(BodyLength(a.Kind)+BodyLength(b.Kind))*.5f+1.15f;
        static int Order(Slot a,Slot b)
        {
            int cmp=a.Link.CompareTo(b.Link);
            if(cmp==0)cmp=a.Lane.CompareTo(b.Lane);
            if(cmp==0)cmp=a.Direction.CompareTo(b.Direction);
            if(cmp==0)cmp=a.S.CompareTo(b.S);
            return cmp==0?(a.Car?.Id??0).CompareTo(b.Car?.Id??0):cmp;
        }
        const float LaneDuration=1.65f;
        // A vehicle reserves both lanes during the transition. Do not start a
        // manoeuvre in a junction or where the next turn is already approaching.
        void ChangeLanes(float dt){
            bool changed=false;
            foreach(var c in Cars){
                if(c.Kind!=0)continue;
                c.LaneCooldown=Max(0,c.LaneCooldown-dt);
                c.LaneTime=Max(0,c.LaneTime-dt);
                var leg=c.Leg;var road=leg.Link;
                if(c.LaneCooldown>0||road.Half<10||road.Outside||c.Speed<2||
                   Abs(leg.From-c.S)<26||Abs(leg.To-c.S)<35+road.Speed*2)continue;
                if(!headway.TryGetValue(c.Id,out var ahead)||ahead.gap>Max(18,c.Speed*2.2f)||ahead.speed>road.Speed*.88f)continue;
                bool clear=true;
                foreach(var other in Cars){
                    if(c==other||other.Kind==6||other.Leg.Link!=road||other.Leg.Direction!=leg.Direction||
                       other.Lane==c.Lane&&other.LaneTime<=0)continue;
                    float gap=(other.S-c.S)*leg.Direction;
                    float reserve=Gap(c,other)+(gap<0?Max(7,other.Speed*1.35f):Max(ahead.gap+5,c.Speed*1.4f));
                    if(Abs(gap)<reserve){clear=false;break;}
                }
                if(!clear)continue;
                c.Lane=1-c.Lane;c.LaneTime=LaneDuration;c.LaneCooldown=6;c.Known=null;changed=true;
            }
            if(changed)MeasureGaps();
        }
        // Weg, auf dessen Bogen ein Fahrzeug gerade steht oder fährt
        static Way Inside(Vehicle c)
        {
            if(c.Ahead!=null&&c.Ahead.Node.Arms>=3&&Abs(c.Leg.To-c.S)<c.Ahead.Reach)return c.Ahead;
            return c.Behind!=null&&c.Behind.Node.Arms>=3&&Abs(c.S-c.Leg.From)<c.Behind.Reach?c.Behind:null;
        }
        // Auf der Kreuzung entscheidet KeepClear, wer vorn ist. Die Stelle auf der Straße taugt dort nicht zum Vergleich,
        // denn die Bögen sind verschieden lang: Zwei Autos hielten sonst jeweils das andere für den Vordermann und blieben stehen.
        static bool SharesArc(Vehicle c,Vehicle ahead)
        {
            var path=Inside(ahead);if(path==null)return false;
            var way=c.Ahead?.Node==path.Node?c.Ahead:c.Behind?.Node==path.Node&&Abs(c.S-c.Leg.From)<c.Behind.Reach+6?c.Behind:null;
            if(way==null)return false;
            var m=way.Meet(path);return m.Any&&m.Merge&&Along(ahead,path)-BodyLength(ahead.Kind)*.5f<=m.OtherTo;
        }
        void MeasureGaps()
        {
            headway.Clear();slots.Clear();
            foreach(var c in Cars)if(c.Kind!=6){
                Prepare(c);var leg=c.Leg;int sign=leg.Direction;
                slots.Add(new Slot{Link=leg.Link.Id,Lane=c.Lane,Direction=sign,S=c.S*sign,Car=c});
                if(c.LaneTime>0)slots.Add(new Slot{Link=leg.Link.Id,Lane=1-c.Lane,Direction=sign,S=c.S*sign,Car=c});
            }
            slots.Sort(Order);
            for(int i=0;i<slots.Count;i++){
                var a=slots[i];
                for(int j=i+1;j<slots.Count;j++){
                    var b=slots[j];if(a.Lane!=b.Lane||a.Link!=b.Link||a.Direction!=b.Direction)break;
                    if(b.Car==a.Car||SharesArc(a.Car,b.Car))continue;
                    float gap=Max(0,b.S-a.S-Gap(a.Car,b.Car));
                    if(!headway.TryGetValue(a.Car.Id,out var old)||gap<old.gap)
                        headway[a.Car.Id]=(gap,b.Car.Speed);
                    break;
                }
            }
        }
        // Erstes Fahrzeug hinter der Kreuzung auf der Ausfahrt
        int Beyond(Way way)
        {
            var key=new Slot{Link=way.Out.Id,Lane=way.OutLane,Direction=way.OutSign,S=way.OutFrom*way.OutSign-.01f};
            int low=0,high=slots.Count;
            while(low<high){int mid=(low+high)/2;if(Order(slots[mid],key)<0)low=mid+1;else high=mid;}
            return low;
        }
        bool OnExit(int i,Way way)=>i<slots.Count&&slots[i].Link==way.Out.Id&&slots[i].Lane==way.OutLane&&slots[i].Direction==way.OutSign;

        // ── Kreuzungen ───────────────────────────────────────────────────
        // Busy: auf der Kreuzung oder nicht mehr zu bremsen. Near: kommt gleich an. Eager: wartet am längsten und ist jetzt dran.
        readonly List<Junction> touched=new List<Junction>();
        static float StopLine(Vehicle c,Junction node,float left)=>left-node.Radius-4.2f-BodyLength(c.Kind)*.5f-.3f;
        // Ein Eckhaus liegt oft schon auf der Kreuzung. Wer dort losfährt, reiht sich an der Haltelinie ein.
        void StartBefore(Vehicle c)
        {
            var leg=c.Leg;var node=leg.End;if(c.Path.Count<2||node==null||node.Arms<3||!node.Managed)return;
            float back=.35f-StopLine(c,node,leg.Length);if(back<=0)return;
            float from=leg.From-leg.Direction*back,room=float.MaxValue;
            foreach(var m in Graph.Marks[leg.Link.Id])if(m.node!=node&&(m.s-leg.To)*leg.Direction<0)
                room=Min(room,Abs(leg.To-m.s)-leg.Length-back-(m.node.Arms>=3?m.node.Radius+3:0));
            if(from<0||from>leg.Link.Length||room<0)return;
            c.Path[0]=new Hop(leg.Link,from,leg.To,node);c.S=from;
        }
        static bool Committed(float speed,float line)=>line<=0||speed*speed/13+speed*.1f>=line;
        static float Along(Vehicle c,Way way)=>c.Ahead==way?way.Before(Abs(c.Leg.To-c.S)):c.Behind==way?way.After(Abs(c.S-c.Leg.From)):way.Length+99;
        Junction Use(Junction node){if(node.Busy.Count+node.Near.Count+node.Walkers.Count==0)touched.Add(node);return node;}
        void Survey()
        {
            foreach(var node in touched){node.Busy.Clear();node.Near.Clear();node.Walkers.Clear();node.Eager=null;}
            touched.Clear();
            foreach(var c in Cars){
                Prepare(c);c.Entered=false;var leg=c.Leg;
                if(c.Ahead!=null&&c.Ahead.Node.Arms>=3){
                    var node=c.Ahead.Node;float left=Abs(leg.To-c.S);
                    if(c.Kind==6){if(left<c.Ahead.Reach)Use(node).Walkers.Add(c);}
                    else{
                        float line=StopLine(c,node,left);
                        if(node.Managed?Committed(c.Speed,line):left<40){Use(node).Busy.Add((c,c.Ahead));c.Entered=true;}
                        else if(line<55)Use(node).Near.Add(c);
                    }
                }
                if(c.Behind!=null&&c.Behind.Node.Arms>=3){
                    float gone=Abs(c.S-leg.From);
                    if(c.Kind==6){if(gone<c.Behind.Reach)Use(c.Behind.Node).Walkers.Add(c);}
                    else if(gone-c.Behind.Reach<BodyLength(c.Kind)*.5f)Use(c.Behind.Node).Busy.Add((c,c.Behind));
                }
            }
            foreach(var node in touched)foreach(var c in node.Near){
                if(c.Wait<(node.Circle?20:12)||StopLine(c,node,Abs(c.Leg.To-c.S))>2.5f||node.Eager!=null&&(node.Eager.Wait>c.Wait||node.Eager.Wait==c.Wait&&node.Eager.Id<c.Id))continue;
                if(Lit(c,node)&&Room(c,c.Ahead))node.Eager=c;
            }
        }
        bool Lit(Vehicle c,Junction node)
        {
            var r=c.Leg.Link;
            return c.Kind==4||node.Green(r.Tangent(Clamp((int)(c.S/r.Step),0,r.Last)),TrafficClock,r);
        }
        // Nur einfahren, wenn hinter der Kreuzung Platz ist. Sonst steht der Querverkehr.
        bool Room(Vehicle c,Way way)
        {
            float need=BodyLength(c.Kind)+1.2f;
            foreach(var (o,path) in way.Node.Busy)
                if(o!=c&&o.Ahead==path&&path.Out==way.Out&&path.OutSign==way.OutSign&&path.OutLane==way.OutLane)need+=BodyLength(o.Kind)+1.2f;
            for(int i=Beyond(way);OnExit(i,way);i++){
                var o=slots[i];if(o.Car==c)continue;
                float d=o.S-way.OutFrom*way.OutSign;if(d>75)break;
                if(o.Car.Speed<1.5f)return d-BodyLength(o.Car.Kind)*.5f-way.Node.Radius>=need;
                need+=BodyLength(o.Car.Kind)+1.2f;
            }
            return true;
        }
        bool Allowed(Vehicle c,Way way)
        {
            var node=way.Node;
            if(!Lit(c,node)||!Room(c,way))return false;
            if(node.Eager!=null&&node.Eager!=c&&node.Eager.Ahead.Arm!=way.Arm&&way.Meet(node.Eager.Ahead).Any)return false;
            foreach(var (o,path) in node.Busy){
                if(o==c||path.Arm==way.Arm)continue;
                var m=way.Meet(path);if(!m.Any)continue;
                float at=Along(o,path),half=BodyLength(o.Kind)*.5f;
                if(m.Merge){
                    // Dahinter einreihen, oder davor, wenn der andere noch weit genug weg ist
                    if(path.In==way.In&&path.InSign==way.InSign||at-half>m.OtherFrom+.5f)continue;
                    float mine=(m.From-StopLine(c,node,0)-way.Reach+3)/4,theirs=(m.OtherFrom-at-half)/Max(3,o.Speed);
                    if(theirs>mine+1.2f)continue;
                    return false;
                }
                if(at-half<m.OtherTo+.5f)return false;
            }
            // Vorfahrt: Nebenstraße wartet auf die Hauptstraße, Linksabbieger auf den Gegenverkehr
            bool minor=!node.Signals&&!node.Circle&&!way.Major;
            if(node.Eager!=c&&(minor||way.Left&&!node.Circle))foreach(var o in node.Near){
                if(o==c||o.Ahead.Arm==way.Arm||o.Wait>1||minor&&!o.Ahead.Major||!minor&&o.Ahead.Left)continue;
                if(o.Leg.Link==c.Leg.Link&&o.Leg.Direction==c.Leg.Direction||!Lit(o,node))continue;
                if(way.Meet(o.Ahead).Any&&StopLine(o,node,Abs(o.Leg.To-o.S))<Max(3,o.Speed)*2.6f)return false;
            }
            return true;
        }
        // Hinter allen bleiben, die auf derselben Bahn vor einem fahren, und vor Fußgängern halten
        void KeepClear(Vehicle c,Way way,ref float limit,ref float gap)
        {
            float along=Along(c,way);
            foreach(var (o,path) in way.Node.Busy){
                if(o==c)continue;
                var m=way.Meet(path);if(!m.Any||!m.Merge)continue;
                float at=Along(o,path);if(at-BodyLength(o.Kind)*.5f>m.OtherTo)continue;
                float on=m.Here(at);
                if(on<along||on==along&&o.Id>c.Id)continue;
                float room=Max(0,on-along-Gap(o,c));gap=Min(gap,room);limit=Min(limit,Follow(room,o.Speed));
            }
            if(along>-24)foreach(var o in way.Node.Walkers){
                float on=way.Touch(o.P);if(on<0)continue;
                float room=on-along-BodyLength(c.Kind)*.5f-.9f;if(room<-1.5f)continue;
                gap=Min(gap,Max(0,room));limit=Min(limit,MathF.Sqrt(6.4f*Max(0,room)));
            }
        }
        void Approach(Vehicle c,float left,ref float limit,ref float gap)
        {
            var way=c.Ahead;var node=way.Node;
            if(!headway.ContainsKey(c.Id)){
                int i=Beyond(way);
                while(OnExit(i,way)&&(slots[i].Car==c||SharesArc(c,slots[i].Car)))i++;
                if(OnExit(i,way)){
                    var o=slots[i];float room=Max(0,way.After(o.S-way.OutFrom*way.OutSign)-way.Before(left)-Gap(o.Car,c));
                    gap=Min(gap,room);limit=Min(limit,Follow(room,o.Car.Speed));
                }
            }
            if(way.Turns)limit=Min(limit,MathF.Sqrt(way.Speed*way.Speed+7*Max(0,left-way.Reach)));
            if(node.Arms<3)return;
            KeepClear(c,way,ref limit,ref gap);
            if(!node.Managed||c.Entered)return;
            // Eine Handbreit vor der Linie stehen bleiben, erst dahinter gilt die Kreuzung als belegt.
            float line=StopLine(c,node,left)-.3f,brake=MathF.Sqrt(6.4f*Max(0,line));
            if(brake>Max(limit,c.Speed)+.6f||Allowed(c,way))return;
            gap=Min(gap,Max(0,line));limit=Min(limit,brake);
        }
    }
}
