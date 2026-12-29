using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    // Linke Fenster: Infoansichten, Fortschritt, Wirtschaft, Statistik, Linien, Verordnungen, Gezeiten, Berater.
    public sealed partial class Player
    {
        int moneyTab,statTab;
        VisualElement body;
        void Panel(string key)=>Panel(key,false);
        void Panel(string key,bool open){
            panel=panel==key&&!open?"":key;
            if(panel!="views"&&panel!=""&&overlayId>0&&panel!="lines")SetLayer(0);
            left.Clear();DrawPanel();if(panel!="")Reveal(left,-1);
        }
        void DrawPanel(){
            nextPanel=Time.unscaledTimeAsDouble+2;
            foreach(var b in panelButtons)b.Value.EnableInClassList("on",b.Key==panel);
            var old=left.Q<ScrollView>("scroll");var offset=old!=null?old.scrollOffset:Vector2.zero;
            left.Clear();Show(left,panel!="");if(panel=="")return;
            void Close()=>Panel(panel);
            switch(panel){
                case "life":
                    Header(left,"people",L("Stadtleben","City life"),Close);
                    Tabs(left,cityTab,i=>{cityTab=i;left.Clear();DrawPanel();},L("Markt","Market"),L("Viertel","Districts"),L("Schutz","Safety"));
                    body=Content(left);CityLifePanel();break;
                case "map":
                    Header(left,"district",L("Stadtkarte","City map"),Close);
                    body=Content(left);DrawCityMap();break;
                case "help":
                    Header(left,"cursor",L("Steuerung","Controls"),Close);body=Content(left);
                    void KeyRow(string de,string en,string keys)=>Line(body,"",L(de,en),keys,"shortcut");
                    Section(body,L("Kamera","Camera"));
                    KeyRow("Stadtkarte","City map","M");
                    KeyRow("Mitfahren / Aussteigen","Ride / Leave","V");
                    KeyRow("Kamera / Fahrzeug wechseln","Switch view / vehicle","C / Tab");
                    Btn(body,L("Mitfahren","Follow vehicle"),()=>{BeginRide();},"primary","","car");
                    KeyRow("Gebäudesuche","Find buildings",L("Strg + F","Ctrl + F"));
                    KeyRow("Bewegen","Move","W A S D");
                    KeyRow("Schneller bewegen","Move faster","Shift + W A S D");
                    KeyRow("Drehen","Rotate","Q / E");
                    KeyRow("Zoomen","Zoom",L("Mausrad","Wheel"));
                    KeyRow("Blickwinkel","Orbit",L("Rechts ziehen","Right drag"));
                    Btn(body,L("Stadt zentrieren","Centre city"),()=>{ClearPlan();FrameCity();},"primary","","view");
                    Section(body,L("Bauen","Construction"));
                    KeyRow("Straßen / Bauland / Abriss","Roads / Zones / Demolish","R / B / X");
                    KeyRow("Abbrechen","Cancel",L("Rechtsklick","Right click"));
                    KeyRow("Linie anlegen","Create line","Enter");
                    KeyRow("Rückgängig","Undo",L("Strg + Z","Ctrl + Z"));
                    Section(body,L("Spiel","Game"));
                    KeyRow("Pause / Weiter","Pause / Resume",L("Leertaste","Space"));
                    KeyRow("Tempo","Speed","1 / 2 / 3");
                    KeyRow("Schnellspeichern / Laden","Quick save / Load","F5 / F9");
                    KeyRow("Fotomodus / Aufnahme","Photo mode / Capture","F10 / F12");
                    KeyRow("Hilfe öffnen / schließen","Toggle help","F1");
                    break;
                case "views":Header(left,"view",L("Infoansichten","Info views"),Close);body=Content(left);DrawViews();break;
                case "progress":Header(left,"progress",L("Fortschritt","Progress"),Close);body=Content(left);DrawProgress();break;
                case "money":
                    Header(left,"money",L("Wirtschaft","Economy"),Close);
                    Tabs(left,moneyTab,i=>{moneyTab=i;left.Clear();DrawPanel();},L("Haushalt","Budget"),L("Steuern","Taxes"),L("Etats","Funding"),L("Kredite","Loans"),L("Verlauf","History"));
                    body=Content(left);DrawMoney();break;
                case "stats":
                    Header(left,"stats",L("Statistik","Statistics"),Close);
                    Tabs(left,statTab,i=>{statTab=i;left.Clear();DrawPanel();},L("Verlauf","History"),L("Versorgung","Utilities"),L("Menschen","People"));
                    body=Content(left);DrawStats();break;
                case "lines":Header(left,"lines",L("Nahverkehr","Transit"),Close);body=Content(left);DrawLines();break;
                case "policy":Header(left,"policy",L("Verordnungen","Policies"),Close);body=Content(left);DrawPolicies();break;
                case "tide":Header(left,"tide",L("Gezeiten und Wetter","Tides and weather"),Close);body=Content(left);DrawTide();break;
                case "advice":
                    Header(left,"advice",L("Berater","Advisor"),Close);body=Content(left);
                    var all=City.Diagnose();if(all.Count==0)Text(body,L("Keine offenen Probleme. Die Stadt läuft rund.","No open issues. The city runs smoothly."),"text");
                    foreach(var a in all)AdviceCard(body,a);break;
            }
            var scroll=left.Q<ScrollView>("scroll");
            if(offset!=Vector2.zero&&scroll!=null)scroll.schedule.Execute(()=>scroll.scrollOffset=offset);
        }

        // ── Infoansichten ────────────────────────────────────────────────
        static readonly (string icon,string de,string en,string lowDe,string lowEn,string highDe,string highEn)[] layers={
            ("cursor","Normale Ansicht","Normal view","","","",""),
            ("happy","Zufriedenheit","Happiness","unzufrieden","unhappy","zufrieden","happy"),
            ("energie","Strom","Electricity","ohne Strom","no power","versorgt","supplied"),
            ("wasser","Trinkwasser","Drinking water","ohne Wasser","no water","versorgt","supplied"),
            ("sewage","Abwasser und Müll","Sewage and garbage","staut sich","backing up","entsorgt","handled"),
            ("value","Bodenwert","Land value","niedrig","low","hoch","high"),
            ("smoke","Luftqualität","Air quality","schmutzig","polluted","sauber","clean"),
            ("noise","Lärm","Noise","laut","loud","ruhig","quiet"),
            ("car","Verkehr","Traffic","überlastet","congested","frei","free"),
            ("bildung","Bildung","Education","nicht erreicht","not covered","gut versorgt","well covered"),
            ("gesundheit","Gesundheit","Healthcare","nicht erreicht","not covered","gut versorgt","well covered"),
            ("fire","Brandschutz","Fire safety","nicht erreicht","not covered","gut versorgt","well covered"),
            ("sicherheit","Polizei","Police","nicht erreicht","not covered","gut versorgt","well covered"),
            ("parks","Freizeit","Leisure","nicht erreicht","not covered","gut versorgt","well covered"),
            ("flood","Hochwasserrisiko","Flood risk","gefährdet","at risk","sicher","safe"),
            ("district","Bezirke","Districts","","","","")};
        void SetLayer(int n){autoLayer=0;view.Layer=overlayId=n;if(panel=="views")DrawPanel();}
        void DrawViews(){
            int active=view.Layer;
            var grid=Box(body,"viewgrid");
            for(int i=0;i<layers.Length;i++){int n=i;
                var b=Btn(grid,"",()=>SetLayer(active==n?0:n));Sign(b,layers[i].icon,22);Text(b,L(layers[i].de,layers[i].en));b.EnableInClassList("on",active==i);
            }
            if(active==0){Text(body,L("Eine Ansicht färbt die Stadt nach dem gewählten Wert ein. Blaue Gebäude liefern die Leistung.","A view colours the city by the chosen value. Blue buildings provide the service."),"note");return;}
            var layer=layers[active];
            if(layer.lowDe!=""){
                var bar=Box(body,"legend");
                for(int i=0;i<24;i++){var c=Box(bar,"grow");c.style.backgroundColor=CityRenderer.Ramp(i/23f);}
                var ends=Box(body,"row between");Text(ends,L(layer.lowDe,layer.lowEn),"small muted");Text(ends,L(layer.highDe,layer.highEn),"small muted");
                var built=City.Lots.Where(b=>b.Built).Select(b=>view.Score(City,b,active)).Where(v=>v>=0).ToList();
                if(built.Count>0&&active!=8){
                    float share=built.Count(v=>v>=.5f)*100f/built.Count;
                    Line(body,layer.icon,L("Gebäude im grünen Bereich","Buildings in the green"),RoundToInt(share)+" %",share>=70?"good":share>=40?"warn":"bad");
                }
            }
            if(active>=2&&active<=4)foreach(int k in active==2?new[]{0}:active==3?new[]{1}:new[]{2,3})Utility(k);
            if(active==8){
                Line(body,"car",L("Fahrzeuge unterwegs","Vehicles on the road"),Number(City.Cars.Count));
                Line(body,"road",L("Fahrzeuge im Stau","Vehicles stuck in traffic"),RoundToInt(City.Delay*100)+" %",City.Delay>.32f?"bad":City.Delay>.18f?"warn":"good");
                Section(body,L("Am stärksten belastet","Busiest streets"));
                foreach(var r in City.Roads.OrderByDescending(r=>r.Flow/r.Half).Take(5)){
                    var b=Btn(body,r.Name+"  ·  "+StreetName(r.Type),()=>{var p=r.At(r.Length/2,out _,out _);Focus(p,220);SelectRoad(r);});b.style.unityTextAlign=TextAnchor.MiddleLeft;
                }
            }
            if(active==14)Line(body,"tide",L("Höchster Pegel in 24 Stunden","Peak level within 24 hours"),City.PeakIn(24).ToString("0.0",Culture)+" m",City.PeakIn(24)>2.1f?"bad":"good");
            if(active==15){
                for(int i=1;i<5;i++){var row=Box(body,"line");var name=Box(row,"caption",false);var dot=Box(name);dot.style.width=dot.style.height=16;dot.style.backgroundColor=ModelLibrary.ColorOf(CityRenderer.DistrictColors[i]);Text(name,DistrictName((District)i));Tip(row,()=>"");}
                Btn(body,L("Bezirke malen","Paint districts"),()=>OpenTool("district"),"","","district");
            }
        }
        static readonly string[] utilityIcons={"energie","wasser","sewage","muell"};
        string UtilityName(int i)=>(english?new[]{"Electricity","Drinking water","Sewage","Garbage"}:new[]{"Strom","Trinkwasser","Abwasser","Müll"})[i];
        void Utility(int i){
            float need=City.Utilities.Need[i],have=City.Utilities.Capacity[i];
            string tone=need>have?"bad":need>have*.88f?"warn":"good";
            Line(body,utilityIcons[i],UtilityName(i),Number(need)+" / "+Number(have),tone);
            Bar(body,need/Max(1,have),tone=="bad"?Bad:tone=="warn"?Warn:Good);
        }

        // ── Fortschritt ──────────────────────────────────────────────────
        string MeasureName(Measure m)=>(english?
            new[]{"Residents","People in work","Parks","Daily surplus","Metres of dike","Transit riders per day","Education level","Goods exported per day","Storm surges survived","Happiness","Landmarks","Homes with clean air (%)"}:
            new[]{"Einwohner","Beschäftigte","Parks und Plätze","Überschuss pro Tag","Meter Deich","Fahrgäste pro Tag","Bildungsniveau","Exportierte Waren pro Tag","Überstandene Sturmfluten","Zufriedenheit","Wahrzeichen","Wohnhäuser mit sauberer Luft (%)"})[(int)m];
        void Goal(Objective o,string title){
            int have=City.MeasureValue(o.Measure);var card=Box(body,"card");
            var top=Box(card,"row between");Text(top,title,"semi");if(o.Reward>0)Text(top,"+"+Euros(o.Reward),"good small semi");
            var mid=Box(card,"row between");if(title!=MeasureName(o.Measure))Text(mid,MeasureName(o.Measure),"small muted");else Text(mid,"","small");Text(mid,Number(have)+" / "+Number(o.Goal),"small");
            Bar(card,have/(float)o.Goal,have>=o.Goal?Good:Accent);
        }
        void DrawProgress(){
            int now=City.Milestone;var row=Box(body,"row");Text(row,(now+1).ToString(),"stage");
            var col=Box(row,"grow");Text(col,StageName(now),"head").style.fontSize=22;
            if(now+1<Town.Stages.Length){
                var next=Town.Stages[now+1];
                Text(col,L("Nächste Stufe: ","Next stage: ")+StageName(now+1),"small muted");
                float from=Town.Stages[now].residents;Bar(body,(City.People.Count-from)/(next.residents-from),Warn);
                var r=Box(body,"row between");Text(r,Number(City.People.Count)+" / "+Number(next.residents)+L(" Einwohner"," residents"),"small muted");Text(r,"+"+Euros(next.reward),"good small semi");
                if(City.Progression&&!City.Sandbox){Section(body,L("Wird dann freigeschaltet","Unlocks next"));Unlocks(Box(body,"row wrap"),now+1,160);}
            }else Text(col,L("Höchste Stufe erreicht","Highest stage reached"),"small muted");
            var mission=City.Mission;
            if(mission!=null){
                Section(body,L("Szenario: ","Scenario: ")+L(mission.Name,mission.English));
                Line(body,"tide",L("Verbleibende Tage","Days left"),Number(Max(0,mission.Days-City.Day+1)),mission.Days-City.Day<8?"bad":"");
                foreach(var g in mission.Goals)Goal(g,MeasureName(g.Measure));
            }
            if(!City.Sandbox){
                Section(body,L("Aufträge","Contracts"));int open=0;
                foreach(int i in City.ActiveContracts()){open++;Goal(Town.Contracts[i],L(Town.Contracts[i].Name,Town.Contracts[i].English));}
                if(open==0)Text(body,L("Alle Aufträge erfüllt.","All contracts fulfilled."),"text");
            }
            Section(body,L("Meilensteine","Milestones"));
            foreach(var m in Town.Milestones)Goal(new Objective(Measure.Population,m.pop,m.reward,m.de,m.en),L(m.de,m.en));
        }
        // Zeigt, was eine Stufe freischaltet, mit Vorschaubild
        void Unlocks(VisualElement parent,int stage,float width){
            void Item(string title,string model,string icon){
                var e=Box(parent,"unlock");e.style.width=width;var p=Box(e,"picture");if(width<200)p.style.width=54;
                if(model!=null)Picture(p,model,icon);else Sign(p,icon,34);Text(e,title);
            }
            foreach(Street s in Enum.GetValues(typeof(Street)))if(Town.StageFor(s)==stage)Item(StreetName(s),null,"road");
            foreach(char z in Town.Zones)foreach(bool dense in new[]{false,true})if(Town.StageFor(z.ToString(),dense)==stage)
                Item(BuildingName(z.ToString())+(dense?L(", dicht",", dense"):""),ZonePicture(z.ToString(),dense),z.ToString());
            foreach(TransitMode m in Enum.GetValues(typeof(TransitMode)))if(Town.LineStage(m)==stage)Item(ModeName(m)+L("linien"," lines"),null,ModeIcon(m));
            foreach(var f in catalog.Values)if(f.Stage==stage)Item(BuildingName(f.Key),f.Key,GroupIcon(GroupOf(f)));
        }

        // ── Wirtschaft ───────────────────────────────────────────────────
        void DrawMoney(){
            City.EstimateBudget();
            if(moneyTab==4){MoneyHistory();return;}
            if(moneyTab==0){
                Section(body,L("Einnahmen pro Tag","Income per day"));
                double top=Math.Max(1,Math.Max(City.Income,City.Expenses));
                void Item(string icon,string name,double v,string color){if(Math.Round(v)==0)return;Line(body,icon,name,Euros(v));Bar(body,(float)(v/top),color);}
                for(int i=0;i<4;i++)Item(Town.Zones[i].ToString(),L("Steuern ","Taxes ")+BuildingName(Town.Zones[i].ToString()),City.Taxes[i],zoneColors[i]);
                Item("people",L("Tourismus","Tourism"),City.VisitorRevenue,Good);
                Item("ferry",L("Exporte","Exports"),City.TradeRevenue,Good);Item("verkehr",L("Fahrkarten","Tickets"),City.TicketRevenue,Good);
                Line(body,"",L("Summe","Total"),Euros(City.Income),"good").parent.AddToClassList("sum");
                Section(body,L("Ausgaben pro Tag","Expenses per day"));
                var names=english?new[]{"Power","Water and garbage","Public services","Parks","Roads and transit","Landmarks"}:new[]{"Energie","Wasser und Müll","Öffentliche Dienste","Parks","Straßen und Nahverkehr","Wahrzeichen"};
                var icons=new[]{"energie","wasser","gesundheit","parks","road","gross"};
                for(int i=0;i<6;i++)Item(icons[i],names[i],City.Costs[i],Bad);
                Item("policy",L("Verwaltung","Administration"),City.Administration,Bad);Item("C",L("Importe","Imports"),City.ImportCost,Bad);Item("money",L("Kreditraten","Loan payments"),City.Repayment,Bad);
                Line(body,"",L("Summe","Total"),Euros(City.Expenses),"bad").parent.AddToClassList("sum");
                Line(body,"money",L("Saldo pro Tag","Daily balance"),Signed(City.Balance),City.Balance>=0?"good":"bad").parent.AddToClassList("sum");
            }else if(moneyTab==1){
                Text(body,L("Hohe Steuern bringen Geld, senken aber Stimmung und Nachfrage. Neutral sind 9 %.","High taxes raise money but lower mood and demand. 9% is neutral."),"note");
                for(int j=0;j<4;j++){int i=j;var key=Town.Zones[i].ToString();
                    Stepper(body,key,BuildingName(key),City.Tax[i],1,0,25,v=>v+" %",v=>City.Tax[i]=v);
                    var r=Box(body,"row between");r.style.marginBottom=9;Text(r,L("Ertrag ","Revenue ")+Euros(City.Taxes[i])+L(" pro Tag"," per day"),"small muted");Text(r,L("Nachfrage ","Demand ")+RoundToInt(City.Demand[i])+" %","small muted");
                }
            }else if(moneyTab==2){
                Text(body,L("Der Etat bestimmt Leistung und Reichweite der Einrichtungen und ebenso ihre Kosten.","Funding sets the output and reach of facilities, and their cost."),"note");
                var names=english?new[]{"Power","Water and garbage","Public services","Parks","Roads and transit"}:new[]{"Energie","Wasser und Müll","Öffentliche Dienste","Parks","Straßen und Nahverkehr"};
                var icons=new[]{"energie","wasser","gesundheit","parks","road"};
                for(int j=0;j<5;j++){int i=j;
                    Stepper(body,icons[i],names[i],City.Funding[i],10,50,150,v=>v+" %",v=>City.Funding[i]=v);
                    Text(body,Euros(City.Costs[i])+L(" pro Tag"," per day"),"small muted").style.marginBottom=9;
                }
            }else{
                if(City.Sandbox){Text(body,L("Mit unbegrenztem Geld gibt es keine Kredite.","No loans with unlimited funds."),"text");return;}
                Section(body,L("Laufende Kredite","Active loans"));
                if(City.Credits.Count==0)Text(body,L("Keine Schulden.","No debt."),"note");
                foreach(var item in City.Credits.ToList()){var c=item;var card=Box(body,"card");
                    var r=Box(card,"row between");Text(r,Euros(c.Principal),"semi");Text(r,L("Rate ","Payment ")+Euros(c.Daily)+L(" / Tag"," / day"),"small muted");
                    Bar(card,(float)(1-c.Remaining/(c.Principal*1.12)),Good);
                    Btn(card,L("Rest tilgen: ","Pay off: ")+Euros(c.Remaining),()=>{City.Repay(c);City.EstimateBudget();DrawPanel();}).SetEnabled(City.Money>=c.Remaining);
                }
                Section(body,L("Neuer Kredit","New loan"));
                Text(body,L("Insgesamt 12 % Zinsen, Rückzahlung in 30 Tagen, höchstens drei Kredite.","12% interest in total, repaid over 30 days, three loans at most."),"note");
                foreach(int sum in new[]{25000,80000,250000})Btn(body,Euros(sum)+L("  ·  Rate ","  ·  payment ")+Euros(sum*1.12/30)+L(" pro Tag"," per day"),()=>{City.TakeCredit(sum);City.EstimateBudget();nextHud=0;DrawPanel();}).SetEnabled(City.Credits.Count<3);
            }
        }

        // ── Statistik ────────────────────────────────────────────────────
        void DrawStats(){
            if(statTab==0){
                void Curve(string title,List<int> values,double current,string show,string color,bool zero){
                    var r=Box(body,"row between");Text(r,title,"section");Text(r,show,"semi");
                    if(values.Count==0)return;
                    var data=values.Select(v=>(float)v).ToList();data.Add((float)current);Chart(body,data,color,zero);
                }
                Curve(L("Einwohner","Residents"),City.History,City.People.Count,Number(City.People.Count),Accent,true);
                if(!City.Sandbox)Curve(L("Stadtkasse","Funds"),City.CashHistory,City.Money,Euros(City.Money),Warn,true);
                Curve(L("Zufriedenheit","Happiness"),City.MoodHistory,City.Happiness,RoundToInt(City.Happiness)+" %",Good,true);
                Text(body,City.History.Count==0?L("Die erste Verlaufskurve erscheint nach dem Tageswechsel.","The first chart appears at the start of the next day."):L("Die Kurven zeigen bis zu 90 Tage.","Charts cover up to 90 days."),"note");
            }else if(statTab==1){
                for(int i=0;i<4;i++)Utility(i);
                Section(body,L("Güter pro Stunde","Goods per hour"));
                Line(body,"I",L("Hergestellt","Produced"),Number(City.Produced));Line(body,"C",L("Eingeführt","Imported"),Number(City.Imports));Line(body,"ferry",L("Ausgeführt","Exported"),Number(City.Exports));
                Section(body,L("Nahverkehr","Transit"));
                Line(body,"verkehr",L("Fahrgäste gestern","Riders yesterday"),Number(City.LastRiders));Line(body,"car",L("Fahrten beendet","Trips completed"),Number(City.Arrivals));
            }else{
                int n=Max(1,City.People.Count);
                Line(body,"work",L("Beschäftigte","In work"),Number(City.Employed));Line(body,"work",L("Freie Stellen","Open jobs"),Number(Max(0,City.Jobs-City.Employed)));
                Line(body,"people",L("Arbeitslos","Unemployed"),Number(City.Unemployed),City.Unemployed>City.Employed/8?"bad":"");
                Line(body,"gesundheit",L("Durchschnittliche Gesundheit","Average health"),City.People.Count==0?"–":RoundToInt(City.People.Average(a=>a.Health))+" %");
                void Split(string title,params (string name,Func<Resident,bool> test,string color)[] parts){
                    Section(body,title);
                    foreach(var p in parts){int c=City.People.Count(p.test);Line(body,"",p.name,Number(c)+"  ·  "+RoundToInt(c*100f/n)+" %");Bar(body,c/(float)n,p.color);}
                }
                Split(L("Alter","Age"),(L("Kinder und Jugendliche","Children and teens"),a=>a.Age<18,Accent),(L("Erwachsene","Adults"),a=>a.Age>=18&&a.Age<67,Good),(L("Im Ruhestand","Retired"),a=>a.Age>=67,Warn));
                Split(L("Bildung","Education"),(L("Ohne Abschluss","Basic"),a=>a.Education==0,Bad),(L("Schule","School"),a=>a.Education==1,Warn),(L("Hochschule","University"),a=>a.Education>=2,Good));
            }
        }

        // ── Nahverkehr ───────────────────────────────────────────────────
        string ModeName(TransitMode m)=>(english?new[]{"Bus","Tram","Ferry","Metro","Rail"}:new[]{"Bus","Tram","Fähr","U-Bahn","Bahn"})[(int)m];
        static string ModeIcon(TransitMode m)=>m==TransitMode.Bus?"verkehr":m==TransitMode.Ferry?"ferry":"tram";
        void DrawLines(){
            var row=Box(body,"row wrap");
            foreach(TransitMode m in Enum.GetValues(typeof(TransitMode))){
                bool open=City.Unlocked(Town.LineStage(m));
                var b=Btn(row,ModeName(m)+L(m==TransitMode.Metro?"-Linie":"linie"," line"),()=>StartLine(m),"lineButton",(m==TransitMode.Metro?L("U-Bahn-Stationen verbinden","Connect metro stations"):m==TransitMode.Rail?L("Hochbahnhöfe verbinden","Connect elevated stations"):m==TransitMode.Bus?L("Haltestellen an Gebäuden","Stops at buildings"):m==TransitMode.Tram?L("Fährt auf Alleen und Boulevards","Runs on avenues and boulevards"):L("Verbindet Fähranleger","Connects ferry piers"))+"\n"+(open?Euros(Town.RouteCost(m)):L("Verfügbar ab ","Unlocks at ")+StageName(Town.LineStage(m))),open?ModeIcon(m):"lock");
                b.SetEnabled(open);b.style.paddingLeft=b.style.paddingRight=6;
            }
            var stations=Box(body,"row");
            foreach(string k in new[]{"bahnhof","metro"}){
                var f=catalog[k];
                Btn(stations,BuildingName(k),()=>ChooseBuilding(f),"grow",Euros(f.Price),"tram").SetEnabled(City.Unlocked(f.Stage));
            }
            Text(body,L("Hochbahn braucht freie Trassen. Die U-Bahn fährt unter der Stadt und erscheint hier an der Oberfläche.","Rail needs a clear corridor. Underground trains are projected to the surface in this view."),"note");
            if(City.Active(Policy.FreeTransit))Text(body,L("Freie Fahrt ist beschlossen, Fahrpreise ruhen.","Free transit is active, fares are suspended."),"note");
            if(City.Lines.Count==0)Text(body,L("Noch keine Linien. Wähle oben eine Art und klicke dann nacheinander die Haltestellen an. Enter legt die Linie an.","No lines yet. Choose a type above, then click the stops in order. Enter creates the line."),"text");
            foreach(var item in City.Lines.ToList()){var l=item;var card=Box(body,"card");
                var head=Box(card,"row between");var name=Box(head,"row");Sign(name,ModeIcon(l.Mode),24);var t=Text(name,ModeName(l.Mode)+(l.Mode==TransitMode.Ferry&&!english?"e ":" ")+l.Number,"head");t.style.fontSize=19;t.style.marginLeft=8;
                Text(head,l.Active?L("in Betrieb","running"):L("unterbrochen","interrupted"),"small "+(l.Active?"good":"bad"));
                if(!l.Active&&l.Error!="")Text(card,Say(l.Error),"note bad");
                Text(card,l.Stops.Count+L(" Halte  ·  "," stops  ·  ")+Number(l.Length)+" m  ·  "+L("heute ","today ")+Number(l.Passengers)+" / "+Number(l.Capacity*City.Fund(Department.Transport))+"  ·  "+L("gestern ","yesterday ")+Number(l.Yesterday),"small muted");
                Bar(card,l.Passengers/Max(1f,l.Capacity*City.Fund(Department.Transport)),Accent);
                Stepper(card,"",L("Fahrpreis","Fare"),l.Fare,1,0,8,v=>v+" €",v=>l.Fare=v);
                Stepper(card,"",L("Takt","Interval"),l.Interval,1,1,8,v=>v+" h",v=>l.Interval=v);
                Stepper(card,"",L("Fahrzeuge","Vehicles"),l.Fleet,1,1,l.FleetLimit,v=>v.ToString(),v=>l.Fleet=v);
                var acts=Box(card,"row");
                Btn(acts,L("Zeigen","Show"),()=>{var b=City.Plot(l.Start);if(b!=null)Focus(b.P,240);},"grow");
                Btn(acts,L("Linie auflösen","Remove line"),()=>{Remember(City.Snapshot());City.DeleteLine(l);DrawPanel();},"danger grow");
            }
        }

        // ── Verordnungen ─────────────────────────────────────────────────
        void DrawPolicies(){
            var texts=new[]{
                (Policy.Stilts,"flood",L("Bauen auf Stelzen","Build on stilts"),L("Neue Häuser stehen 1,6 m höher und bleiben bei Hochwasser länger trocken. Kostet 250 € pro Gebäude.","New houses stand 1.6 m higher and stay dry for longer. Costs €250 per building.")),
                (Policy.FreeTransit,"verkehr",L("Freie Fahrt","Free transit"),L("Der Nahverkehr kostet nichts. Mehr Menschen steigen um, die Fahrgeldeinnahmen entfallen.","Transit is free. More people switch, ticket revenue is lost.")),
                (Policy.Recycling,"muell",L("Mülltrennung","Recycling"),L("30 % weniger Restmüll. Die Verwaltung wird etwas teurer.","30% less garbage. Administration costs slightly more.")),
                (Policy.QuietHours,"noise",L("Nachtruhe","Quiet hours"),L("30 % weniger Lärm. Das Gewerbe zahlt 8 % weniger Steuern.","30% less noise. Retail pays 8% less tax."))};
            foreach(var (policy,icon,name,text) in texts){
                var card=Box(body,"card");var row=Box(card,"row between");var t=Box(row,"row");Sign(t,icon,24);Text(t,name,"semi").style.marginLeft=9;
                bool on=City.Active(policy);
                Btn(row,on?L("Beschlossen","Active"):L("Beschließen","Enact"),()=>{City.Policies[(int)policy]=!on;City.Refresh();City.EstimateBudget();DrawPanel();},on?"on":"");
                Text(card,text,"note");
            }
        }

        // ── Gezeiten ─────────────────────────────────────────────────────
        void DrawTide(){
            Btn(body,L("Evakuierungen und Schutzplätze","Evacuations and shelter"),()=>{cityTab=2;Panel("life",true);},"primary","","flood");
            var points=Enumerable.Range(0,49).Select(i=>City.LevelAt(City.Hours+i)).ToList();
            float peak=points.Max();int at=points.IndexOf(peak);
            Line(body,SkyIcon(City.Weather,City.Sun<=0),L("Wetter jetzt","Weather now"),SkyName(City.Weather)+", "+RoundToInt(City.Temperature)+"°");
            Line(body,"tide",L("Pegel jetzt","Water level now"),City.Sea.ToString("0.0",Culture)+" m");
            Line(body,"flood",L("Höchststand in 48 Stunden","Peak within 48 hours"),peak.ToString("0.0",Culture)+" m "+L("in ","in ")+at+" h",peak>2.1f?"bad":"good");
            Line(body,"energie",L("Windstärke","Wind strength"),RoundToInt(City.Wind*100)+" %");
            Section(body,L("Pegel der nächsten 48 Stunden","Water level, next 48 hours"));
            Chart(body,points,peak>2.1f?Bad:Accent);
            var row=Box(body,"row between");foreach(var t in new[]{0,12,24,36,48})Text(row,t==0?L("jetzt","now"):"+"+t+" h","small muted");
            Section(body,L("Wetter","Weather"));
            var sky=Box(body,"row between");
            for(int i=0;i<8;i++){int h=City.Hours+i*6;var c=Box(sky);c.style.alignItems=Align.Center;Sign(c,SkyIcon(City.WeatherAt(h),h%24<6||h%24>18),26);Text(c,$"{h%24:00} h","small muted");}
            Text(body,L("Der normale Wechsel zwischen Ebbe und Flut bleibt unter 1,1 m. Eine Sturmflut kommt auf über 4 m. Deiche halten bis 4,5 m, das Sturmflutwehr senkt den Aufstau um drei Viertel.","Normal tides stay below 1.1 m. A storm surge exceeds 4 m. Dikes hold up to 4.5 m, the storm barrier cuts the surge by three quarters."),"note");
            Btn(body,L("Hochwasserrisiko anzeigen","Show flood risk"),()=>{Panel("views",true);SetLayer(14);},"","","flood");
        }
    }
}
