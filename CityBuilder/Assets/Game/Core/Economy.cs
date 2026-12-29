using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
namespace Flutwerk
{
    public readonly struct Factor
    {
        public readonly string Name,English;
        public readonly float Value;
        public Factor(string name,string english,float value){Name=name;English=english;Value=value;}
    }
    public sealed partial class Town
    {
        public class GridState {
            public float[] Capacity=new float[4],Need=new float[4];
            public bool Enough(int key)=>Capacity[key]>=Need[key];
        }
        public string[] Seasons={"Frühling","Sommer","Herbst","Winter"};
        public string[] Skies={"Klar","Wolkig","Regen","Sturm","Schnee"};
        public int Season=>Hours/(24*30)%4;
        public int Weather {get;private set;}
        public float Temperature,Wind,Sea,Sun;
        public float[] Demand={86,48,70,23};
        public GridState Utilities=new GridState();
        readonly Dictionary<int,GridState> powerByRoad=new Dictionary<int,GridState>(),waterByRoad=new Dictionary<int,GridState>();
        public double Income,Expenses,Balance,Loan;
        public int Jobs,Employed,Imports,Exports,Produced,Unemployed;
        public float Happiness=65;
        public int Milestone;
        public List<int> History=new List<int>();
        public List<Lot> Shops=new List<Lot>(),Homes=new List<Lot>(),Services=new List<Lot>(),Industry=new List<Lot>();
        public float RandomAt(int id,int k=0)=>Landscape.Hash(id,Hours,Land.Seed+k);

        public float Output(Lot b,int k)
        {
            var d=b.Service;
            if(d==null||!b.Built||!b.Linked||b.Fire||b.WaterDepth>.2f||b.Damage>=85)return 0;
            var road=Link(b.StreetId);
            if(road==null||!(k==0?road.PowerLine:road.WaterLine))return 0;
            float f=d.Output[k]*(b.Level==2?1.65f:1)*Fund(d);
            if(k!=0)return b.Supply[0]?f:0;
            if(b.Key=="wind")return f*Wind;
            if(b.Key=="solar")return f*Sun*(Weather==0?1:Weather==1?.68f:.34f);
            if(b.Key=="gezeiten"||b.Key=="mondkraft")return f*(.36f+.64f*Abs(MathF.Cos(Hours*MathF.PI/6.21f)));
            return f;
        }
        static readonly float[] roadNoise={1.2f,3,5,10,2,2,6,.1f};

        // Wasserwerke benötigen Strom aus ihrem eigenen Netz. Zuerst Strom zuteilen,
        // dann erst die Pumpen und die übrigen Versorger auswerten. Kein Vorstundenrest.
        public void Refresh()
        {
            Climate();Homes.Clear();Shops.Clear();Services.Clear();Industry.Clear();powerByRoad.Clear();waterByRoad.Clear();
            float density=1+Max(0,Milestone-3)*.15f;foreach(var b in Lots)b.DensityFactor=density;
            var powerComp=UtilityComponents(true);var waterComp=UtilityComponents(false);
            var powerGrids=new Dictionary<int,GridState>();var waterGrids=new Dictionary<int,GridState>();
            GridState GridFor(Dictionary<int,GridState> dict,int comp){if(!dict.TryGetValue(comp,out var g)){g=new GridState();dict.Add(comp,g);}return g;}
            Utilities=new GridState();
            foreach(var b in Lots){
                b.Linked=Graph.Connected(b.StreetId,b.S);
                if(!b.Built)continue;
                if(b.Home)Homes.Add(b);else if(b.Service!=null)Services.Add(b);else if(b.Key=="C")Shops.Add(b);else if(b.Key=="I")Industry.Add(b);
            }
            if(Services.Exists(f=>f.Service.Drain>0))Flood.Invalidate();
            Flood.Update(this,Sea);
            void WaterAccess(){
                bool accessChanged=false;
                foreach(var r in Roads){
                    bool submerged=false;
                    if(Sea>1.15f&&r.Type!=Street.Deich)
                        for(int i=0;i<r.H.Length;i++)if(UnderWater(r.Points[i],r.H[i]+.16f)){submerged=true;break;}
                    if(submerged!=r.Flooded){accessChanged=true;r.Flooded=submerged;}
                }
                if(accessChanged){
                    Graph.RefreshAccess();
                    foreach(var line in Lines)line.Routed=false;
                    foreach(var b in Lots)b.Linked=Graph.Connected(b.StreetId,b.S);
                }
                foreach(var b in Lots)b.WaterDepth=UnderWater(b.P,b.Y)?Sea-b.Y:0;
            }
            WaterAccess();
            foreach(var b in Lots){
                if(!b.Built)continue;
                var gp=GridFor(powerGrids,powerComp[b.StreetId]);var gw=GridFor(waterGrids,waterComp[b.StreetId]);
                float users=b.Home?b.Residents:b.Staff;
                gp.Need[0]+=(1+users*(b.Key=="I"?1.9f:.74f))*(Sun<.1f?1.15f:1)*(Temperature<2?1.2f:1);
                gw.Need[1]+=.4f+users*.86f;
                gw.Need[2]+=.35f+users*.76f;
                gw.Need[3]+=users*(b.Key=="I"?.86f:.45f)*(Active(Policy.Recycling)?.7f:1);
            }
            bool Supplied(Lot b,GridState g,int k)=>g.Enough(k)||Landscape.Hash(b.Id,k,Land.Seed)<g.Capacity[k]/Max(.001f,g.Need[k]);
            void DistributePower(){
                foreach(var grid in powerGrids.Values)grid.Capacity[0]=0;
                foreach(var b in Services)powerGrids[powerComp[b.StreetId]].Capacity[0]+=Output(b,0);
                foreach(var b in Lots)if(b.Built)b.Supply[0]=Supplied(b,powerGrids[powerComp[b.StreetId]],0);
            }
            DistributePower();
            // Ein trocken gepumpter Straßenzug öffnet sofort wieder. Dadurch
            // können weitere Pumpen und Versorger ans Netz kommen.
            if(Sea>.1f){
                bool drained;
                do{
                    drained=false;
                    foreach(var b in Services)if(b.Service.Drain>0&&Operational(b))
                        drained|=Flood.Drain(this,b,b.Service.Drain*(b.Level==2?1.4f:1)*Fund(b.Service));
                    if(drained){WaterAccess();DistributePower();}
                }while(drained);
            }
            foreach(var f in Services){
                var g=GridFor(waterGrids,waterComp[f.StreetId]);
                if(f.Linked&&waterComp[f.StreetId]>0)for(int k=1;k<4;k++)g.Capacity[k]+=Output(f,k);
            }
            foreach(var b in Lots)if(b.Built){
                var g=GridFor(waterGrids,waterComp[b.StreetId]);
                for(int k=1;k<4;k++)b.Supply[k]=Supplied(b,g,k);
            }
            var outside=Roads.Find(r=>r.Outside);
            if(outside!=null){
                if(powerGrids.TryGetValue(powerComp[outside.Id],out var mpg)){Utilities.Capacity[0]=mpg.Capacity[0];Utilities.Need[0]=mpg.Need[0];}
                if(waterGrids.TryGetValue(waterComp[outside.Id],out var mwg))for(int k=1;k<4;k++){Utilities.Capacity[k]=mwg.Capacity[k];Utilities.Need[k]=mwg.Need[k];}
            }
            foreach(var r in Roads){
                if(r.PowerLine && powerGrids.TryGetValue(powerComp[r.Id],out var power))powerByRoad[r.Id]=power;
                if(r.WaterLine && waterGrids.TryGetValue(waterComp[r.Id],out var water))waterByRoad[r.Id]=water;
            }
            RefreshLines();RefreshRefuges(false);CountZoneSpace();
        }

        // Versorgungs-Komponenten: Strom nur über Straßen mit Stromleitung, Wasser/Abwasser/Müll nur über Wasserleitungen.
        Dictionary<int,int> UtilityComponents(bool power){
            var comp=new Dictionary<int,int>();int next=0;
            foreach(var r in Roads){
                if(comp.ContainsKey(r.Id))continue;
                if(!(power?r.PowerLine:r.WaterLine)){comp[r.Id]=-1000-r.Id;continue;}
                int id=++next;var q=new Queue<Road>();q.Enqueue(r);comp[r.Id]=id;
                while(q.Count>0){
                    var cur=q.Dequeue();if(!Graph.Marks.TryGetValue(cur.Id,out var marks))continue;
                    foreach(var m in marks)foreach(int nid in m.node.Streets){
                        var nr=Link(nid);
                        if(nr!=null&&(power?nr.PowerLine:nr.WaterLine)&&!comp.ContainsKey(nid)){comp[nid]=id;q.Enqueue(nr);}
                    }
                }
            }
            return comp;
        }

        public enum GrowthBlock { None, Road, Flood, Power, Water, Sewage, Demand, Funds, Track }
        public GrowthBlock Blocked(Lot b)
        {
            if(OnTrack(b))return GrowthBlock.Track;
            if(!b.Linked)return GrowthBlock.Road;
            if(b.WaterDepth>.05f)return GrowthBlock.Flood;
            if(!powerByRoad.TryGetValue(b.StreetId,out var p)||p.Capacity[0]<=p.Need[0]+2)return GrowthBlock.Power;
            if(!waterByRoad.TryGetValue(b.StreetId,out var w)||w.Capacity[1]<=w.Need[1]+2)return GrowthBlock.Water;
            if(HasInterchange&&!Sandbox&&w.Capacity[2]<=w.Need[2]+2)return GrowthBlock.Sewage;
            if(Demand[ZoneOf(b.Key)]<5)return GrowthBlock.Demand;
            if(Active(Policy.Stilts)&&!b.OnStilts&&!CanPay(250))return GrowthBlock.Funds;
            return GrowthBlock.None;
        }

        readonly Dictionary<int,(float clinic,float school,float college)> education=new Dictionary<int,(float,float,float)>();
        void Neighbourhood(Lot b,int bonus,bool dispatch)
        {
            b.Age++;
            var road=Link(b.StreetId);
            float noise=roadNoise[(int)road.Type]*(1+Min(3,road.Flow*.06f)),dirt=0;
            foreach(var f in Industry){
                float k=Max(0,1-(b.P-f.P).Length/115);
                dirt+=k*(f.Dense?8:5)*(1.12f-.1f*f.Level);
                noise+=k*(f.District=="Hafen"?6:4);
            }
            foreach(var f in Services){
                float k=Max(0,1-(b.P-f.P).Length/166);
                dirt+=k*f.Service.Dirt;noise+=k*f.Service.Noise;
            }
            b.Pollution=Clamp(dirt,0,100);
            b.Noise=Clamp(noise*(Active(Policy.QuietHours)?.7f:1),0,100);
            if(!b.Fire&&b.Service==null&&b.Age>80&&RandomAt(b.Id,31)<.000055f*(1-Coverage(b,"feuer"))){
                b.Fire=true;b.FireHours=0;Announce("Brand in der "+road.Name,"Fire on "+road.Name);
            }
            if(b.Fire){
                if(b.FireHours==0||b.FireHours%3==0){
                    var station=Services.Where(q=>q.Service.Cover=="feuer"&&Operational(q)&&ServiceDistance(q,b)<ServiceRange(q.Service,q.Level))
                        .OrderBy(q=>ServiceDistance(q,b)).FirstOrDefault();
                    if(station!=null){
                        if(dispatch){if(!Cars.Exists(c=>c.Target==b.Id&&c.Kind==4))Send(station,b,4);}
                        else if(b.FireHours>=3)b.Fire=false;
                    }
                }
                if(++b.FireHours>=10||b.WaterDepth>.2f)b.Fire=false;
            }
            b.Damage=Clamp(b.Damage+(b.Fire?7:b.WaterDepth>.15f?b.WaterDepth*6:-.32f),0,100);
            float park=Coverage(b,"park"),health=Coverage(b,"klinik"),safety=Coverage(b,"polizei"),school=Coverage(b,"schule");
            if(b.Home)education[b.Id]=(health,school,Coverage(b,"uni"));
            b.Value=Clamp(42+park*21+school*10+health*13+safety*6-b.Pollution*.75f-b.Noise*.27f-b.Damage*.4f+(b.District=="Altstadt"?15:0),0,100);
            int tax=Tax[b.Service!=null?0:ZoneOf(b.Key)];
            int lacking=0;foreach(bool supplied in b.Supply)if(!supplied)lacking++;
            b.Mood=MoodOf(b,bonus,tax,lacking,null);
            if(b.Service!=null)return;
            int occupied=b.Home?b.Residents:b.Staff;
            b.Vacant=occupied==0?b.Vacant+1:0;
            if(b.Level<5&&b.Mood>54+b.Level*2&&occupied>=.6f*b.Capacity&&b.Age%36==0&&b.Age>=36&&Operational(b)&&b.Supply[1]){
                b.Level++;Version++;
            }
            if(b.Vacant>144&&b.Age%48==0){b.Level--;b.Vacant=0;Version++;if(!b.Built)b.Age=0;}
        }

        // Stimmung und Nachfrage bestehen aus benannten Anteilen. Die Oberfläche zeigt dieselben Zahlen, mit denen gerechnet wird.
        float MoodOf(Lot b,int bonus,int tax,int lacking,List<Factor> why)
        {
            float sum=62;
            void Part(string de,string en,float value){sum+=value;if(why!=null&&Abs(value)>=.5f)why.Add(new Factor(de,en,value));}
            Part("Wahrzeichen und Hochschule","Landmarks and university",bonus);
            Part("Gartenviertel","Garden district",b.District=="Garten"?8:0);
            Part("Lage und Bodenwert","Location and land value",(b.Value-40)*.47f);
            Part("Steuern","Taxes",(9-tax)*2);
            Part("Fehlende Versorgung","Missing utilities",-lacking*14);
            Part("Kein Straßenanschluss","No road access",b.Linked?0:-35);
            Part("Hochwasser","Flooding",-b.WaterDepth*16);
            Part("Stau","Traffic jams",-Delay*6);
            Part("Brand","Fire",b.Fire?-25:0);
            return Clamp(sum,0,100);
        }
        public List<Factor> MoodFactors(Lot b)
        {
            var list=new List<Factor>();int lacking=0;foreach(bool supplied in b.Supply)if(!supplied)lacking++;
            MoodOf(b,Services.Where(Operational).Sum(f=>f.Service.Bonus),Tax[b.Service!=null?0:ZoneOf(b.Key)],lacking,list);
            list.Sort((x,y)=>Abs(y.Value).CompareTo(Abs(x.Value)));return list;
        }

        readonly int[] zoneCapacity=new int[4];
        int vacantHomes;
        float DemandOf(int z,List<Factor> why)
        {
            float sum=0;
            void Part(string de,string en,float value){sum+=value;if(why!=null&&Abs(value)>=.5f)why.Add(new Factor(de,en,value));}
            Part("Grundnachfrage","Base demand",z==0?77:z==1?41:z==2?63:14);
            if(z==0){
                Part("Offene Stellen","Open jobs",(Jobs-Employed)*.42f);
                Part("Leere Wohnungen","Vacant homes",-vacantHomes*.21f);
                Part("Zufriedenheit","Happiness",(Happiness-65)*.7f);
                Part("Arbeitslosigkeit","Unemployment",-Unemployed*.05f);
            }else{
                Part("Einwohner","Residents",People.Count*(z==1?.21f:z==2?.29f:.25f));
                Part("Vorhandene Betriebe","Existing businesses",-zoneCapacity[z]*(z==1?.83f:z==2?.74f:.71f));
            }
            Part("Steuersatz","Tax rate",-(Tax[z]-9)*3);
            return Clamp(sum,0,100);
        }
        public List<Factor> DemandFactors(int zone){var list=new List<Factor>();DemandOf(zone,list);return list;}

        void Residents(List<Lot> employers)
        {
            Jobs=employers.Sum(b=>b.Capacity);Employed=Unemployed=0;
            foreach(var b in Lots){b.Staff=0;b.Residents=0;}
            double mood=0;
            // Bewohner in derselben Reihenfolge behalten, auch wenn durch eine
            // Sturmflut viele zugleich wegziehen. Ihre Fahrten enden ebenfalls.
            int write=People.Count;
            HashSet<int> departed=null;
            void Leave(Resident a)=>(departed??=new HashSet<int>()).Add(a.Id);
            for(int i=People.Count-1;i>=0;i--){
                var a=People[i];var h=Plot(a.Home);
                if(h==null||!h.Built||h.Residents>=h.Capacity||h.Residents>=h.Evacuated&&h.Mood<26&&RandomAt(a.Id,33)<.045f){Leave(a);continue;}
                if(Hours%2880==a.Id%2880)a.Age++;
                if(a.Age>92&&RandomAt(a.Id,6)<.002f){Leave(a);continue;}
                h.Residents++;var area=education[h.Id];
                float strain=(h.Supply[1]?0:.45f)+(h.Supply[2]?0:.3f)+(h.Supply[3]?0:.2f); // Ohne Trinkwasser und Entsorgung werden Menschen krank.
                bool safe=h.Residents<=h.Evacuated;
                a.Health=Clamp(a.Health+(safe?.4f:.35f+area.clinic-h.Pollution*.024f-h.WaterDepth*.5f-strain-(h.Fire?2:0)),0,100);
                if(a.Health<8&&RandomAt(a.Id,41)<.01f){Leave(a);h.Residents--;continue;}
                People[--write]=a;
                if(Hours%24==9&&a.Education<2&&RandomAt(a.Id,7)<.12f*(a.Education==0?area.school:area.college))a.Education++;
                a.Mood=Clamp(h.Mood-Max(0,60-a.Health)*.2f,0,100);
                if(a.Age<18||a.Age>=67||!h.Linked){a.Work=0;a.Income=0;mood+=a.Mood;continue;}
                var job=Plot(a.Work);
                if(job==null||!Employs(job)||job.Staff>=job.Capacity){
                    job=null;float best=float.NegativeInfinity;
                    int count=employers.Count;
                    int offset=count==0?0:(int)(((long)a.Id*1877+(long)Hours*13)%count);
                    // Auch bei 17, 34, ... Betrieben verschiedene Stellen prüfen.
                    int stride=count%17==0?1:17;
                    for(int j=0;j<Min(18,count);j++){
                        var option=employers[(offset+j*stride)%count];
                        if(option.Staff>=option.Capacity||option.Key=="O"&&a.Education<1)continue;
                        float quality=(option.Key=="O"?210:option.Service==null?50:120)-(option.P-h.P).Length;
                        if(quality>best){best=quality;job=option;}
                    }
                }
                a.Work=job?.Id??0;a.Income=job==null?0:48+a.Education*19+job.Level*4;
                if(job!=null){job.Staff++;Employed++;a.Mood=Max(0,a.Mood-Max(0,(job.P-h.P).Length-500)*.018f);}
                else{Unemployed++;a.Mood=Max(0,a.Mood-8);}
                mood+=a.Mood;
            }
            if(write>0){
                People.RemoveRange(0,write);
                Cars.RemoveAll(c=>c.Owner!=0&&departed.Contains(c.Owner));
            }
            Happiness=People.Count>0?(float)(mood/People.Count):65;
        }
        static bool Employs(Lot b)=>!b.Home&&b.Built&&b.Capacity>0&&b.Linked&&b.WaterDepth<=.15f&&!b.Fire&&b.Damage<85;

        void CountZoneSpace()
        {
            vacantHomes=0;Array.Clear(zoneCapacity,0,4);
            foreach(var b in Lots)if(b.Built&&b.Service==null&&b.Linked){
                zoneCapacity[ZoneOf(b.Key)]+=b.Capacity;
                if(b.Home)vacantHomes+=Max(0,b.Capacity-b.Residents);
            }
        }
        void Develop()
        {
            CountZoneSpace();
            for(int z=0;z<4;z++)Demand[z]=DemandOf(z,null);
            foreach(var h in Homes)if(Operational(h)&&h.Mood>40&&h.Residents<h.Capacity&&h.Supply[1]&&RandomAt(h.Id,2)<.12f+Demand[0]*.006f){
                int group=Next;
                int size=Min(1+(int)(RandomAt(h.Id,3)*4),h.Capacity-h.Residents);
                for(int j=0;j<size;j++){
                    var a=new Resident{Id=Next++,Household=group,Home=h.Id,Age=j<2?19+(int)(RandomAt(Next,5)*48):2+(int)(RandomAt(Next,9)*15),Education=RandomAt(Next,4)<.39f?1:0,Mood=h.Mood};
                    People.Add(a);h.Residents++;
                }
            }
            foreach(var b in Lots)if(!b.Built&&Blocked(b)==GrowthBlock.None){
                b.Progress+=Demand[ZoneOf(b.Key)]*.0022f*(.5f+RandomAt(b.Id,10));
                if(b.Progress<1)continue;
                if(Active(Policy.Stilts)&&!b.OnStilts){Pay(250);b.Y+=1.6f;b.OnStilts=true;}
                b.Progress=0;b.Level=1;Version++;
            }
        }

        public void Hour(bool dispatch=true)
        {
            Depart(1);Hours++;if(Hours%24==0)RecordDay();
            Refresh();education.Clear();
            foreach(var r in Roads){r.Flow*=.76f;r.Condition=Clamp(r.Condition-(r.Flow+1)*.000028f+(Money>0?.00022f*Fund(Department.Transport):0),.35f,1);}
            foreach(var car in Cars)if(car.Kind!=6)car.Leg.Link.Flow+=.25f;
            int bonus=Services.Where(Operational).Sum(f=>f.Service.Bonus);
            foreach(var b in Lots)if(b.Built)Neighbourhood(b,bonus,dispatch);
            RefreshRefuges(dispatch);
            Residents(Lots.Where(Employs).ToList());
            Develop();Refresh();
            Trade(dispatch);
            if(dispatch){Dispatch();Sightseeing();}
            Budget();EvaluateProgress();
        }

        void Trade(bool dispatch)
        {
            Imports=Exports=Produced=0;
            foreach(var b in Industry){
                int n=Operational(b)&&b.Supply[1]?(int)Round(b.Staff*(b.District=="Hafen"?.625f:.5f)):0;
                b.Inventory+=n;Produced+=n;
                b.Profit=n*8-b.Staff*2-b.Level;
            }
            foreach(var shop in Shops){
                if(!Operational(shop)||!shop.Supply[1]){shop.Profit=-shop.Staff;continue;}
                int need=Max(0,shop.Staff*2-shop.Inventory),remaining=need;
                while(remaining>0){
                    Lot factory=null;float nearest=float.MaxValue;
                    foreach(var f in Industry)if(f.Inventory>0&&Operational(f)){
                        float d=(f.P-shop.P).Squared;if(d<nearest){nearest=d;factory=f;}
                    }
                    if(factory==null)break;
                    int supply=Min(remaining,factory.Inventory);
                    factory.Inventory-=supply;remaining-=supply;
                    if(dispatch&&Hours%3==0)Send(factory,shop,1);
                }
                Imports+=remaining;shop.Inventory+=need;
                int sales=Min(shop.Inventory,Min(shop.Staff,People.Count/Max(1,Shops.Count*4)));
                shop.Inventory-=sales;shop.Profit=sales*7-remaining*3-shop.Staff;
            }
            // Erst örtliche Läden beliefern. Nur den verbleibenden Überschuss exportieren.
            foreach(var f in Industry)if(f.Inventory>80&&Operational(f)){Exports+=f.Inventory-80;f.Inventory=80;}
            ExportsToday+=Exports;
        }
    }
}
