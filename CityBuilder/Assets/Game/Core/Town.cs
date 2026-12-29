using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public sealed class Facility
    {
        public string Key,Name,Category,Cover,Info;
        public int Price,Upkeep,W,D,Jobs,Range,Dirt,Noise,Bonus,Drain,Stage;
        public int[] Output;
        public bool Shore;
        public Facility(string line){
            var v=line.Split('|');int N(int i)=>int.Parse(v[i]);
            Key=v[0];Name=v[1];Category=v[2];Price=N(3);Upkeep=N(4);W=N(5);D=N(6);Jobs=N(7);
            Output=new[]{N(8),N(9),N(10),N(11)};Cover=v[12];Range=N(13);Dirt=N(14);Noise=N(15);
            Shore=N(16)>0;Bonus=N(17);Drain=N(18);Info=v[19];Stage=v.Length>20?N(20):0;
        }
        public static Dictionary<string,Facility> Read(string data)=>data.Trim().Split('\n').Select(l=>new Facility(l.Trim())).ToDictionary(f=>f.Key);
    }
    public sealed class Lot
    {
        public int Id,StreetId,Side,Level,Style,Residents,Staff,Age,Inventory,Vacant;
        public float S,Y,Width,Depth,Damage,Mood=65,Value=40,Pollution,WaterDepth,Progress,Profit;
        public Point P,Front;
        public string Key,District="";
        public bool Dense,Linked,Fire;
        public float Noise;
        public int FireHours,Evacuated;
        public bool OnStilts;
        public bool[] Supply={true,true,true,true};
        public Facility Service;
        public bool Built=>Level>0;
        public bool Home=>Key=="R";
        static readonly int[,] sizes={
            {6,8,10,12,14},{34,52,72,98,135},{5,7,9,11,13},{18,28,38,50,64},
            {9,12,15,18,22},{24,34,44,56,72},{10,14,18,22,26},{40,62,84,112,145}};
        public float DensityFactor=1; // Verdichtung: große Städte bauen dichter (wird in Refresh je Stunde gesetzt)
        public int Capacity=>Level==0?0:Service!=null?Service.Jobs*Level:
            (int)Round(sizes[2*Town.ZoneOf(Key)+(Dense?1:0),Level-1]*DensityFactor);
        public int StyleCount=>Key=="R"&&!Dense||Dense&&Level>=3&&(Key=="R"||Key=="O")?6:3;
        public string Model=>Service!=null?Key:Key+(Dense?"1":"0")+Level+(Style%StyleCount);
        public float Distance(Point p){
            Point d=p-P;
            float a=Max(0,Abs(d.Dot(Front))-Depth*.5f),b=Max(0,Abs(d.Dot(Front.Left))-Width*.5f);
            return MathF.Sqrt(a*a+b*b);
        }
        public bool Overlaps(Lot b){
            var delta=b.P-P;
            // Obere Schranke der beiden Umkreisradien, auch für Stadion und Flughafen.
            if(delta.Squared>.5f*(Width*Width+Depth*Depth+b.Width*b.Width+b.Depth*b.Depth))return false;
            bool Separated(Point axis)=>Abs(delta.Dot(axis))>.5f*(Abs(axis.Dot(Front))*Depth+Abs(axis.Dot(Front.Left))*Width+
                Abs(axis.Dot(b.Front))*b.Depth+Abs(axis.Dot(b.Front.Left))*b.Width)-.24f;
            return !Separated(Front)&&!Separated(Front.Left)&&!Separated(b.Front)&&!Separated(b.Front.Left);
        }
        // Strecke gegen das ausgerichtete Grundstück, einschließlich der Sicherheitszone.
        // Auch eine schräg angeschnittene Ecke zählt, unabhängig vom Abstand zur Mitte.
        public bool Crosses(Point a,Point b,float margin){
            float start=0,end=1;
            var origin=a-P;var delta=b-a;
            bool Clip(Point axis,float half){
                float d=delta.Dot(axis),x=origin.Dot(axis);
                half+=margin;
                if(Abs(d)<.00001f)return Abs(x)<half;
                float u=(-half-x)/d,v=(half-x)/d;
                start=Max(start,Min(u,v));end=Min(end,Max(u,v));
                return start<end;
            }
            return Clip(Front,Depth*.5f)&&Clip(Front.Left,Width*.5f);
        }
    }

    public sealed partial class Town
    {
        public readonly Dictionary<string,Facility> Catalog;
        public Landscape Land;
        public string Name="Marschhafen";
        public bool Sandbox;
        public int Hours=10,Next=1,Version,TerrainVersion;
        public double Money=130000;
        public int[] Tax={9,9,9,9};
        public List<Road> Roads=new List<Road>();
        public List<Lot> Lots=new List<Lot>();
        public Network Graph=new Network();
        public string Status="";
        public const string Zones="RCIO";
        // Als Zeichen suchen: Die Suche nach einem Text richtet sich nach der Landessprache und ist hundertmal langsamer.
        public static int ZoneOf(string key)=>key!=null&&key.Length==1?Zones.IndexOf(key[0]):-1;
        public Town(Dictionary<string,Facility> catalog,int seed=11,int map=0){
            Catalog=catalog;Land=new Landscape(seed,map);
        }
        public Road Link(int id)=>Graph.Link(id);
        readonly Dictionary<int,Lot> lotsById=new Dictionary<int,Lot>();
        public Lot Plot(int id){
            if(lotsById.Count!=Lots.Count){lotsById.Clear();foreach(var b in Lots)lotsById[b.Id]=b;}
            return lotsById.TryGetValue(id,out var lot)?lot:null;
        }
        public bool CanPay(int amount)=>amount>=0&&(Sandbox||Money>=amount);
        void Pay(int amount){if(!Sandbox)Money-=amount;}
        public Road Near(Point p,float range,out float s,bool access=false){
            Road best=null;s=0;
            foreach(var r in Roads){
                if(access&&!r.Lots||!r.NearBounds(p,range+1))continue; // der Meter fängt Rundungsfehler ab
                float loc=r.Closest(p,out float dist);
                if(dist<range){best=r;s=loc;range=dist;}
            }
            return best;
        }
        public Point Snap(Point p){
            if(HasInterchange&&(p-Gateway).Squared<18*18)return Gateway;
            Junction node=null;float best=13*13;
            foreach(var n in Graph.Nodes){
                float distance=(n.P-p).Squared;
                if(distance<best){node=n;best=distance;}
            }
            if(node!=null)return node.P;
            var r=Near(p,10,out float s);
            return r==null?p:r.At(s,out _,out _);
        }
        public Road Plan(Point a,Point ctrl,Point b,Street type,int replace=0){
            var road=new Road(Land,a,ctrl,b,type);
            if(road.Error!=null)return road;
            if(!Sandbox && replace==0 && NeedsEntrance && (!road.Lots||type==Street.Einbahn||!UsesGate(road))){
                road.Error=AccessError;return road;
            }
            if(!Unlocked(StageFor(type))){road.Error="Verfügbar ab "+Stages[StageFor(type)].de;return road;}
            foreach(var other in Roads){
                if(other.Id==replace)continue;
                if(!road.BoundsIntersect(other))continue;
                if(Restricted(road,other)){road.Error=RampError;return road;}
                foreach(var hit in Network.Intersections(road,other)){
                    if(road.Deck[Clamp((int)Round(hit.a/road.Step),0,road.Last)]||other.Deck[Clamp((int)Round(hit.b/other.Step),0,other.Last)]){
                        road.Error="Keine Kreuzung auf der Brücke";return road;
                    }
                    road.At(hit.a,out var h1,out var t1);other.At(hit.b,out var h2,out var t2);
                    if(Abs(h1-h2)>.65f){road.Error="Höhenunterschied an der Kreuzung";return road;}
                    if(Abs(t1.Dot(t2))>.94f && hit.a>2 && hit.a<road.Length-2){road.Error="Kreuzungswinkel zu klein";return road;}
                }
                int close=0;
                // Sehr kurze Abschnitte haben zu wenige innere Stützpunkte, um
                // doppelt gezeichnete Straßen allein über die Länge zu erkennen.
                if(((a-other.A).Squared<1.44f&&(b-other.B).Squared<1.44f||
                    (a-other.B).Squared<1.44f&&(b-other.A).Squared<1.44f)&&
                   (road.At(road.Length*.5f,out _,out _)-other.At(other.Length*.5f,out _,out _)).Length<road.Half+other.Half){
                    road.Error="Straßen überlappen";return road;
                }
                for(int i=0;i<=road.Last;i+=2){
                    if(!other.NearBounds(road.Points[i],road.Half)){close=0;continue;}
                    var s=other.Closest(road.Points[i],out var d);
                    if(s>.1f && s<other.Length-.1f && d<other.Half+road.Half-.3f){
                        other.At(s,out _,out var dir);
                        if(Abs(dir.Dot(road.Tangent(i)))>.95f && ++close>=3){road.Error="Straßen überlappen";return road;}
                    }else close=0;
                }
            }
            foreach(var l in Lots)if(l.Built&&InPath(road,l)){road.Error="Gebäude im Weg";return road;}
            bool reverse=replace>0&&Link(replace) is Road old&&old.Type==Street.Einbahn&&type==old.Type;
            if(!reverse&&!CanPay(road.Cost))road.Error="Budget reicht nicht";
            return road;
        }
        // Freie Bauflächen weichen einer neuen Straße oder Einrichtung, bebaute Grundstücke nicht.
        static bool InPath(Road road,Lot l){
            if(!road.NearBounds(l.P,l.Width+l.Depth))return false;
            for(int i=0;i<road.Points.Length;){
                float free=l.Distance(road.Points[i])-road.Half+.1f;if(free<0)return true;
                i+=1+(int)(free/(road.Step*1.01f+.001f)); // näher als das können die nächsten Punkte nicht kommen
            }
            return false;
        }
        int ReleaseLots(Predicate<Lot> match){
            int n=Lots.RemoveAll(b=>!b.Built&&match(b));
            if(n>0){lotsById.Clear();Version++;Footprints++;}
            return n;
        }
        public bool AddRoad(Road r){
            if(r==null||r.Outside||r.Error!=null||r.Id!=0||(uint)r.Type>=(uint)Road.Widths.Length||!(r.A.Squared<1e8f&&r.B.Squared<1e8f&&r.Control.Squared<1e8f)){Status=r?.Error??"Straße nicht baubar";return false;}
            var check=Plan(r.A,r.Control,r.B,r.Type);
            if(check.Error!=null||check.Cost!=r.Cost){Status=check.Error??"Plan veraltet";return false;}
            r.Adopt(check);
            ReleaseLots(b=>InPath(r,b));
            r.Id=Next++;Roads.Add(r);Pay(r.Cost);Rebuild();return true;
        }
        public Road PlanUpgrade(Road old,Street type,out string error){
            if(old==null||old.Outside||old.Type==type||Link(old.Id)!=old){
                error=old!=null&&old.Outside?"Außenanschluss geschützt":"Anderen Straßentyp wählen";return null;
            }
            var r=Plan(old.A,old.Control,old.B,type,old.Id);
            error=r.Error;
            if(error==null&&!r.Lots&&Lots.Any(l=>l.Built&&l.StreetId==old.Id))error="Gebäude brauchen eine Zufahrt";
            return r;
        }
        public bool Upgrade(Road old,Street type){
            var r=PlanUpgrade(old,type,out var error);
            if(error!=null){Status=error;return false;}
            ReleaseLots(b=>InPath(r,b)||!r.Lots&&b.StreetId==old.Id);
            r.PowerLine=old.PowerLine;r.WaterLine=old.WaterLine;r.Flow=old.Flow;
            if(old.Lots&&r.Lots)r.SpeedLimit=old.SpeedLimit;
            r.Id=old.Id;Pay(r.Cost);Roads[Roads.IndexOf(old)]=r;Rebuild();return true;
        }
        public void SetRule(Junction node,JunctionRule rule){Graph.SetRule(node,rule);RoadVersion++;Version++;}
        public void Rebuild(){
            Graph.Rebuild(Roads);RoadVersion++;Version++;
            RemapTraffic();InvalidateTransit();EstimateBudget();
        }
        public bool CanSculpt(Point p,float radius){
            return radius>=1&&radius<=160&&Max(Abs(p.X),Abs(p.Z))<=1016&&Near(p,radius+17,out _)==null && Lots.All(l=>l.Distance(p)>radius+6);
        }
        public bool Terraform(Point p,float radius,float height){
            if(!(Abs(height)<=16)||!CanSculpt(p,radius)){Status="Abstand zu Straßen und Gebäuden halten";return false;}
            if(!CanPay(320)){Status="Budget reicht nicht";return false;}
            Land.Sculpt(new Brush{At=p,Radius=radius,Height=height});TerrainVersion++;Version++;InvalidateTransit();Pay(320);return true;
        }
        public Lot Proposal(Road r,float s,int side,string key,bool dense,out string error){
            Catalog.TryGetValue(key,out var service);
            float w=service?.W??16,d=service?.D??24;
            var edge=r.At(s,out _,out var dir);
            var front=dir.Left*(-side);
            var b=new Lot{Key=key,StreetId=r.Id,S=s,Side=side,Front=front,Service=service,Dense=dense,
                P=edge-front*(r.Half+d/2+.92f),Width=w-.45f,Depth=d-.45f,Level=service==null?0:1};
            error=null;
            b.District=DistrictKeys[(int)DistrictAt(b.P)];
            if(service==null&&ZoneOf(key)<0){error="Unbekanntes Gebiet";return b;}
            int stage=service?.Stage??StageFor(key,dense);
            if(!Unlocked(stage)){error="Verfügbar ab "+Stages[stage].de;return b;}
            if(b.District=="Altstadt"&&dense&&service==null){error="In der Altstadt nur geringe Dichte";return b;}
            if(HasInterchange&&!Sandbox&&!Graph.Connected(r.Id,s))error="Hin- und Rückweg zur Autobahn nötig";
            if(r.Elevated(s)||!r.Lots)error="Keine Zufahrt auf Brücke oder Schnellstraße";
            if(s<w*.5f || s>r.Length-w*.5f)error="Zu nah am Straßenende";
            float lo=999,hi=-999;
            for(float i=-w/2;i<=w/2;i+=4)for(float j=-d/2;j<=d/2;j+=4){
                var p=b.P+front*j+front.Left*i;
                if(Max(Abs(p.X),Abs(p.Z))>1016)error="Außerhalb der Karte";
                float h=Land.Height(p);lo=Min(lo,h);hi=Max(hi,h);
            }
            b.Y=hi+.045f;
            if(lo<.35f||hi-lo>2.95f)error="Zu steil oder zu nass";
            if(service!=null && service.Shore){
                bool shore=false;
                for(int i=0;i<20;i++)if(Land.Height(b.P+new Point(MathF.Cos(i*.31416f),MathF.Sin(i*.31416f))*(48+d))<0)shore=true;
                if(!shore)error="Standort am Wasser nötig";
            }
            if(error==null)foreach(var other in Roads)if(other.NearBounds(b.P,w+d))foreach(var p in other.Points)
                if(b.Distance(p)<other.Half-.2f){error="Straße im Weg";break;}
            if(error==null && Lots.Exists(l=>(service==null||l.Built)&&b.Overlaps(l)))error="Grundstück belegt";
            if(OnTrack(b))error="Gleis im Weg";
            if(service!=null && !CanPay(service.Price))error="Budget reicht nicht";
            if(service?.Category=="gross" && Lots.Exists(l=>l.Key==key))error="Wahrzeichen bereits gebaut";
            return b;
        }
        public static int ExpansionCost(Lot b)=>b.Service==null||b.Level!=1||b.Service.Category=="gross"?0:b.Service.Price/2;
        public bool Expand(Lot b){
            int price=ExpansionCost(b);
            if(price==0||!Lots.Contains(b)){Status="Nicht erweiterbar";return false;}
            if(!CanPay(price)){Status="Budget reicht nicht";return false;}
            Pay(price);b.Level=2;Version++;return true;
        }
        public static int RepairCost(Road r)=>(int)Math.Round(r.Length*6*(1-r.Condition)/.65f);
        // Wasser- und Stromleitungen unter der Straße: neue Straßen bekommen sie automatisch,
        // bestehende lassen sich per Werkzeug nachrüsten (6 €/m je Leitung) oder wieder entfernen.
        public static int UtilityCost(Road r)=>(int)Math.Round(r.Length*6*((r.PowerLine?0:1)+(r.WaterLine?0:1)));
        public bool SetUtilities(Road r){
            if(r==null||!Roads.Contains(r)){Status="Straße wählen";return false;}
            if(r.Outside){Status="Außenanschluss geschützt";return false;}
            bool remove=r.PowerLine&&r.WaterLine;
            int price=remove?0:UtilityCost(r);
            if(price>0&&!CanPay(price)){Status="Budget reicht nicht";return false;}
            Pay(price);r.PowerLine=r.WaterLine=!remove;Version++;Refresh();
            Status=remove?"Leitungen entfernt":"Leitungen verlegt ("+price.ToString("N0")+" €)";
            return true;
        }
        // Einbahnstraße in Gegenrichtung neu verlegen (kostenlos, Zustand und Leitungen bleiben erhalten).
        public bool ReverseRoad(Road old){
            if(old==null||!Roads.Contains(old)){Status="Straße wählen";return false;}
            if(old.Outside){Status="Außenanschluss geschützt";return false;}
            if(old.Type!=Street.Einbahn){Status="Nur Einbahnstraßen lassen sich umkehren";return false;}
            var r=Plan(old.B,old.Control,old.A,old.Type,old.Id);
            if(r.Error!=null){Status=r.Error;return false;}
            r.Id=old.Id;r.PowerLine=old.PowerLine;r.WaterLine=old.WaterLine;r.Condition=old.Condition;r.Flow=old.Flow;r.SpeedLimit=old.SpeedLimit;
            foreach(var l in Lots)if(l.StreetId==old.Id){l.S=r.Length-l.S;l.Side=-l.Side;}
            Roads[Roads.IndexOf(old)]=r;Rebuild();
            Status="Richtung umgekehrt";
            return true;
        }
        public bool Repair(Road r){
            if(r==null||r.Outside||!Roads.Contains(r))return false;
            int price=RepairCost(r);
            if(price<=0||!CanPay(price)){Status=price<=0?"Straße ist in Ordnung":"Budget reicht nicht";return false;}
            Pay(price);r.Condition=1;return true;
        }
        public Lot Preview(Point p,string key,bool dense,out string error){
            var r=Near(p,62,out var s,true);
            if(r==null){error="An einer Stadtstraße platzieren";return null;}
            var edge=r.At(s,out _,out var dir);
            if(!Catalog.ContainsKey(key))s=FloorToPlot(s);
            return Proposal(r,s,(p-edge).Dot(dir.Left)>0?1:-1,key,dense,out error);
        }
        float FloorToPlot(float s)=>MathF.Floor(s/16)*16+8;
        // Revalidate the actual purchase. A preview may span several simulation hours.
        public bool Insert(Lot l){
            var road=l==null?null:Link(l.StreetId);
            if(road==null||l.Id!=0||l.Side!=1&&l.Side!=-1||!(l.S>=0&&l.S<=road.Length)||string.IsNullOrEmpty(l.Key)||
               l.Fire||l.OnStilts||l.Residents!=0||l.Staff!=0||l.Progress!=0||l.Age!=0||l.Inventory!=0||l.Profit!=0||l.Damage!=0){Status="Bauplan veraltet";return false;}
            var current=Proposal(road,l.S,l.Side,l.Key,l.Dense,out string error);
            if(error!=null){Status=error;return false;}
            if(!((l.P-current.P).Squared<=.001f)||l.Service!=current.Service||l.Level!=current.Level||
               l.Width!=current.Width||l.Depth!=current.Depth){Status="Bauplan veraltet";return false;}
            l.P=current.P;l.Front=current.Front;l.District=current.District;l.Y=current.Y;
            l.Mood=current.Mood;l.Value=current.Value;l.Supply=current.Supply;l.DensityFactor=1;
            InsertPrepared(l);return true;
        }
        void InsertPrepared(Lot l){
            if(l.Service!=null)ReleaseLots(l.Overlaps);
            l.Id=Next++;l.Style=(int)(Landscape.Hash(l.Id,4,Land.Seed)*999);
            Lots.Add(l);lotsById[l.Id]=l;Pay(l.Service?.Price??0);Version++;Footprints++;
            if(l.Service?.Drain>0)Flood.Invalidate();
        }
        // Welche Grundstücke der Pinsel neu ausweisen würde. Vorschau und Bau nutzen dieselbe Rechnung.
        public List<Lot> Zoning(Point p,string key,bool dense,float radius){
            var plan=new List<Lot>();
            if(ZoneOf(key)<0||!Unlocked(StageFor(key,dense)))return plan;
            // Bereits ausgewiesenes Bauland bleibt an Ort und Stelle. Die
            // Vorschau zeigt auch diese Umwidmungen und lässt fertige Häuser aus.
            foreach(var l in Lots)if(!l.Built&&(l.P-p).Squared<=radius*radius&&
                (l.Key!=key||l.Dense!=dense)&&(!dense||l.District!="Altstadt")&&
                (!HasInterchange||Sandbox||Graph.Connected(l.StreetId,l.S)))plan.Add(l);
            foreach(var r in Roads)if(r.Lots&&r.NearBounds(p,radius+32))for(float s=8;s<r.Length;s+=16){
                Point at=r.At(s,out _,out var dir);
                if((at-p).Length>radius+28)continue;
                for(int side=-1;side<=1;side+=2){
                    if((at+dir.Left*(side*(r.Half+13))-p).Length>radius)continue;
                    var b=Proposal(r,s,side,key,dense,out var error);
                    if(error==null&&!plan.Exists(b.Overlaps))plan.Add(b);
                }
            }
            return plan;
        }
        public int Zone(Point p,string key,bool dense,float radius){
            int n=0;
            if(key==""||key==null){
                n=ReleaseLots(b=>(b.P-p).Squared<=radius*radius);
                Status=n==0?"Hier gibt es keine freien Bauflächen":n+" Grundstücke freigegeben";
                return n;
            }
            if(ZoneOf(key)<0||!Unlocked(StageFor(key,dense))){Status="Gebiet noch gesperrt";return 0;}
            foreach(var b in Zoning(p,key,dense,radius)){
                if(b.Id==0)InsertPrepared(b);
                else{b.Key=key;b.Dense=dense;b.Progress=0;Version++;}
                n++;
            }
            Status=n>0?n+" Grundstücke ausgewiesen":"Keine freien Bauflächen im Pinsel";
            return n;
        }
        public bool Remove(Point p){
            var b=Lots.Find(l=>l.Distance(p)<1.5f);
            if(b!=null){
                Lots.Remove(b);lotsById.Remove(b.Id);Footprints++;
                serviceDistances.Remove(b.Id);
                foreach(var line in Lines.Where(l=>l.Stops.Contains(b.Id)).ToList())DeleteLine(line);
                Cars.RemoveAll(c=>c.Target==b.Id);
                Pay(-(b.Service?.Price??0)/4);Flood.Invalidate();
                People.RemoveAll(a=>a.Home==b.Id);
                foreach(var a in People)if(a.Work==b.Id){a.Work=0;a.Income=0;}
                if(b.Home){var owners=new HashSet<int>(People.Select(p=>p.Id));Cars.RemoveAll(c=>c.Owner!=0&&!owners.Contains(c.Owner));}
                Version++;return true;
            }
            var r=Near(p,13,out _);
            if(r==null||r.Outside){Status="Kein abreißbares Objekt";return false;}
            if(Lots.Any(l=>l.Built&&l.StreetId==r.Id)){Status="Erst die angrenzenden Gebäude abreißen";return false;}
            ReleaseLots(l=>l.StreetId==r.Id);
            Roads.Remove(r);Pay(-r.Cost/5);Rebuild();return true;
        }
    }
}
