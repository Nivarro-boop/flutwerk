using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
namespace Flutwerk
{
    // Schreibt genau wie BinaryWriter, legt Zahlen aber ohne Umweg in den Puffer. Eine Sicherung besteht aus mehr als
    // 60 000 davon, und vor jedem Bauschritt entsteht eine für „Rückgängig“. Alles andere läuft über den Datenstrom in denselben Puffer.
    sealed class SnapshotWriter:BinaryWriter
    {
        sealed class Page:Stream
        {
            public byte[] Data=new byte[1<<18];public int Size;
            public void Room(int more){if(Size+more>Data.Length)Array.Resize(ref Data,Math.Max(Data.Length*2,Size+more));}
            public override void Write(byte[] from,int start,int count){Room(count);Buffer.BlockCopy(from,start,Data,Size,count);Size+=count;}
            public override void WriteByte(byte value){Room(1);Data[Size++]=value;}
            public override bool CanRead=>false;
            public override bool CanSeek=>false;
            public override bool CanWrite=>true;
            public override long Length=>Size;
            public override long Position{get=>Size;set=>throw new NotSupportedException();}
            public override void Flush(){}
            public override int Read(byte[] to,int start,int count)=>throw new NotSupportedException();
            public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
            public override void SetLength(long value)=>throw new NotSupportedException();
        }
        readonly Page page;
        SnapshotWriter(Page page):base(page,Encoding.UTF8,true){this.page=page;}
        public SnapshotWriter():this(new Page()){}
        public override void Write(int value){
            page.Room(4);var d=page.Data;int at=page.Size;page.Size=at+4;
            d[at]=(byte)value;d[at+1]=(byte)(value>>8);d[at+2]=(byte)(value>>16);d[at+3]=(byte)(value>>24);
        }
        public override void Write(float value)=>Write(BitConverter.SingleToInt32Bits(value));
        public override void Write(bool value){page.Room(1);page.Data[page.Size++]=value?(byte)1:(byte)0;}
        public byte[] ToArray(){var all=new byte[page.Size];Buffer.BlockCopy(page.Data,0,all,0,all.Length);return all;}
    }
    public sealed partial class Town
    {
        internal const int Revision=6;
        public float HourFraction;
        public byte[] Snapshot(){
            using var w=new SnapshotWriter();
            void PointValue(Point p){w.Write(p.X);w.Write(p.Z);}
            w.Write(Revision);w.Write(Land.Seed);w.Write(Land.Map);w.Write(Name);w.Write(Sandbox);
            w.Write(Hours);w.Write(HourFraction);w.Write(Next);w.Write(Money);w.Write(Loan);w.Write(Milestone);
            foreach(var tax in Tax)w.Write(tax);
            w.Write(Income);w.Write(Expenses);w.Write(Balance);w.Write(Fares);w.Write(HasInterchange);
            w.Write(Happiness);w.Write(Jobs);w.Write(Employed);w.Write(Unemployed);w.Write(Produced);w.Write(Exports);w.Write(Imports);
            w.Write(Arrivals);w.Write(LastRiders);w.Write(tripId);w.Write(TrafficClock);w.Write(Delay);
            foreach(var d in Demand)w.Write(d);
            w.Write(History.Count);foreach(int h in History)w.Write(h);
            w.Write(Land.Changes.Count);
            foreach(var edit in Land.Changes){PointValue(edit.At);w.Write(edit.Radius);w.Write(edit.Height);}
            w.Write(Roads.Count);
            foreach(var r in Roads){
                w.Write(r.Id);w.Write((int)r.Type);PointValue(r.A);PointValue(r.Control);PointValue(r.B);
                w.Write(r.Outside);w.Write(r.Condition);w.Write(r.Flow);w.Write(r.SpeedLimit);w.Write(r.PowerLine);w.Write(r.WaterLine);
            }
            w.Write(Lots.Count);
            foreach(var b in Lots){
                w.Write(b.Id);w.Write(b.Key);w.Write(b.StreetId);w.Write(b.S);w.Write(b.Side);PointValue(b.P);PointValue(b.Front);
                w.Write(b.Y);w.Write(b.Width);w.Write(b.Depth);w.Write(b.Level);w.Write(b.Dense);w.Write(b.Style);w.Write(b.District);
                w.Write(b.Age);w.Write(b.Residents);w.Write(b.Staff);w.Write(b.Inventory);w.Write(b.Profit);
                w.Write(b.Fire);w.Write(b.Damage);w.Write(b.Progress);w.Write(b.Mood);w.Write(b.Value);w.Write(b.Pollution);
                w.Write(b.Vacant);w.Write(b.WaterDepth);w.Write(b.Linked);foreach(bool supplied in b.Supply)w.Write(supplied);
                w.Write(b.FireHours);w.Write(b.Noise);w.Write(b.OnStilts);
            }
            w.Write(People.Count);
            foreach(var a in People){
                w.Write(a.Id);w.Write(a.Household);w.Write(a.Work);w.Write(a.Home);w.Write(a.Age);w.Write(a.Education);
                w.Write(a.Health);w.Write(a.Mood);w.Write(a.Income);w.Write(a.Trip);
            }
            w.Write(Lines.Count);
            foreach(var l in Lines){
                w.Write(l.Id);w.Write(l.Start);w.Write(l.End);w.Write(l.Fare);w.Write(l.Interval);w.Write(l.Passengers);
                w.Write((int)l.Mode);w.Write(l.Fleet);w.Write(l.Yesterday);w.Write(l.Number);
                w.Write(l.Stops.Count-2);for(int i=1;i<l.Stops.Count-1;i++)w.Write(l.Stops[i]);
            }
            w.Write(Cars.Count);
            foreach(var c in Cars){
                w.Write(c.Id);w.Write(c.Kind);w.Write(c.Owner);w.Write(c.Target);w.Write(c.Index);w.Write(c.Line);w.Write(c.Lane);
                w.Write(c.S);w.Write(c.Speed);w.Write(c.Delay);w.Write(c.Wait);w.Write(c.LaneTime);w.Write(c.LaneCooldown);w.Write(c.Path.Count);
                foreach(var h in c.Path){w.Write(h.Link.Id);w.Write(h.From);w.Write(h.To);w.Write(h.End!=null);}
            }
            w.Write(Progression);w.Write(CampaignId);w.Write((int)Result);w.Write(Completed);
            w.Write(Surges);w.Write(DebtDays);w.Write(ExportsToday);w.Write(DailyExports);w.Write(TicketRevenue);
            foreach(var list in new[]{CashHistory,MoodHistory}){w.Write(list.Count);foreach(int value in list)w.Write(value);}
            foreach(int n in Funding)w.Write(n);
            foreach(bool state in Policies)w.Write(state);
            w.Write(Districts);
            w.Write(Credits.Count);foreach(var loan in Credits){w.Write(loan.Principal);w.Write(loan.Remaining);w.Write(loan.Daily);}
            w.Write(Graph.Nodes.Count(n=>n.Rule!=JunctionRule.Automatic));
            foreach(var node in Graph.Nodes)if(node.Rule!=JunctionRule.Automatic){PointValue(node.P);w.Write((int)node.Rule);}
            w.Write(MilestonesDone);w.Write(leaving);
            w.Write(AutoEvacuate);w.Write(OrderUntil);
            w.Write(QuarterNames.Count);
            foreach(var pair in QuarterNames.OrderBy(q=>q.Key)){w.Write(pair.Key);w.Write(pair.Value);}
            foreach(var list in new[]{PriceHistory,NetHistory}){w.Write(list.Count);foreach(int value in list)w.Write(value);}
            var custom=Graph.Nodes.Where(n=>n.EastGreen!=9||n.NorthGreen!=9).ToList();
            w.Write(custom.Count);
            foreach(var node in custom){PointValue(node.P);w.Write(node.EastGreen);w.Write(node.NorthGreen);}
            return w.ToArray();
        }
        public static Town Restore(byte[] bytes,Dictionary<string,Facility> catalog){
            using var r=new BinaryReader(new MemoryStream(bytes));
            int I()=>r.ReadInt32();
            float F(){float f=r.ReadSingle();if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException();return f;}
            bool B(){byte bit=r.ReadByte();if(bit>1)throw new InvalidDataException("Ungültiger Schalter");return bit==1;}
            Point P()=>new Point(F(),F());
            int Limit(int max){int n=I();if(n<0||n>max)throw new InvalidDataException("Ungültige Anzahl");return n;}
            double Amount(){double d=r.ReadDouble();if(double.IsNaN(d)||double.IsInfinity(d))throw new InvalidDataException();return d;}
            int version=I();if(version<1||version>Revision)throw new InvalidDataException("Unbekannte Spielstandversion");
            var t=new Town(catalog,I(),Limit(3)){Name=r.ReadString(),Sandbox=B(),Hours=Limit(100000000),HourFraction=F(),Next=Limit(int.MaxValue-10000000),Money=Amount(),Loan=Amount(),Milestone=Limit(Stages.Length-1)};
            if(t.Name.Length>128||t.Next<=0||t.HourFraction<0||t.HourFraction>1)throw new InvalidDataException("Ungültige Stadtdaten");
            for(int j=0;j<4;j++)t.Tax[j]=Limit(30);
            t.Income=Amount();t.Expenses=Amount();t.Balance=Amount();t.Fares=Amount();
            if(version>=4&&B())t.GradeInterchange();
            t.Happiness=F();t.Jobs=I();t.Employed=I();t.Unemployed=I();t.Produced=I();t.Exports=I();t.Imports=I();
            t.Arrivals=I();t.LastRiders=I();t.tripId=I();t.TrafficClock=F();t.Delay=F();
            for(int j=0;j<4;j++)t.Demand[j]=F();
            for(int j=Limit(90);j>0;j--)t.History.Add(I());
            for(int j=Limit(50000);j>0;j--){
                var brush=new Brush{At=P(),Radius=F(),Height=F()};
                if(brush.Radius<1||brush.Radius>160||Math.Abs(brush.Height)>160||brush.At.Squared>2200000)throw new InvalidDataException();
                t.Land.Sculpt(brush);
            }
            var regional=t.HasInterchange?t.RegionalLayout().ToArray():Array.Empty<Road>();
            var ids=new HashSet<int>();
            void Unique(int id){if(id<=0||id>=t.Next||!ids.Add(id))throw new InvalidDataException("Ungültige Objektkennung");}
            for(int j=Limit(12000);j>0;j--){
                int id=I();var type=(Street)Limit(7);
                var road=new Road(t.Land,P(),P(),P(),type){Id=id,Outside=B(),Condition=F(),Flow=F(),SpeedLimit=I()};
                if(version>=3){road.PowerLine=B();road.WaterLine=B();}
                Unique(id);
                if(road.Error!=null||road.Condition<0||road.Condition>1||road.SpeedLimit<0||road.SpeedLimit>110)
                    throw new InvalidDataException("Ungültige Straße");
                if(t.Roads.Count<regional.Length){
                    var fixedRoad=regional[t.Roads.Count];
                    if(!road.Outside||id!=t.Roads.Count+1||type!=fixedRoad.Type||
                       (road.A-fixedRoad.A).Squared>0||(road.B-fixedRoad.B).Squared>0||(road.Control-fixedRoad.Control).Squared>0||
                       !road.PowerLine||!road.WaterLine||road.SpeedLimit!=fixedRoad.SpeedLimit)
                        throw new InvalidDataException("Ungültiger Autobahnanschluss");
                    fixedRoad.Id=id;fixedRoad.Condition=road.Condition;fixedRoad.Flow=road.Flow;
                    road=fixedRoad;
                }else if(road.Outside && (t.HasInterchange||t.Roads.Count!=0||road.Type!=Street.Schnellstrasse||
                         (road.A-new Point(-336,-1012)).Squared>0||(road.B-Gateway).Squared>0))
                    throw new InvalidDataException("Ungültige Außenverbindung");
                t.Roads.Add(road);
            }
            if(t.Roads.Count<regional.Length)throw new InvalidDataException("Autobahn fehlt");
            t.Rebuild();
            for(int j=Limit(100000);j>0;j--){
                var b=new Lot{Id=I(),Key=r.ReadString(),StreetId=I(),S=F(),Side=I(),P=P(),Front=P(),Y=F(),Width=F(),Depth=F(),
                    Level=Limit(5),Dense=B(),Style=I(),District=r.ReadString(),Age=I(),Residents=I(),Staff=I(),Inventory=I(),Profit=F(),Fire=B(),
                    Damage=F(),Progress=F(),Mood=F(),Value=F(),Pollution=F(),Vacant=I(),WaterDepth=F(),Linked=B(),Supply=new[]{B(),B(),B(),B()}};
                if(version>=2){b.FireHours=Limit(10);b.Noise=F();b.OnStilts=B();}
                if(!catalog.TryGetValue(b.Key,out b.Service) && (b.Key.Length!=1||!Zones.Contains(b.Key)))throw new InvalidDataException("Unbekannter Gebäudetyp");
                if(t.Link(b.StreetId)==null)throw new InvalidDataException("Straßenanschluss fehlt");
                Unique(b.Id);
                if(b.Style<0||b.Width<=0||b.Depth<=0||b.Width>256||b.Depth>256||b.Residents<0||b.Staff<0||b.Side!=1&&b.Side!=-1||
                   b.S<-.1f||b.S>t.Link(b.StreetId).Length+.1f||Math.Abs(b.Front.Squared-1)>.01f||b.P.Squared>2200000||
                   b.Age<0||b.Inventory<0||b.Damage<0||b.Vacant<0||
                   b.Service!=null&&(b.Level<1||b.Level>2)||!t.Link(b.StreetId).Lots)
                    throw new InvalidDataException("Ungültiges Grundstück");
                // Mit Spielraum vergleichen: Unity (Mono) rechnet genauer als die gespeicherte Kommazahl.
                if(t.HasInterchange&&(Math.Abs(b.Width-((b.Service?.W??16)-.45f))>.01f||Math.Abs(b.Depth-((b.Service?.D??24)-.45f))>.01f||
                   b.Service?.Category=="gross"&&t.Lots.Any(old=>old.Key==b.Key)))
                    throw new InvalidDataException("Grundstück passt nicht zum Gebäude");
                t.Lots.Add(b);
            }
            for(int j=Limit(1000000);j>0;j--)t.People.Add(new Resident{Id=I(),Household=I(),Work=I(),Home=I(),Age=I(),Education=I(),Health=F(),Mood=F(),Income=F(),Trip=F()});
            foreach(var person in t.People){
                Unique(person.Id);
                if(person.Household<0||person.Age<0||person.Education<0||person.Education>2||t.Plot(person.Home)?.Home!=true||person.Work!=0&&t.Plot(person.Work)==null)throw new InvalidDataException("Ungültiger Haushalt");
            }
            for(int j=Limit(4096);j>0;j--){
                var line=new BusLine{Id=I(),Number=t.Lines.Count+1};int start=I(),end=I();
                line.Fare=Limit(20);line.Interval=Limit(24);line.Passengers=Limit(10000000);line.Stops.Add(start);
                if(version>=2){
                    line.Mode=(TransitMode)Limit(version>=6?4:2);line.Fleet=Limit(8);line.Yesterday=Limit(10000000);line.Number=Limit(100000);
                    for(int i=Limit(14);i>0;i--)line.Stops.Add(I());
                }
                line.Stops.Add(end);
                if(line.Interval<1||line.Fleet<1||line.Stops.Distinct().Count()!=line.Stops.Count||line.Stops.Any(id=>t.Plot(id)==null))throw new InvalidDataException("Ungültige Linie");
                Unique(line.Id);t.Lines.Add(line);
            }
            var vehicleIds=new HashSet<int>();
            for(int j=Limit(1800);j>0;j--){
                var c=new Vehicle{Id=I(),Kind=Limit(6),Owner=I(),Target=I(),Index=I(),Line=I(),Lane=I(),S=F(),Speed=F(),Delay=F(),Wait=F(),Path=new List<Hop>()};
                if(version>=6){
                    c.LaneTime=F();c.LaneCooldown=F();
                    if(c.LaneTime<0||c.LaneTime>LaneDuration||c.LaneCooldown<c.LaneTime||c.LaneCooldown>6)
                        throw new InvalidDataException("Ungültiger Spurwechsel");
                }
                for(int k=Limit(12000);k>0;k--){
                    var link=t.Link(I())??throw new InvalidDataException("Route unterbrochen");float a=F(),b=F();
                    if(Math.Min(a,b)<-.1f||Math.Max(a,b)>link.Length+.1f||
                       c.Kind!=6&&(link.Type==Street.Radweg||link.Type==Street.Einbahn&&a>b))
                        throw new InvalidDataException("Ungültige Fahrtrichtung");
                    Junction end=B()?t.Graph.Marks[link.Id].Find(m=>Math.Abs(m.s-b)<.01f).node:null;
                    c.Path.Add(new Hop(link,a,b,end));
                }
                if(c.Index<0||c.Index>=c.Path.Count||!vehicleIds.Add(c.Id)||c.Id<1||c.Id>t.tripId||c.Speed<0||
                   c.S<-.1f||c.S>c.Leg.Link.Length+.1f||c.Lane<0||c.Lane>1||c.Wait<0||c.Delay<0)
                    throw new InvalidDataException("Ungültiges Fahrzeug");
                t.Position(c);t.Cars.Add(c);
            }
            if(version>=2){
                t.Progression=B();t.CampaignId=r.ReadString();t.Result=(Outcome)Limit((int)Outcome.Continuing);
                if(t.CampaignId!=""&&(t.Mission==null||!t.Progression||t.Sandbox||t.Land.Seed!=t.Mission.Seed||t.Land.Map!=t.Mission.Map))throw new InvalidDataException("Unbekanntes Szenario");
                t.Completed=Limit((1<<Contracts.Length)-1);t.Surges=I();t.DebtDays=I();t.ExportsToday=I();t.DailyExports=I();t.TicketRevenue=Amount();
                foreach(var list in new[]{t.CashHistory,t.MoodHistory})for(int count=Limit(90);count>0;count--)list.Add(I());
                for(int i=0;i<t.Funding.Length;i++){t.Funding[i]=Limit(150);if(t.Funding[i]<50)throw new InvalidDataException();}
                for(int i=0;i<t.Policies.Length;i++)t.Policies[i]=B();
                for(int i=0;i<t.Districts.Length;i++){byte value=r.ReadByte();if(value>4)throw new InvalidDataException();t.Districts[i]=value;}
                for(int i=Limit(3);i>0;i--){
                    var credit=new Credit{Principal=Limit(250000),Remaining=Amount(),Daily=Amount()};
                    if(credit.Daily<=0||credit.Remaining<0)throw new InvalidDataException();
                    if(t.HasInterchange){
                        double total=Math.Round(credit.Principal*1.12);
                        if((credit.Principal!=25000&&credit.Principal!=80000&&credit.Principal!=250000)||
                           credit.Remaining>total||Math.Abs(credit.Daily-total/30)>.00001)
                            throw new InvalidDataException("Ungültige Kreditbedingungen");
                    }
                    t.Credits.Add(credit);
                }
                for(int i=Limit(t.Graph.Nodes.Count);i>0;i--){
                    var p=P();var node=t.Graph.Nodes.Find(n=>(n.P-p).Squared<.01f);
                    if(node==null||node.Arms<3||node.Streets.All(id=>t.Link(id).Outside))throw new InvalidDataException("Ungültige Kreuzungsregel");
                    t.Graph.SetRule(node,(JunctionRule)Limit(3));
                }
                foreach(var c in t.Cars)t.Position(c); // Kreuzungsregeln ändern die Wege
                if(version>=3)t.MilestonesDone=Limit(Milestones.Length);
                if(version>=5)t.leaving=Limit(int.MaxValue);
                if(version>=6){
                    t.AutoEvacuate=B();t.OrderUntil=Limit(t.Hours+12);
                    for(int i=Limit(t.Districts.Length);i>0;i--){
                        int id=Limit(t.Districts.Length-1);string title=r.ReadString();
                        if(t.Districts[id]==0||title.Length<1||title.Length>32||title.Any(c=>char.IsControl(c)||c=='<'||c=='>')||t.QuarterNames.ContainsKey(id))
                            throw new InvalidDataException("Ungültiges Viertel");
                        t.QuarterNames[id]=title;
                    }
                    foreach(var list in new[]{t.PriceHistory,t.NetHistory})for(int count=Limit(90);count>0;count--)list.Add(I());
                    for(int i=Limit(t.Graph.Nodes.Count);i>0;i--){
                        var p=P();var n=t.Graph.Nodes.Find(q=>(q.P-p).Squared<.01f);
                        int east=Limit(30),north=Limit(30);
                        if(n==null||n.Arms<3||east<5||north<5)throw new InvalidDataException("Ungültige Ampelphase");
                        t.Graph.SetTiming(n,east,north);
                    }
                }
            }else if(t.Loan>0)t.Credits.Add(new Credit{Principal=(int)t.Loan,Remaining=t.Loan,Daily=t.Loan/30});
            if(t.HasInterchange && ((!t.Sandbox&&!t.Progression)||t.Sandbox&&t.Credits.Count>0||
               Math.Abs(t.Loan-t.Credits.Sum(c=>c.Remaining))>.01||t.Tax.Any(x=>x>25)))
                throw new InvalidDataException("Ungültige Finanz- oder Spielregeln");
            t.MilestonesDone=Math.Max(t.MilestonesDone,Milestones.Count(m=>t.People.Count>=m.pop));
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
            t.Refresh();t.EstimateBudget();return t;
        }
    }

    public static class SaveStore
    {
        static readonly object Gate=new object();
        const int MaxBytes=192*1024*1024;
        public static Task Write(string path,byte[] state)=>Task.Run(()=>{
            lock(Gate){
                if(state.Length>MaxBytes)throw new InvalidDataException("Stadt zu groß");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                using var buffer=new MemoryStream();
                using(var zip=new GZipStream(buffer,CompressionLevel.Optimal,true))
                    zip.Write(state,0,state.Length);
                var protectedBytes=ProfileProtection.Transform(buffer.ToArray(),true);
                var temp=path+".writing";
                using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
                    stream.WriteByte(0x46);stream.WriteByte(0x50);
                    stream.Write(protectedBytes,0,protectedBytes.Length);
                    stream.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
            }
        });
        static byte[] Read(string path,bool protectedOnly=false){
            using var stream=File.OpenRead(path);
            if(stream.Length>MaxBytes+1024*1024||stream.ReadByte()!=0x46)throw new InvalidDataException();
            int type=stream.ReadByte();
            if(type!=0x50&&(protectedOnly||type!=0x57))throw new InvalidDataException("Unbekanntes Speicherformat");
            using var reader=new BinaryReader(stream,Encoding.UTF8,true);
            byte[] sum=type==0x57?reader.ReadBytes(32):null;
            using var compressed=type==0x50?new MemoryStream(ProfileProtection.Transform(reader.ReadBytes((int)stream.Length-2),false)):null;
            using var zip=new GZipStream((Stream)compressed??stream,CompressionMode.Decompress,true);
            using var memory=new MemoryStream();
            byte[] buffer=new byte[32768];int n;
            while((n=zip.Read(buffer,0,buffer.Length))>0){
                if(memory.Length+n>MaxBytes)throw new InvalidDataException("Spielstand zu groß");
                memory.Write(buffer,0,n);
            }
            byte[] data=memory.ToArray();
            if(data.Length<4)throw new InvalidDataException();
            if(sum!=null){
                using var sha=SHA256.Create();
                if(BitConverter.ToInt32(data,0)>3||!sha.ComputeHash(data).SequenceEqual(sum))
                    throw new InvalidDataException("Alte Prüfsumme oder Version ungültig");
            }
            return data;
        }
        public static (string name,int day,int map,bool sandbox,int stage,double cash) Header(string path,bool protectedOnly=false)
        {
            lock(Gate){
                using var reader=new BinaryReader(new MemoryStream(Read(path,protectedOnly)));
                int v=reader.ReadInt32();if(v<1||v>Town.Revision)throw new InvalidDataException();
                reader.ReadInt32();int map=reader.ReadInt32();var name=reader.ReadString();bool free=reader.ReadBoolean();
                int day=reader.ReadInt32()/24+1;reader.ReadSingle();reader.ReadInt32();
                double cash=reader.ReadDouble();reader.ReadDouble();int stage=reader.ReadInt32();
                if(map<0||map>3||stage<0||stage>=Town.Stages.Length||name.Length>128)throw new InvalidDataException();
                return(name,day,map,free,stage,cash);
            }
        }
        public static Town Load(string path,Dictionary<string,Facility> catalog,out bool backup,bool protectedOnly=false){
            lock(Gate){
                backup=false;
                try{return Town.Restore(Read(path,protectedOnly),catalog);}
                catch(Exception)when(File.Exists(path+".bak")){backup=true;return Town.Restore(Read(path+".bak",protectedOnly),catalog);}
            }
        }
    }
}
