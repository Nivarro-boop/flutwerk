using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    // Rechtes Fenster: das angeklickte Gebäude, die Straße oder die Kreuzung.
    public sealed partial class Player
    {
        int selected,roadSelection;
        Junction nodeSelection;
        void Select(Lot b){if(b!=null)Reveal(right);selected=b?.Id??0;roadSelection=0;nodeSelection=null;right.Clear();DrawInspector();}
        void SelectRoad(Road r){if(r!=null)Reveal(right);selected=0;roadSelection=r?.Id??0;nodeSelection=null;right.Clear();DrawInspector();}
        void SelectNode(Junction n){if(n!=null)Reveal(right);selected=roadSelection=0;nodeSelection=n;right.Clear();DrawInspector();}
        void DrawInspector(){
            var old=right.Q<ScrollView>("scroll");var offset=old!=null?old.scrollOffset:Vector2.zero;
            var b=City.Plot(selected);var r=City.Link(roadSelection);if(nodeSelection!=null&&!City.Graph.Nodes.Contains(nodeSelection))nodeSelection=null;
            right.Clear();bool on=b!=null||r!=null||nodeSelection!=null;Show(right,on);if(!on)return;
            nextAdvice=0;
            void Close()=>Select(null);
            if(b!=null){Header(right,b.Service!=null?GroupIcon(GroupOf(b.Service)):b.Key,BuildingName(b.Key),Close);LotDetails(Content(right),b);}
            else if(r!=null){Header(right,"road",r.Name,Close);RoadDetails(Content(right),r);}
            else{Header(right,"junction",L("Kreuzung","Junction"),Close);NodeDetails(Content(right),nodeSelection);}
            var scroll=right.Q<ScrollView>("scroll");if(offset!=Vector2.zero)scroll.schedule.Execute(()=>scroll.scrollOffset=offset);
        }
        void LotDetails(VisualElement box,Lot b){
            var street=City.Link(b.StreetId);
            Text(box,street.Name+" "+(b.Id%200+1)+(b.District!=""?"  ·  "+DistrictName(City.DistrictAt(b.P)):""),"note").style.marginTop=0;
            if(b.District!=""){
                var name=City.QuarterAt(b.P);
                Btn(box,name==""?L("Viertel benennen","Name district"):name,()=>NameQuarter(Town.BlockAt(b.P)),"","","district");
            }
            if(b.Evacuated>0)Line(box,"people",b.Home?L("Evakuiert","Evacuated"):L("Aufgenommen","Sheltered"),Number(b.Evacuated),"good");
            var problem=Problem(b);
            if(problem!=null){var warn=Box(box,"row card");Sign(warn,problem,24);Text(warn,ProblemName(problem),"semi bad").style.marginLeft=9;}
            if(!b.Built){
                Section(box,L("Baufläche","Building plot"));Line(box,b.Dense?"high":"low",L("Bebauung","Density"),b.Dense?L("dicht","dense"):L("locker","low"));
                Line(box,"upgrade",L("Baufortschritt","Construction"),RoundToInt(b.Progress*100)+" %");Bar(box,b.Progress,Accent);
                var stop=City.Blocked(b);
                string why=stop switch{Town.GrowthBlock.Track=>L("Gleis im Weg.","Track in the way."),Town.GrowthBlock.Road=>L("Wartet auf einen Straßenanschluss ans Festland.","Waiting for a road connection to the mainland."),Town.GrowthBlock.Flood=>L("Das Grundstück steht unter Wasser.","The plot is flooded."),
                    Town.GrowthBlock.Power=>L("Wartet auf mehr Strom.","Waiting for more electricity."),Town.GrowthBlock.Water=>L("Wartet auf mehr Trinkwasser.","Waiting for more drinking water."),
                    Town.GrowthBlock.Sewage=>L("Klärteich oder Kläranlage ans Netz anschließen.","Connect sewage treatment to this grid."),Town.GrowthBlock.Demand=>L("Zurzeit gibt es keine Nachfrage.","There is no demand right now."),Town.GrowthBlock.Funds=>L("Für die Stelzen fehlt Geld.","No funds for the stilts."),_=>L("Wird gebaut.","Under construction.")};
                Text(box,why,"text "+(stop==Town.GrowthBlock.None?"good":"warn"));Actions(box,b);return;
            }
            if(b.Service==null){
                Line(box,"money",L("Immobilienpreis","Property price"),Euros(City.PricePerMetre(b))+" / m²");
                var stars=Box(box,"row");Text(stars,L("Gebäudestufe","Building level"),"small muted").style.width=110;
                for(int i=1;i<=5;i++){var s=Box(stars);s.style.width=26;s.style.height=8;s.style.marginRight=3;s.style.backgroundColor=i<=b.Level?ModelLibrary.ColorOf(Warn):new Color(1,1,1,.13f);}
            }else Text(box,FacilityText(b.Service).info.TrimEnd('.')+".","text");
            Line(box,b.Home?"people":"work",b.Home?L("Bewohner","Residents"):L("Beschäftigte","Employees"),(b.Home?b.Residents:b.Staff)+" / "+b.Capacity);
            if(b.Service!=null){
                var f=b.Service;
                if(Town.ShelterBeds(b.Key)>0)Line(box,"people",L("Schutzplätze","Shelter beds"),Number(Town.ShelterBeds(b.Key)));
                if(Town.Appeal(b.Key)>0)Line(box,"progress",L("Attraktivität","Visitor appeal"),Number(Town.Appeal(b.Key)));
                if(b.Key=="bahnhof"||b.Key=="metro")Btn(box,L("Linien öffnen","Transit lines"),()=>Panel("lines",true),"primary","","lines");
                for(int i=0;i<4;i++)if(f.Output[i]>0)Line(box,utilityIcons[i],L("Leistung ","Output ")+UtilityName(i),Number(City.Output(b,i))+" / "+Number(f.Output[i]*(b.Level==2?1.65f:1)));
                if(f.Range>0)Line(box,"road",L("Reichweite","Range"),Number(City.ServiceRange(f,b.Level))+" m");
                Line(box,"money",L("Unterhalt pro Tag","Upkeep per day"),Euros(f.Upkeep*(b.Level==2?1.5f:1)*City.Fund(f)));
            }else if(!b.Home){
                Line(box,"I",L("Warenlager","Inventory"),Number(b.Inventory));
                if(b.Key!="O")Line(box,"money",L("Betriebsergebnis","Operating result"),Euros(b.Profit),b.Profit<0?"bad":"good");
            }
            Line(box,"value",L("Bodenwert","Land value"),RoundToInt(b.Value)+" / 100");
            if(b.Pollution>1)Line(box,"smoke",L("Luftverschmutzung","Air pollution"),RoundToInt(b.Pollution).ToString(),b.Pollution>35?"bad":b.Pollution>10?"warn":"");
            Line(box,"noise",L("Lärm","Noise"),RoundToInt(b.Noise).ToString(),b.Noise>30?"warn":"");
            if(b.Damage>1)Line(box,"remove",L("Schäden","Damage"),RoundToInt(b.Damage)+" %","bad");
            var supply=Box(box,"row");supply.style.marginTop=4;
            for(int i=0;i<4;i++){int n=i;var s=Box(supply,"grow");s.style.alignItems=Align.Center;s.style.paddingTop=s.style.paddingBottom=5;s.style.marginRight=2;
                s.style.backgroundColor=b.Supply[i]?new Color(.42f,.81f,.45f,.16f):new Color(.94f,.4f,.36f,.42f);Sign(s,utilityIcons[i],20);Tip(s,()=>UtilityName(n)+": "+(b.Supply[n]?L("versorgt","supplied"):L("fehlt","missing")));}
            if(b.Service==null){
                Section(box,b.Home?L("Zufriedenheit","Happiness"):L("Standortqualität","Business climate"));
                Line(box,b.Mood>=60?"happy":b.Mood>=42?"neutral":"sad",L("Gesamt","Total"),RoundToInt(b.Mood)+" %",b.Mood>=60?"good":b.Mood>=42?"warn":"bad");Bar(box,b.Mood/100,b.Mood>=60?Good:b.Mood>=42?Warn:Bad);
                foreach(var f in City.MoodFactors(b).Take(4))Line(box,"",english?f.English:f.Name,(f.Value>0?"+":"")+RoundToInt(f.Value),f.Value>=0?"good":"bad");
            }
            if(b.Home&&b.Residents>0){
                Section(box,L("Bewohner","Residents"));
                foreach(var person in City.People.Where(a=>a.Home==b.Id).Take(4)){
                    var job=City.Plot(person.Work);
                    var place=job==null?(person.Age<18?L("geht zur Schule","at school"):person.Age>=67?L("im Ruhestand","retired"):L("sucht Arbeit","looking for work")):BuildingName(job.Key);
                    var p=Btn(box,person.Name+", "+person.Age+"  ·  "+place,()=>{var to=job??b;Focus(to.P,110);Select(to);},"",L("Gesundheit ","Health ")+RoundToInt(person.Health)+" %"+(job!=null?L("\nKlick: zum Arbeitsplatz","\nClick: go to workplace"):""));
                    p.style.unityTextAlign=TextAnchor.MiddleLeft;p.style.fontSize=14;
                }
            }
            int price=Town.ExpansionCost(b);
            if(price>0)Btn(box,L("Erweitern für ","Expand for ")+Euros(price),()=>{var before=City.Snapshot();if(City.Expand(b)){Remember(before);City.Refresh();City.EstimateBudget();DrawInspector();}else Warning(City.Status);},"primary",L("65 % mehr Leistung, 40 % mehr Reichweite, doppelt so viele Stellen, 50 % mehr Unterhalt","65% more output, 40% more range, twice the jobs, 50% more upkeep"),"upgrade").SetEnabled(City.CanPay(price));
            Actions(box,b);
        }
        void Actions(VisualElement box,Lot b){
            var acts=Box(box,"row");acts.style.marginTop=8;
            Btn(acts,L("Nahansicht","Close view"),()=>{Focus(b.P,b.Built?Max(46,view.Library[view.ModelOf(b)].bounds.max.y*1.7f):46);destPitch=22;},"grow","","view");
            Btn(acts,L("Abreißen","Demolish"),()=>{Execute(()=>City.Remove(b.P));Select(null);},"danger grow","","remove");
        }
        void RoadDetails(VisualElement box,Road r){
            Text(box,StreetName(r.Type)+"  ·  "+Number(r.Length)+" m"+(r.Outside?L("  ·  Außenanschluss","  ·  outside connection"):""),"note").style.marginTop=0;
            float load=Clamp01(r.Flow/(r.Half*2.4f));
            Line(box,"car",L("Auslastung","Load"),RoundToInt(load*100)+" %",load>.7f?"bad":load>.4f?"warn":"good");Bar(box,load,load>.7f?Bad:load>.4f?Warn:Good);
            Line(box,"remove",L("Zustand","Condition"),RoundToInt(r.Condition*100)+" %",r.Condition<.6f?"bad":r.Condition<.8f?"warn":"good");Bar(box,r.Condition,r.Condition<.6f?Bad:r.Condition<.8f?Warn:Good);
            if(r.BridgeLength>0)Line(box,"tide",L("Brücke","Bridge"),Number(r.BridgeLength)+" m");
            if(!r.Outside&&r.Type!=Street.Radweg)Stepper(box,"arrow",L("Tempolimit","Speed limit"),RoundToInt(r.Speed*3.6f/10)*10,10,10,110,v=>v+" km/h",v=>r.SpeedLimit=v);
            int cost=Town.RepairCost(r);
            if(!r.Outside&&r.Condition<.97f)Btn(box,L("Sanieren für ","Resurface for ")+Euros(cost),()=>{if(!City.Repair(r))Warning(City.Status);nextHud=0;DrawInspector();},"primary").SetEnabled(City.CanPay(cost));
            if(!r.Outside)Btn(box,L("Straßentyp ändern","Change road type"),()=>{OpenTool("road");roadMode=2;DrawTray();},"","","upgrade");
        }
        void NodeDetails(VisualElement box,Junction n){
            Text(box,n.Arms+L(" Zufahrten"," approaches"),"note").style.marginTop=0;
            if(n.Streets.All(id=>City.Link(id).Outside)){
                Text(box,L("Die Anschlussstelle wird überregional verwaltet.","This interchange is managed regionally."),"note");return;
            }
            var names=new[]{(JunctionRule.Automatic,L("Automatisch","Automatic"),L("Ampel ab vier Zufahrten, sonst Vorfahrt","Signals from four approaches, otherwise right of way")),(JunctionRule.Signals,L("Ampel","Traffic lights"),L("Feste Grünphasen für beide Richtungen","Fixed green phases for both directions")),
                (JunctionRule.Roundabout,L("Kreisverkehr","Roundabout"),L("Vorfahrt im Ring, langsame Einfahrt","Yield to circulating traffic")),(JunctionRule.Priority,L("Vorfahrt","Priority"),L("Die breitere Straße hat freie Fahrt","The wider road has right of way"))};
            foreach(var (rule,name,help) in names){Btn(box,name,()=>{City.SetRule(n,rule);DrawInspector();},n.Rule==rule?"on":"",help);}
            if(n.Signals){
                Section(box,L("Grünphasen","Green duration"));
                Stepper(box,"",L("Ost / West","East / West"),n.EastGreen,1,5,30,v=>v+" s",v=>City.Graph.SetTiming(n,v,n.NorthGreen));
                Stepper(box,"",L("Nord / Süd","North / South"),n.NorthGreen,1,5,30,v=>v+" s",v=>City.Graph.SetTiming(n,n.EastGreen,v));
            }
        }
    }
}
