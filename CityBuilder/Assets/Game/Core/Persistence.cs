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
    public sealed partial class Town
    {
        internal const int Revision=3;
        public float HourFraction;
        public byte[] Snapshot(){
            using var memory=new MemoryStream();
            using var w=new BinaryWriter(memory,Encoding.UTF8,true);
            void PointValue(Point p){w.Write(p.X);w.Write(p.Z);}
            w.Write(Revision);w.Write(Land.Seed);w.Write(Land.Map);w.Write(Name);w.Write(Sandbox);
            w.Write(Hours);w.Write(HourFraction);w.Write(Next);w.Write(Money);w.Write(Loan);w.Write(Milestone);
            foreach(var tax in Tax)w.Write(tax);
            w.Write(Income);w.Write(Expenses);w.Write(Balance);w.Write(Fares);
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
                w.Write(c.S);w.Write(c.Speed);w.Write(c.Delay);w.Write(c.Wait);w.Write(c.Path.Count);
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
            w.Write(MilestonesDone);
            w.Flush();return memory.ToArray();
        }
        public static Town Restore(byte[] bytes,Dictionary<string,Facility> catalog){
            using var r=new BinaryReader(new MemoryStream(bytes));
            int I()=>r.ReadInt32();
            float F(){float f=r.ReadSingle();if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException();return f;}
            bool B()=>r.ReadBoolean();
            Point P()=>new Point(F(),F());
            int Limit(int max){int n=I();if(n<0||n>max)throw new InvalidDataException("Ungültige Anzahl");return n;}
            double Amount(){double d=r.ReadDouble();if(double.IsNaN(d)||double.IsInfinity(d))throw new InvalidDataException();return d;}
            int version=I();if(version<1||version>Revision)throw new InvalidDataException("Unbekannte Spielstandversion");
            var t=new Town(catalog,I(),Limit(3)){Name=r.ReadString(),Sandbox=B(),Hours=Limit(int.MaxValue-100),HourFraction=F(),Next=I(),Money=Amount(),Loan=Amount(),Milestone=Limit(Stages.Length-1)};
            if(t.Name.Length>128||t.Next<=0||t.HourFraction<0||t.HourFraction>1)throw new InvalidDataException("Ungültige Stadtdaten");
            for(int j=0;j<4;j++)t.Tax[j]=Limit(30);
            t.Income=Amount();t.Expenses=Amount();t.Balance=Amount();t.Fares=Amount();
            t.Happiness=F();t.Jobs=I();t.Employed=I();t.Unemployed=I();t.Produced=I();t.Exports=I();t.Imports=I();
            t.Arrivals=I();t.LastRiders=I();t.tripId=I();t.TrafficClock=F();t.Delay=F();
            for(int j=0;j<4;j++)t.Demand[j]=F();
            for(int j=Limit(90);j>0;j--)t.History.Add(I());
            for(int j=Limit(50000);j>0;j--){
                var brush=new Brush{At=P(),Radius=F(),Height=F()};
                if(brush.Radius<1||brush.Radius>160)throw new InvalidDataException();
                t.Land.Sculpt(brush);
            }
            for(int j=Limit(12000);j>0;j--){
                int id=I();var type=(Street)Limit(7);
                var road=new Road(t.Land,P(),P(),P(),type){Id=id,Outside=B(),Condition=F(),Flow=F(),SpeedLimit=I()};
                if(version>=3){road.PowerLine=B();road.WaterLine=B();}
                t.Roads.Add(road);
            }
            t.Rebuild();
            for(int j=Limit(100000);j>0;j--){
                var b=new Lot{Id=I(),Key=r.ReadString(),StreetId=I(),S=F(),Side=I(),P=P(),Front=P(),Y=F(),Width=F(),Depth=F(),
                    Level=Limit(5),Dense=B(),Style=I(),District=r.ReadString(),Age=I(),Residents=I(),Staff=I(),Inventory=I(),Profit=F(),Fire=B(),
                    Damage=F(),Progress=F(),Mood=F(),Value=F(),Pollution=F(),Vacant=I(),WaterDepth=F(),Linked=B(),Supply=new[]{B(),B(),B(),B()}};
                if(version>=2){b.FireHours=Limit(10);b.Noise=F();b.OnStilts=B();}
                if(!catalog.TryGetValue(b.Key,out b.Service) && (b.Key.Length!=1||!Zones.Contains(b.Key)))throw new InvalidDataException("Unbekannter Gebäudetyp");
                if(t.Link(b.StreetId)==null)throw new InvalidDataException("Straßenanschluss fehlt");
                t.Lots.Add(b);
            }
            for(int j=Limit(1000000);j>0;j--)t.People.Add(new Resident{Id=I(),Household=I(),Work=I(),Home=I(),Age=I(),Education=I(),Health=F(),Mood=F(),Income=F(),Trip=F()});
            for(int j=Limit(4096);j>0;j--){
                var line=new BusLine{Id=I(),Number=t.Lines.Count+1};int start=I(),end=I();
                line.Fare=Limit(20);line.Interval=Limit(24);line.Passengers=Limit(10000000);line.Stops.Add(start);
                if(version>=2){
                    line.Mode=(TransitMode)Limit(2);line.Fleet=Limit(8);line.Yesterday=Limit(10000000);line.Number=Limit(100000);
                    for(int i=Limit(14);i>0;i--)line.Stops.Add(I());
                }
                line.Stops.Add(end);
                if(line.Interval<1||line.Fleet<1||line.Stops.Any(id=>t.Plot(id)==null))throw new InvalidDataException("Ungültige Linie");
                t.Lines.Add(line);
            }
            for(int j=Limit(1800);j>0;j--){
                var c=new Vehicle{Id=I(),Kind=Limit(6),Owner=I(),Target=I(),Index=I(),Line=I(),Lane=I(),S=F(),Speed=F(),Delay=F(),Wait=F(),Path=new List<Hop>()};
                for(int k=Limit(12000);k>0;k--){
                    var link=t.Link(I())??throw new InvalidDataException("Route unterbrochen");float a=F(),b=F();
                    Junction end=B()?t.Graph.Marks[link.Id].Find(m=>Math.Abs(m.s-b)<.01f).node:null;
                    c.Path.Add(new Hop(link,a,b,end));
                }
                if(c.Index<0||c.Index>=c.Path.Count)throw new InvalidDataException();
                t.Position(c);t.Cars.Add(c);
            }
            if(version>=2){
                t.Progression=B();t.CampaignId=r.ReadString();t.Result=(Outcome)Limit((int)Outcome.Continuing);
                if(t.CampaignId!=""&&t.Mission==null)throw new InvalidDataException("Unbekanntes Szenario");
                t.Completed=Limit((1<<Contracts.Length)-1);t.Surges=I();t.DebtDays=I();t.ExportsToday=I();t.DailyExports=I();t.TicketRevenue=Amount();
                foreach(var list in new[]{t.CashHistory,t.MoodHistory})for(int count=Limit(90);count>0;count--)list.Add(I());
                for(int i=0;i<t.Funding.Length;i++){t.Funding[i]=Limit(150);if(t.Funding[i]<50)throw new InvalidDataException();}
                for(int i=0;i<t.Policies.Length;i++)t.Policies[i]=B();
                for(int i=0;i<t.Districts.Length;i++){byte value=r.ReadByte();if(value>4)throw new InvalidDataException();t.Districts[i]=value;}
                for(int i=Limit(3);i>0;i--){
                    var credit=new Credit{Principal=Limit(250000),Remaining=Amount(),Daily=Amount()};
                    if(credit.Daily<=0||credit.Remaining<0)throw new InvalidDataException();t.Credits.Add(credit);
                }
                for(int i=Limit(t.Graph.Nodes.Count);i>0;i--){
                    var p=P();var node=t.Graph.Nodes.Find(n=>(n.P-p).Squared<.01f);
                    if(node==null)throw new InvalidDataException("Kreuzung nicht gefunden");
                    t.Graph.SetRule(node,(JunctionRule)Limit(3));
                }
                if(version>=3)t.MilestonesDone=Limit(Milestones.Length);
            }else if(t.Loan>0)t.Credits.Add(new Credit{Principal=(int)t.Loan,Remaining=t.Loan,Daily=t.Loan/30});
            t.MilestonesDone=Math.Max(t.MilestonesDone,Milestones.Count(m=>t.People.Count>=m.pop));
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
            t.Refresh();t.EstimateBudget();return t;
        }
    }

    public static class SaveStore
    {
        static readonly object Gate=new object();
        public static Task Write(string path,byte[] state)=>Task.Run(()=>{
            lock(Gate){
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                using var sha=SHA256.Create();
                var temp=path+".writing";
                using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
                    stream.WriteByte(0x46);stream.WriteByte(0x57);
                    var sum=sha.ComputeHash(state);stream.Write(sum,0,sum.Length);
                    using(var zip=new GZipStream(stream,CompressionLevel.Optimal,true))zip.Write(state,0,state.Length);
                    stream.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
            }
        });
        static byte[] Read(string path){
            using var stream=File.OpenRead(path);
            if(stream.ReadByte()!=0x46||stream.ReadByte()!=0x57)throw new InvalidDataException();
            byte[] sum=new byte[32];if(stream.Read(sum,0,32)!=32)throw new InvalidDataException();
            using var zip=new GZipStream(stream,CompressionMode.Decompress);
            using var memory=new MemoryStream();
            byte[] buffer=new byte[32768];int n;
            while((n=zip.Read(buffer,0,buffer.Length))>0){
                if(memory.Length+n>192*1024*1024)throw new InvalidDataException("Spielstand zu groß");
                memory.Write(buffer,0,n);
            }
            byte[] data=memory.ToArray();using var sha=SHA256.Create();
            if(!sha.ComputeHash(data).SequenceEqual(sum))throw new InvalidDataException("Prüfsumme falsch");
            return data;
        }
        public static (string name,int day,int map,bool sandbox,int stage,double cash) Header(string path)
        {
            lock(Gate){
                using var reader=new BinaryReader(new MemoryStream(Read(path)));
                int v=reader.ReadInt32();if(v<1||v>Town.Revision)throw new InvalidDataException();
                reader.ReadInt32();int map=reader.ReadInt32();var name=reader.ReadString();bool free=reader.ReadBoolean();
                int day=reader.ReadInt32()/24+1;reader.ReadSingle();reader.ReadInt32();
                double cash=reader.ReadDouble();reader.ReadDouble();int stage=reader.ReadInt32();
                if(map<0||map>3||stage<0||stage>=Town.Stages.Length||name.Length>128)throw new InvalidDataException();
                return(name,day,map,free,stage,cash);
            }
        }
        public static Town Load(string path,Dictionary<string,Facility> catalog,out bool backup){
            lock(Gate){
                backup=false;
                try{return Town.Restore(Read(path),catalog);}
                catch(Exception)when(File.Exists(path+".bak")){backup=true;return Town.Restore(Read(path+".bak"),catalog);}
            }
        }
    }
}
