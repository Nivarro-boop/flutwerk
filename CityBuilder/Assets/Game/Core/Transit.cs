using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public enum TransitMode { Bus, Tram, Ferry, Metro, Rail }
    public sealed class BusLine
    {
        public int Id,Interval=2,Fare=2,Passengers,Yesterday,Fleet=2,Number;
        public TransitMode Mode;
        public readonly List<int> Stops=new List<int>();
        public int Start=>Stops[0];
        public int End=>Stops[Stops.Count-1];
        public bool Active;
        public string Error="";
        public readonly List<Hop> Outbound=new List<Hop>(),Inbound=new List<Hop>();
        public readonly List<Point> Course=new List<Point>();
        public float Length;
        internal bool Routed;
        public bool OnRails=>Mode==TransitMode.Rail||Mode==TransitMode.Metro;
        public int FleetLimit=>OnRails?Clamp((int)(Length/59f),2,8):8;
        public int Capacity=>Fleet*(Mode==TransitMode.Bus?42:Mode==TransitMode.Tram?96:Mode==TransitMode.Rail?260:Mode==TransitMode.Metro?180:72)*Max(1,8/Interval);

        // Shuttle train, with a dwell at every platform and a smooth acceleration ramp.
        public void TrainPosition(float clock,int index,out int segment,out float u,out int direction,out float side){
            float speed=Mode==TransitMode.Metro?16:23;
            float dwell=2+Interval;
            int n=Course.Count-1;
            float half=Length/speed+n*dwell;
            float phase=(clock+index*2*half/Fleet)%(2*half);
            direction=phase<half?1:-1;
            if(direction<0)phase-=half;
            // Keep the train in place while reversing, then switch to the outbound track.
            float change=Clamp(phase/dwell,0,1);
            side=2*change*change*(3-2*change)-1;
            for(int i=0;i<n;i++){
                segment=direction>0?i:n-1-i;
                float run=(Course[segment+1]-Course[segment]).Length/speed;
                if(phase<=run+dwell||i==n-1){
                    float t=Clamp((phase-dwell)/Max(run,.001f),0,1);
                    float f=t<.2f?t*t/.32f:t>.8f?1-(1-t)*(1-t)/.32f:(t-.1f)/.8f;
                    u=direction>0?f:1-f;return;
                }
                phase-=run+dwell;
            }
            segment=0;u=0;
        }

        public Point Sailing(float time,int index,out Point direction)
        {
            float s=(time*6.8f/Interval+Length*2*index/Fleet)%(2*Length);
            bool back=s>Length;if(back)s=2*Length-s;
            for(int i=1;i<Course.Count;i++){
                var v=Course[i]-Course[i-1];
                float len=v.Length;
                if(s<=len){direction=v.Unit*(back?-1:1);return Course[i-1]+v.Unit*s;}
                s-=len;
            }
            direction=(Course[Course.Count-2]-Course[Course.Count-1]).Unit;
            return Course[Course.Count-1];
        }
    }

    public sealed partial class Town
    {
        public readonly List<BusLine> Lines=new List<BusLine>();
        public static int RouteCost(TransitMode mode)=>mode==TransitMode.Metro?18000:mode==TransitMode.Rail?24000:mode==TransitMode.Bus?1250:mode==TransitMode.Ferry?5000:9000;
        public static int LineStage(TransitMode mode)=>mode==TransitMode.Metro?3:mode==TransitMode.Rail?2:mode==TransitMode.Bus?1:mode==TransitMode.Ferry?2:3;
        public int LinePrice(TransitMode mode,IReadOnlyList<int> stops){
            int cost=RouteCost(mode);
            if(mode==TransitMode.Metro||mode==TransitMode.Rail)
                for(int i=1;i<stops.Count;i++){
                    var a=Plot(stops[i-1]);var b=Plot(stops[i]);
                    if(a!=null&&b!=null)cost+=(int)Round((a.P-b.P).Length*(mode==TransitMode.Metro?56:32));
                }
            return cost;
        }
        public bool CreateLine(int a,int b)=>CreateLine(TransitMode.Bus,new[]{a,b});
        public bool CreateLine(TransitMode mode,IEnumerable<int> stops)
        {
            bool Fail(string msg){Status=msg;return false;}
            if(stops==null||!Enum.IsDefined(typeof(TransitMode),mode))return Fail("Unbekannte Linie");
            int stage=LineStage(mode);
            if(!Unlocked(stage))return Fail("Verfügbar ab "+Stages[stage].de);
            if(!CanPay(RouteCost(mode)))return Fail("Budget reicht nicht");
            var l=new BusLine{Mode=mode};l.Stops.AddRange(stops);
            if(l.Stops.Count<2||l.Stops.Count>16||l.Stops.Distinct().Count()!=l.Stops.Count)
                return Fail("2 bis 16 verschiedene Haltestellen wählen");
            if(Lines.Exists(q=>q.Mode==mode&&(q.Stops.SequenceEqual(l.Stops)||q.Stops.SequenceEqual(l.Stops.AsEnumerable().Reverse()))))
                return Fail("Diese Linie besteht bereits");
            if(!PlanService(l))return Fail(l.Error);
            int price=LinePrice(mode,l.Stops);if(!CanPay(price))return Fail("Budget reicht nicht");
            l.Number=1;while(Lines.Exists(q=>q.Mode==mode&&q.Number==l.Number))l.Number++;
            l.Id=Next++;Lines.Add(l);Pay(price);RefreshLines();if(l.OnRails)Version++;return true;
        }
        public void DeleteLine(BusLine line)
        {
            if(!Lines.Remove(line))return;
            Cars.RemoveAll(c=>c.Line==line.Id);
            if(line.OnRails)Version++;
        }
        public bool ValidStop(TransitMode mode,Lot lot)
        {
            if(lot==null||!lot.Built)return false;
            if(mode==TransitMode.Metro)return lot.Key=="metro";
            if(mode==TransitMode.Rail)return lot.Key=="bahnhof";
            if(mode==TransitMode.Ferry)return lot.Key=="anleger";
            var road=Link(lot.StreetId);
            return mode!=TransitMode.Tram||road.Type==Street.Allee||road.Type==Street.Boulevard;
        }
        static bool BlocksTrack(Lot lot,Point a,Point b)=>lot.Crosses(a,b,4);
        bool OnTrack(Lot lot){
            foreach(var l in Lines)if(l.Mode==TransitMode.Rail)
                for(int i=1;i<l.Course.Count;i++)if(BlocksTrack(lot,l.Course[i-1],l.Course[i]))return true;
            return false;
        }
        void InvalidateTransit(){seaLanes=null;foreach(var l in Lines)l.Routed=false;}
        bool PlanService(BusLine l)
        {
            l.Routed=true;l.Length=0;l.Error="";
            l.Course.Clear();l.Outbound.Clear();l.Inbound.Clear();
            bool Fail(string reason){l.Error=reason;return false;}
            foreach(int id in l.Stops)if(!ValidStop(l.Mode,Plot(id)))
                return Fail(l.Mode==TransitMode.Metro?"U-Bahn-Stationen wählen":l.Mode==TransitMode.Rail?"Bahnhöfe wählen":l.Mode==TransitMode.Ferry?"Zwei Fähranleger am Wasser wählen":
                    l.Mode==TransitMode.Tram?"Tramhalte brauchen eine Allee oder einen Boulevard":"Ein bebautes Grundstück wählen");
            bool tram=l.Mode==TransitMode.Tram;
            for(int i=1;i<l.Stops.Count;i++){
                var a=Plot(l.Stops[i-1]);var b=Plot(l.Stops[i]);
                if(l.OnRails){
                    float length=(a.P-b.P).Length;
                    if(length<60)return Fail("Haltestellen liegen zu dicht beieinander");
                    if(l.Mode==TransitMode.Rail){
                        if(Abs(a.Y-b.Y)>length*.10f)return Fail("Bahnstrecke zu steil");
                        for(float d=5;d<length;d+=5){
                            var p=Point.Mix(a.P,b.P,d/length);
                            if(Land.Height(p)>a.Y+(b.Y-a.Y)*d/length+5)return Fail("Berg im Gleisverlauf");
                        }
                        foreach(var lot in Lots)if(lot!=a&&lot!=b&&BlocksTrack(lot,a.P,b.P))
                            return Fail("Gebäude im Gleisverlauf");
                    }
                    if(i==1)l.Course.Add(a.P);l.Course.Add(b.P);
                }else if(l.Mode==TransitMode.Ferry){
                    if(!WaterPath(a.P,b.P,l.Course))return Fail("Kein befahrbarer Wasserweg");
                }else{
                    var x=Link(a.StreetId);var y=Link(b.StreetId);
                    var outbound=Graph.Route(x,a.S,y,b.S,false,tram);
                    var inbound=Graph.Route(y,b.S,x,a.S,false,tram);
                    if(outbound==null||inbound==null)return Fail(tram?"Alleen und Boulevards durchgehend verbinden":"Hin- und Rückweg müssen befahrbar sein");
                    l.Outbound.AddRange(outbound);l.Inbound.InsertRange(0,inbound);
                    l.Length+=outbound.Sum(h=>h.Length);
                }
            }
            for(int i=1;i<l.Course.Count;i++)l.Length+=(l.Course[i]-l.Course[i-1]).Length;
            if(l.Length<5)return Fail("Haltestellen liegen zu dicht beieinander");
            return true;
        }

        void RefreshLines()
        {
            foreach(var l in Lines){
                if(!l.Routed)PlanService(l);
                l.Active=l.Error==""&&l.Stops.All(id=>{var b=Plot(id);return b!=null&&b.Built&&!b.Fire&&b.WaterDepth<.2f;});
                if(l.OnRails&&l.Active)l.Active=l.Stops.All(id=>Operational(Plot(id)));
                if(l.Mode==TransitMode.Ferry&&Sea>1.3f)l.Active=false;
                if(l.Active&&l.Mode!=TransitMode.Ferry){
                    foreach(var leg in l.Outbound)if(leg.Link.Flooded){l.Active=false;break;}
                    foreach(var leg in l.Inbound)if(leg.Link.Flooded){l.Active=false;break;}
                }
            }
        }

        // Nur tiefe Fahrrinnen nutzen. Deiche, Brückenfüße und Pfeiler sperren Wasserzellen.
        const int NavCell=8,NavWidth=2048/NavCell;
        bool[] seaLanes;
        static Point Channel(int k)=>new Point(k%NavWidth*NavCell-1020,k/NavWidth*NavCell-1020);
        static int WaterCell(Point p)=>Clamp((int)((p.X+1024)/NavCell),0,NavWidth-1)+NavWidth*Clamp((int)((p.Z+1024)/NavCell),0,NavWidth-1);
        void SurveyWater()
        {
            seaLanes=new bool[NavWidth*NavWidth];
            for(int k=0;k<seaLanes.Length;k++)seaLanes[k]=Land.Height(Channel(k))< -3.2f;
            void BlockAtWater(Point p,float radius){
                int cell=WaterCell(p),x=cell%NavWidth,y=cell/NavWidth,n=(int)Ceiling(radius/NavCell);
                for(int j=Max(0,y-n);j<=Min(NavWidth-1,y+n);j++)
                for(int i=Max(0,x-n);i<=Min(NavWidth-1,x+n);i++)
                    if((Channel(i+j*NavWidth)-p).Squared<radius*radius)seaLanes[i+j*NavWidth]=false;
            }
            foreach(var r in Roads){
                for(int i=0;i<r.Points.Length;i++)if(!r.Deck[i]&&r.Ground[i]<2)BlockAtWater(r.Points[i],r.Half+5);
                foreach(var span in r.Spans){
                    float start=span.first*r.Step,len=(span.last-span.first)*r.Step;
                    int bays=Max(1,(int)Ceiling(len/(len>=86&&r.Half>=5?156:38)));
                    for(int i=1;i<bays;i++)BlockAtWater(r.At(start+len/bays*i,out _,out _),r.Half+6);
                }
            }
        }
        bool WaterPath(Point a,Point b,List<Point> points)
        {
            if(seaLanes==null)SurveyWater();
            int Berth(Point p){
                int cell=-1;float best=100*100;
                for(int i=0;i<seaLanes.Length;i++)if(seaLanes[i]){
                    float d=(Channel(i)-p).Squared;
                    if(d<best){best=d;cell=i;}
                }
                return cell;
            }
            int from=Berth(a),to=Berth(b);
            if(from<0||to<0||from==to)return false;
            var back=new int[seaLanes.Length];Array.Fill(back,-1);back[from]=from;
            var queue=new Queue<int>();queue.Enqueue(from);
            while(queue.Count>0&&back[to]<0){
                int k=queue.Dequeue(),x=k%NavWidth,y=k/NavWidth;
                for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                    if(x+i<0||x+i>=NavWidth||y+j<0||y+j>=NavWidth)continue;
                    int m=k+i+j*NavWidth;
                    if(!seaLanes[m]||back[m]>=0||!seaLanes[k+i]||!seaLanes[k+j*NavWidth])continue;
                    back[m]=k;queue.Enqueue(m);
                }
            }
            if(back[to]<0)return false;
            var path=new List<Point>();
            for(int k=to;k!=from;k=back[k])path.Add(Channel(k));
            if(points.Count==0)points.Add(Channel(from));
            for(int i=path.Count-1;i>=0;i--){
                int n=points.Count;
                if(n>1&&(points[n-1]-points[n-2]).Unit.Dot((path[i]-points[n-1]).Unit)>.999f)points.RemoveAt(n-1);
                points.Add(path[i]);
            }
            return true;
        }
    }
}
