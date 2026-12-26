using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
namespace Flutwerk
{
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
        public Dictionary<int,GridState> Grids=new Dictionary<int,GridState>();
        public double Income,Expenses,Balance,Loan;
        public int Jobs,Employed,Imports,Exports,Produced,Unemployed;
        public float Happiness=65;
        public int Milestone;
        public List<int> History=new List<int>();
        public List<Lot> Shops=new List<Lot>(),Homes=new List<Lot>(),Services=new List<Lot>(),Industry=new List<Lot>();
        public float RandomAt(int id,int k=0)=>Landscape.Hash(id,Hours,Land.Seed+k);
        public void Climate(){
            float time=Hours%24;
            Sun=Max(0,MathF.Sin((time-6)*MathF.PI/12));
            float roll=Landscape.Hash(Hours/9,7,Land.Seed);
            Weather=roll<.48f?0:roll<.73f?1:roll<.95f?(Season==3?4:2):3;
            Wind=Clamp(.63f+.24f*MathF.Sin(Hours*.34f)+(Weather==3?.3f:0),.18f,1);
            Temperature=(Season==0?10:Season==1?21:Season==2?9:-4)+Sun*7-Weather*1.35f;
            float tide=MathF.Sin(Hours*MathF.PI/6.21f)*1.02f;
            Sea=tide+(Weather==3?(Lots.Exists(l=>l.Key=="sperrwerk")?.72f:2.86f):0);
        }
        float Output(Lot b,int k){
            var d=b.Service;if(d==null||b.Fire||b.WaterDepth>.2f||b.Damage>85)return 0;
            float f=d.Output[k]*(b.Level==2?1.65f:1);
            if(k!=0)return f*(b.Supply[0]?1:.1f);
            if(b.Key=="wind")return f*Wind;
            if(b.Key=="solar")return f*Sun*(Weather==0?1:Weather==1?.68f:.34f);
            if(b.Key=="gezeiten"||b.Key=="mondkraft")return f*(.36f+.64f*Abs(MathF.Cos(Hours*MathF.PI/6.21f)));
            return f;
        }
        public void Refresh(){
            Climate();Homes.Clear();Shops.Clear();Services.Clear();Industry.Clear();Grids.Clear();Utilities=new GridState();
            Grids[Graph.Mainland]=Utilities;
            foreach(var b in Lots){
                b.Linked=Graph.Connected(b.StreetId);
                if(!b.Built)continue;
                if(b.Home)Homes.Add(b);else if(b.Service!=null)Services.Add(b);else if(b.Key=="C")Shops.Add(b);else if(b.Key=="I")Industry.Add(b);
                var comp=Graph.Component(b.StreetId);
                if(!Grids.TryGetValue(comp,out var grid))Grids.Add(comp,grid=new GridState());
                b.WaterDepth=Max(0,Sea-b.Y);
                for(int i=0;i<4;i++)grid.Capacity[i]+=Output(b,i);
                float users=b.Home?b.Residents:b.Staff;
                grid.Need[0]+=(1+users*(b.Key=="I"?1.9f:.74f))*(Sun<.1f?1.15f:1)*(Temperature<2?1.2f:1);
                grid.Need[1]+=.4f+users*.86f;
                grid.Need[2]+=.35f+users*.76f;
                grid.Need[3]+=users*(b.Key=="I"?.86f:.45f);
            }
            foreach(var b in Lots)if(b.Built){
                var g=Grids[Graph.Component(b.StreetId)];
                for(int k=0;k<4;k++)b.Supply[k]=g.Enough(k)||Landscape.Hash(b.Id,k,Land.Seed)<g.Capacity[k]/Max(.001f,g.Need[k]);
            }
        }
        public float Coverage(Lot b,string cover){
            float best=0;
            foreach(var f in Services){
                if(f.Service.Cover!=cover||!f.Linked||f.Fire||!f.Supply[0]||f.WaterDepth>.1f)continue;
                float staff=f.Capacity==0?1:.6f+.4f*f.Staff/f.Capacity;
                float quality=(1-(b.P-f.P).Length/(f.Service.Range*(f.Level==2?1.4f:1)))*staff;
                best=Max(best,quality);
            }
            return best;
        }
        public void Hour(bool dispatch=true){
            Hours++;Refresh();
            foreach(var road in Roads){road.Flow*=.76f;road.Condition=Clamp(road.Condition-(road.Flow+1)*.000028f+(Money>0?.00022f:0),.35f,1);}
            foreach(var car in Cars)car.Leg.Link.Flow+=.25f;
            int[] capacity=new int[4];int vacancies=0;
            foreach(var b in Lots){
                if(!b.Built)continue;
                b.Age++;
                if(b.Service==null)capacity[Zones.IndexOf(b.Key)]+=b.Capacity;
                b.Pollution=0;
                foreach(var f in Industry)b.Pollution+=Max(0,1-(b.P-f.P).Length/115)*4;
                foreach(var f in Services){
                    float distance=(b.P-f.P).Length;
                    b.Pollution+=Max(0,1-distance/166)*(f.Service.Dirt+f.Service.Noise*.27f);
                    if(f.Service.Drain>distance && f.Supply[0])b.WaterDepth=Max(0,b.WaterDepth-1.6f);
                }
                b.Pollution=Clamp(b.Pollution,0,100);
                if(!b.Fire && b.Service==null && b.Age>80 && RandomAt(b.Id,31)<.000055f*(1-Coverage(b,"feuer"))){
                    b.Fire=true;
                    var f=Services.Where(q=>q.Service.Cover=="feuer"&&q.Linked&&q.Supply[0]).OrderBy(q=>(q.P-b.P).Squared).FirstOrDefault();
                    if(f!=null)Send(f,b,4);
                }
                if(b.Fire && b.Age%8==0)b.Fire=false;
                b.Damage=Clamp(b.Damage+(b.Fire?7:b.WaterDepth>.15f?b.WaterDepth*6:-.32f),0,100);
                float park=Coverage(b,"park"),health=Coverage(b,"klinik"),safety=Coverage(b,"polizei"),school=Coverage(b,"schule");
                b.Value=Clamp(42+park*21+school*10+health*13+safety*6-b.Pollution*.75f-b.Damage*.4f+(b.District=="Garten"?9:0),0,100);
                b.Mood=Clamp(62+(b.Value-40)*.47f+(9-Tax[0])*2-b.Supply.Count(x=>!x)*14-(b.Linked?0:35)-b.WaterDepth*16-Delay*6,0,100);
                if(b.Service!=null)continue;
                int occupied=b.Home?b.Residents:b.Staff;
                b.Vacant=occupied==0?b.Vacant+1:0;
                if(b.Level<5 && b.Mood>54+b.Level*2 && occupied>=.6f*b.Capacity && b.Age%36==0){b.Level++;Version++;}
                if(b.Vacant>144 && b.Age%48==0){b.Level--;b.Vacant=0;Version++;}
                if(b.Home)vacancies+=Max(0,b.Capacity-b.Residents);
            }
            var byId=Lots.ToDictionary(l=>l.Id);
            var employers=Lots.Where(l=>!l.Home&&l.Built&&l.Linked&&l.WaterDepth<.1f&&!l.Fire).ToList();
            Jobs=employers.Sum(b=>b.Capacity);Employed=Unemployed=0;
            foreach(var b in Lots){b.Staff=0;b.Residents=0;}
            for(int i=People.Count-1;i>=0;i--){
                var a=People[i];
                if(!byId.TryGetValue(a.Home,out var h)||!h.Built||h.Residents>=h.Capacity||h.Mood<26 && RandomAt(a.Id,33)<.045f){People.RemoveAt(i);continue;}
                h.Residents++;a.Mood=h.Mood;
                if(Hours%2880==a.Id%2880)a.Age++;
                if(a.Age>92 && RandomAt(a.Id,6)<.002f){h.Residents--;People.RemoveAt(i);continue;}
                a.Health=Clamp(a.Health+(.35f+Coverage(h,"klinik")-h.Pollution*.024f),0,100);
                if(Hours%24==9 && a.Education<2 && RandomAt(a.Id,7)<.12f*Coverage(h,a.Education==0?"schule":"uni"))a.Education++;
                if(a.Age<18||a.Age>=67){a.Work=0;continue;}
                if(!byId.TryGetValue(a.Work,out var job)||!job.Linked||job.Staff>=job.Capacity||job.Fire||job.WaterDepth>.2f){
                    job=null;float best=-9999;
                    for(int j=0;j<Min(14,employers.Count);j++){
                        var option=employers[(a.Id+Hours*13+j*17)%employers.Count];
                        if(option.Staff>=option.Capacity||option.Key=="O"&&a.Education<1)continue;
                        float quality=(option.Key=="O"?250:option.Service==null?50:120)-(option.P-h.P).Length;
                        if(quality>best){best=quality;job=option;}
                    }
                }
                a.Work=job?.Id??0;a.Income=job==null?0:48+a.Education*19+job.Level*4;
                if(job!=null){job.Staff++;Employed++;}else Unemployed++;
            }
            Happiness=People.Count>0?People.Average(a=>a.Mood):65;
            Demand[0]=Clamp(77+(Jobs-Employed)*.42f-vacancies*.21f+(Happiness-65)*.7f-(Tax[0]-9)*3,0,100);
            Demand[1]=Clamp(41+People.Count*.21f-capacity[1]*.83f-(Tax[1]-9)*3,0,100);
            Demand[2]=Clamp(63+People.Count*.29f-capacity[2]*.74f-(Tax[2]-9)*3,0,100);
            Demand[3]=Clamp(14+People.Count*.25f-capacity[3]*.71f-(Tax[3]-9)*3,0,100);
            foreach(var h in Homes)if(h.Built&&h.Linked&&h.Mood>40&&h.Residents<h.Capacity&&h.Supply[0]&&h.Supply[1]&&RandomAt(h.Id,2)<.18f+Demand[0]*.006f){
                int group=Next;
                int size=Min(1+(int)(RandomAt(h.Id,3)*4),h.Capacity-h.Residents);
                for(int j=0;j<size;j++){
                    var a=new Resident{Id=Next++,Household=group,Home=h.Id,Age=j<2?19+(int)(RandomAt(Next,5)*48):2+(int)(RandomAt(Next,9)*15),Education=RandomAt(Next,4)<.39f?1:0};
                    People.Add(a);h.Residents++;
                }
            }
            if(Utilities.Capacity[0]>Utilities.Need[0]+2&&Utilities.Capacity[1]>Utilities.Need[1]+2){
                foreach(var b in Lots)if(!b.Built&&b.Linked&&b.Y>Sea){
                    float demand=Demand[Zones.IndexOf(b.Key)];
                    if(demand<5)continue;
                    b.Progress+=demand*.0022f*(.5f+RandomAt(b.Id,10));
                    if(b.Progress>=1){b.Progress=0;b.Level=1;Version++;}
                }
            }
            Trade(dispatch);Budget();
            if(Hours%24==0){History.Add(People.Count);if(History.Count>90)History.RemoveAt(0);LastRiders=0;}
            if(dispatch)Dispatch();
            int[] goals={100,400,1000,2500,5000,10000,50000};
            if(Milestone<goals.Length&&People.Count>=goals[Milestone]){Milestone++;Pay(-5000*Milestone);Status="Stadtstufe "+Milestone+" erreicht";}
        }
        void Trade(bool dispatch){
            Imports=Exports=Produced=0;
            foreach(var b in Industry){
                int n=b.Linked&&b.Supply[0]&&b.Supply[1]?b.Staff/2:0;
                b.Inventory+=n;Produced+=n;
                if(b.Inventory>80){Exports+=b.Inventory-80;b.Inventory=80;}
                b.Profit=n*8-b.Staff*2-b.Level;
            }
            foreach(var shop in Shops)if(shop.Linked){
                int need=Max(0,shop.Staff*2-shop.Inventory);
                var factory=Industry.Where(f=>f.Linked&&f.Inventory>0).OrderBy(f=>(f.P-shop.P).Squared).FirstOrDefault();
                int supply=Min(need,factory?.Inventory??0);
                if(factory!=null && supply>0){
                    factory.Inventory-=supply;if(dispatch && Hours%3==0)Send(factory,shop,1);
                }
                Imports+=need-supply;shop.Inventory+=need;
                int sales=Min(shop.Inventory,Min(shop.Staff,People.Count/Max(1,Shops.Count*4)));
                shop.Inventory-=sales;shop.Profit=sales*7-(need-supply)*3-shop.Staff;
            }
        }
        void Budget(){
            Income=People.Sum(a=>a.Income)*Tax[0]/100+Exports*(Services.Any(f=>f.Key=="hafen")?5:2)+Fares;
            Expenses=Services.Sum(f=>f.Service.Upkeep*(f.Level==2?1.5:1))+Roads.Sum(r=>r.Length*.041+r.BridgeLength*.1)+Imports*1.25+Lines.Count*68;
            foreach(var b in Lots)if(b.Built&&b.Service==null&&!b.Home&&b.Supply[0])
                Income+=b.Staff*(b.Key=="O"?115:75)*Tax[Zones.IndexOf(b.Key)]*.01+Max(0,b.Profit)*.12;
            Expenses+=Loan*.002;
            Balance=Income-Expenses;
            if(!Sandbox)Money+=Balance/24;
            Fares=0;
        }
    }
}
