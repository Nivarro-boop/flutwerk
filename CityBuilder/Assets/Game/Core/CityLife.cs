using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public sealed partial class Town
    {
        // Names belong to painted areas. Two disconnected areas may share a policy.
        public readonly Dictionary<int,string> QuarterNames=new Dictionary<int,string>();
        public string QuarterAt(Point at)=>QuarterNames.TryGetValue(BlockAt(at),out var name)?name:"";
        public List<int> QuarterCells(int start){
            var cells=new List<int>();
            if(start<0||start>=Districts.Length||Districts[start]==0)return cells;
            var seen=new bool[Districts.Length];
            void Visit(int k){
                if(k<0||k>=seen.Length||seen[k]||Districts[k]!=Districts[start])return;
                seen[k]=true;cells.Add(k);
            }
            Visit(start);
            for(int j=0;j<cells.Count;j++){
                int k=cells[j];
                if(k%Blocks!=0)Visit(k-1);
                if(k%Blocks<Blocks-1)Visit(k+1);
                Visit(k-Blocks);Visit(k+Blocks);
            }
            return cells;
        }
        public bool RenameQuarter(int start,string title){
            if(title==null||title.Length>32||title.Any(c=>char.IsControl(c)||c=='<'||c=='>'))return false;
            var cells=QuarterCells(start);if(cells.Count==0)return false;
            title=title.Trim();
            foreach(int k in cells){
                if(title=="")QuarterNames.Remove(k);else QuarterNames[k]=title;
            }
            DistrictVersion++;return true;
        }
        void ConnectQuarters(List<int> painted){
            if(QuarterNames.Count==0)return;
            var seen=new HashSet<int>();
            foreach(int i in painted){
                if(seen.Contains(i)||Districts[i]==0)continue;
                var area=QuarterCells(i);seen.UnionWith(area);
                var name=area.Where(QuarterNames.ContainsKey).GroupBy(k=>QuarterNames[k])
                    .OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).FirstOrDefault()?.Key;
                if(name!=null)foreach(int k in area)QuarterNames[k]=name;
            }
        }

        public int Visitors,VisitorRevenue;
        public readonly List<int> PriceHistory=new List<int>(),NetHistory=new List<int>();
        public int PricePerMetre(Lot lot){
            if(!lot.Built||lot.Service!=null)return 0;
            float scarcity=Clamp((Demand[ZoneOf(lot.Key)]-45)/300f,-.15f,.2f);
            float location=lot.Value*22+lot.Mood*6+lot.Level*140+600;
            float risk=lot.Fire||lot.WaterDepth>.12f?.5f:1;
            return (int)Round(location*(1+scarcity)*risk*(1-lot.Damage*.006f)*(lot.Dense?1.12f:1));
        }
        public int HousingPrice(){
            long sum=0;int count=0;
            foreach(var h in Homes){sum+=PricePerMetre(h);count++;}
            return (int)(sum/Max(count,1));
        }
        public static int Appeal(string key)=>key switch{
            "stadion"=>560,"oper"=>340,"gaerten"=>420,"leuchtturm"=>240,"markt"=>48,
            "park"=>38,"bad"=>65,"pavillon"=>32,"sport"=>18,_=>0
        };
        void Tourism(){
            int attraction=0,capacity=HasAccess?115:0;
            foreach(var b in Services)if(Operational(b)){
                attraction+=Appeal(b.Key)*(b.Key=="stadion"&&Day%3==0?3:1);
                capacity+=b.Key switch{"airport"=>1800,"bahnhof"=>110,"anleger"=>50,_=>0};
            }
            foreach(var l in Lines)if(l.Active)capacity+=l.Mode==TransitMode.Rail?280:l.Mode==TransitMode.Metro?80:25;
            double season=Season==1?1.25:Season==3?.76:1;
            Visitors=(int)Round(Min(capacity,attraction*season)*(Weather==3?.18:Weather==2?.72:1)*Clamp(.45+Happiness*.007,.4,1.15));
            VisitorRevenue=Visitors*3+Min(Visitors,Shops.Count*12)*2;
        }
        void Sightseeing(){
            if(Visitors==0||Hours%24<8||Hours%24>20)return;
            var sites=Services.Where(q=>Appeal(q.Key)>0&&Operational(q)).ToList();
            var hubs=Services.Where(q=>(q.Key=="airport"||q.Key=="bahnhof"||q.Key=="anleger")&&Operational(q)).ToList();
            if(hubs.Count==0)hubs=Shops;
            if(hubs.Count==0||sites.Count==0)return;
            for(int i=0;i<Min(10,1+Visitors/90);i++){
                var a=hubs[(Hours+i)%hubs.Count];var b=sites[(Hours+i)%sites.Count];
                Send(a,b,(a.P-b.P).Length<220?6:0);
            }
        }

        // Evacuation is temporary: residents keep their home and workplace.
        public bool AutoEvacuate=true;
        public int OrderUntil,AtRisk,Sheltered,Beds;
        readonly HashSet<int> shelteredResidents=new HashSet<int>();
        public bool IsSheltered(Resident person)=>shelteredResidents.Contains(person.Id);
        public bool EvacuationOrdered=>Hours<OrderUntil;
        public static int ShelterBeds(string key)=>key=="schutzraum"?450:key=="stadion"?1200:key=="schule"?75:0;
        public void OrderEvacuation(bool active){
            OrderUntil=active?Hours+12:0;RefreshRefuges(false);
        }
        public void RefreshRefuges(bool dispatch){
            Beds=0;Sheltered=0;AtRisk=0;shelteredResidents.Clear();
            foreach(var h in Homes)h.Evacuated=0;
            float crest=PeakIn(EvacuationOrdered?12:4);
            var shelters=new List<Lot>();
            foreach(var q in Services){
                q.Evacuated=0;
                if(ShelterBeds(q.Key)<=0||!Operational(q)||q.Y<crest+.15f)continue;
                shelters.Add(q);Beds+=ShelterBeds(q.Key);
            }
            foreach(var h in Homes){
                bool danger=h.Fire||h.WaterDepth>.05f||crest>2.1f&&h.Y<crest+.1f;
                if(danger)AtRisk+=h.Residents;
                if(!EvacuationOrdered&&(!AutoEvacuate||!danger)||h.Residents==0)continue;
                h.Evacuated=-1;
            }
            // In a citywide order, actual incidents have priority over precautionary departures.
            foreach(var h in Homes.Where(b=>b.Evacuated<0).OrderByDescending(b=>b.Fire).ThenBy(b=>b.Y)){
                h.Evacuated=0;
                if(Sheltered>=Beds)continue;
                int left=h.Residents;
                foreach(var q in shelters){
                    int n=Min(left,ShelterBeds(q.Key)-q.Evacuated);if(n<=0)continue;
                    if(dispatch&&Hours%3==0&&Cars.Count<1600&&!Cars.Exists(c=>c.Target==q.Id&&c.Kind==2&&c.Line==0))Send(h,q,2);
                    h.Evacuated+=n;q.Evacuated+=n;left-=n;Sheltered+=n;
                    if(left==0)break;
                }
            }
            if(Sheltered==0)return;
            // Wie bei der Gesundheitsberechnung von hinten zählen. Bei knappen
            // Plätzen bleiben nur tatsächlich geschützte Personen zu Hause bzw. in der Halle.
            var remaining=Homes.Where(h=>h.Evacuated>0).ToDictionary(h=>h.Id,h=>h.Evacuated);
            for(int i=People.Count-1;i>=0&&shelteredResidents.Count<Sheltered;i--){
                var a=People[i];
                if(!remaining.TryGetValue(a.Home,out int n)||n==0)continue;
                shelteredResidents.Add(a.Id);remaining[a.Home]=n-1;
            }
        }
    }
}
