using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;
using static Flutwerk.Viaduct;
using Button=UnityEngine.UIElements.Button;

namespace Flutwerk
{
    // Werkzeuge: Auswahl in der Leiste unten, Bauen in der Stadt, Vorschau und Hinweise am Mauszeiger.
    public sealed partial class Player
    {
        static readonly (string key,string icon,string de,string en)[] tools={
            ("road","road","Straßen (R)","Roads (R)"),("zone","zone","Bauland ausweisen (B)","Zoning (B)"),("district","district","Bezirke malen","Paint districts"),("|","","",""),
            ("energie","energie","Strom","Electricity"),("wasser","wasser","Wasser und Abwasser","Water and sewage"),("muell","muell","Müll","Garbage"),
            ("gesundheit","gesundheit","Gesundheit","Healthcare"),("bildung","bildung","Bildung","Education"),("sicherheit","sicherheit","Feuerwehr und Polizei","Fire and police"),
            ("verkehr","verkehr","Bahnhöfe und Häfen","Stations and ports"),("parks","parks","Parks und Freizeit","Parks and leisure"),("gross","gross","Wahrzeichen","Landmarks"),("|","","",""),
            ("land","land","Gelände formen","Shape terrain"),("remove","remove","Abreißen (X)","Demolish (X)")};
        Point? first,bend;
        string hint="",selectedKey=""; // tool steht in Player.cs
        bool hintBad,denseMode,snapAngle=true,snapLength=true,zoneChanged=true;
        int roadMode,brush=42,autoLayer;
        Street roadType=Street.Strasse;
        TransitMode lineMode;
        readonly List<int> lineStops=new List<int>();
        readonly Dictionary<string,string> remembered=new Dictionary<string,string>();
        Mesh previewMesh;
        Point lastPoint=Nowhere;
        static readonly Point Nowhere=new Point(9999,9999);
        Road pending;
        Lot proposal;string proposalError;
        List<Lot> zonePlan;
        double nextStroke;

        // ── Namen ────────────────────────────────────────────────────────
        static readonly (string name,string info)[] enServices={
            ("Biomass plant","Steady power from organic waste"),("Geothermal plant","Base load without emissions"),("Water tower","Local drinking water supply"),("Reed beds","Green basins that clean sewage"),
            ("Preschool","Early education in the neighbourhood"),("Library","Reading room and study places"),("Ambulance station","Emergency care for the district"),("Police headquarters","Wide operating range"),
            ("Central fire station","Large station with a training tower"),("Sports field","Pitch with stands"),("Outdoor pool","Pools and sunbathing lawn"),("Cherry garden","Quiet paths around a tea pavilion"),
            ("Wind turbine","Clean power for the start"),("Solar farm","Silent power, needs space"),("Tidal turbine","Uses ebb and flow, shoreline only"),("Gas plant","Lots of power, dirty air"),
            ("Well","Drinking water for one neighbourhood"),("Waterworks","Plenty of water, shoreline only"),("Sewage pond","Small sewage solution, a bit smelly"),("Water treatment","Cleans sewage on a large scale"),
            ("Drainage pump","Keeps flooded surroundings dry"),("Landfill","Stores garbage, stinks"),("Recycling centre","Turns waste back into goods"),("Fire station","Puts out fires nearby"),
            ("Police station","Keeps the area safe"),("Medical clinic","Basic care for the neighbourhood"),("Hospital","Serves half the city"),("School","Education opens the way to office jobs"),
            ("University","Turns pupils into specialists"),("Ferry pier","Stop for ferry lines"),("Cargo port","Doubles export revenue"),("Small plaza","Trees, benches, a fountain"),
            ("Playground","Popular with families"),("City park","A large green with a pond"),("Market square","Livens up nearby shops"),("Storm barrier","Cuts every surge by three quarters"),
            ("Sky lighthouse","Landmark of the coast, +4 happiness"),("Shell opera","Concerts for the whole city, +5 happiness"),("Hanging gardens","A forest in the sky, absorbs pollution"),("Moon power station","Powers the city from the tides alone"),("Cogeneration plant","Steady power around the clock. Keep it away from residential streets"),
            ("Rail station","Elevated regional rail platform"),("Metro station","Underground rapid transit entrance"),("Shelter","450 beds for fires and floods"),
            ("Harbour arena","Match every third day and 1,200 shelter beds"),("Coastal airport","Capacity for 1,800 additional visitors per day")};
        (string name,string info) FacilityText(Facility f){
            int i=0;foreach(var k in catalog.Keys){if(k==f.Key)break;i++;}
            return english&&i<enServices.Length?enServices[i]:(f.Name,f.Info);
        }
        string BuildingName(string k){
            int zone=k.Length==1?Town.Zones.IndexOf(k[0]):-1;
            if(zone>=0)return(english?new[]{"Residential","Retail","Industry","Offices"}:new[]{"Wohnen","Gewerbe","Industrie","Büro"})[zone];
            return catalog.TryGetValue(k,out var f)?FacilityText(f).name:k;
        }
        string StreetName(Street type)=>(english?new[]{"Lane","Street","Avenue","Expressway","Dike","One way","Boulevard","Cycle path"}:new[]{"Wohnweg","Straße","Allee","Schnellstraße","Deich","Einbahnstraße","Boulevard","Radweg"})[(int)type];
        string DistrictName(District d)=>(english?new[]{"No district","Port district","Old town","Technology park","Garden district"}:new[]{"Kein Bezirk","Hafenviertel","Altstadt","Technikpark","Gartenviertel"})[(int)d];
        string DistrictInfo(District d)=>(english?
            new[]{"Removes the district.","Industry produces and pays 25% more, but is louder.","Land value +15. Only low density allowed.","Offices pay 25% more tax.","Happiness +8, but 15% less tax."}:
            new[]{"Entfernt den Bezirk.","Industrie produziert und zahlt 25 % mehr, ist aber lauter.","Bodenwert +15. Nur lockere Bebauung erlaubt.","Büros zahlen 25 % mehr Steuern.","Zufriedenheit +8, dafür 15 % weniger Steuern."})[(int)d];
        static string GroupOf(Facility f)=>f.Key=="schutzraum"?"sicherheit":f.Category=="dienste"?f.Cover=="schule"||f.Cover=="uni"?"bildung":f.Cover=="klinik"?"gesundheit":f.Cover=="feuer"||f.Cover=="polizei"?"sicherheit":"verkehr":
            f.Category=="wasser"&&f.Output[3]>0?"muell":f.Category;
        static string GroupIcon(string group)=>group;
        static string ZonePicture(string key,bool dense)=>key switch{"R"=>dense?"R130":"R021","C"=>dense?"C131":"C021","I"=>dense?"I121":"I021",_=>dense?"O141":"O021"};
        // Meldungen aus dem Simulationskern sind deutsch.
        static readonly (string de,string en)[] phrases={
            ("U-Bahn-Stationen wählen","Select metro stations"),("Bahnhöfe wählen","Select rail stations"),("Bahnstrecke zu steil","Railway too steep"),("Berg im Gleisverlauf","Terrain blocks the track"),("Gebäude im Gleisverlauf","A building blocks the track"),("Gleis im Weg","Railway in the way"),
            (Town.AccessError,"Start the first city street at the marked motorway exit"),(Town.RampError,"Protected motorway. Connect at the end of the feeder road"),("Straße zuerst mit der Autobahn verbinden","Connect this street to the motorway first"),("Verfügbar ab ","Unlocks at "),("Keine Kreuzung auf Brücke oder Rampe","No junctions on bridges or ramps"),("Höhenunterschied an der Kreuzung","Height difference at the junction"),
            ("Kreuzungswinkel zu klein","Junction angle too sharp"),("Straßen überlappen","Roads overlap"),("Gebäude im Weg","Building in the way"),("Budget reicht nicht","Not enough funds"),
            ("Außenanschluss geschützt","Outside connection is protected"),("Anderen Straßentyp wählen","Choose a different road type"),("Gebäude brauchen eine Zufahrt","Buildings need road access"),
            ("Abstand zu Straßen und Gebäuden halten","Keep clear of roads and buildings"),("In der Altstadt nur geringe Dichte","Only low density in the old town"),("Keine Zufahrt auf Brücke oder Schnellstraße","No access from bridges or expressways"),
            ("Zu nah am Straßenende","Too close to the end of the road"),("Außerhalb der Karte","Outside the map"),("Zu steil oder zu nass","Too steep or too wet"),("Standort am Wasser nötig","Needs a shoreline site"),
            ("Straße im Weg","Road in the way"),("Grundstück belegt","Plot is occupied"),("Wahrzeichen bereits gebaut","Landmark already built"),("An einer Stadtstraße platzieren","Place it along a city street"),
            ("Kein abreißbares Objekt","Nothing to demolish here"),("Erst die angrenzenden Gebäude abreißen","Demolish the adjacent buildings first"),("Hier gibt es keine freien Bauflächen","No vacant plots here"),
            ("Keine freien Bauflächen im Pinsel","No vacant plots under the brush"),("2 bis 16 verschiedene Haltestellen wählen","Choose 2 to 16 different stops"),("Diese Linie besteht bereits","This line already exists"),
            ("Zwei Fähranleger am Wasser wählen","Choose two ferry piers"),("Tramhalte brauchen eine Allee oder einen Boulevard","Tram stops need an avenue or boulevard"),("Ein bebautes Grundstück wählen","Choose a developed plot"),
            ("Kein befahrbarer Wasserweg","No navigable waterway"),("Alleen und Boulevards durchgehend verbinden","Avenues and boulevards must connect throughout"),("Hin- und Rückweg müssen befahrbar sein","Both directions must be drivable"),
            ("Haltestellen liegen zu dicht beieinander","Stops are too close together"),("Nicht erweiterbar","Cannot be expanded"),("Straße ist in Ordnung","Road is in good condition"),
            ("Keine Kreuzung auf der Brücke","No junction on a bridge"),("Straße nicht baubar","This road cannot be built"),("Plan veraltet","The plan is outdated, please draw it again"),("Bauplan veraltet","The plan is outdated, please place it again"),
            ("Unbekanntes Gebiet","Unknown zone"),("Hin- und Rückweg zur Autobahn nötig","Needs a route to and from the motorway"),("Straße wählen","Choose a road"),("Leitungen entfernt","Utility lines removed"),("Leitungen verlegt (","Utility lines laid ("),
            ("Nur Einbahnstraßen lassen sich umkehren","Only one-way streets can be reversed"),("Richtung umgekehrt","Direction reversed"),("Gebiet noch gesperrt","Zone still locked"),("Ungültige Straßenparameter","Invalid road"),
            ("Mindestens 12 m Abstand","At least 12 m apart"),("Strecke in Abschnitte teilen","Too long, build it in sections"),("Kurve zu eng","Curve too tight"),("Beide Enden auf trockenes Land setzen","Place both ends on dry land"),
            ("Höhenunterschied an der Kreuzung","Height difference at the junction"),("Unbekannte Linie","Unknown line"),
            ("Spielstand verändert, beschädigt oder aus einem anderen Windows-Profil.","This save was changed, is damaged or belongs to another Windows profile."),("Windows konnte die Stadt nicht schützen.","Windows could not protect the save."),
            ("Spielstand verändert, beschädigt oder von einem anderen Computer.","This save was changed, is damaged or comes from another computer."),("Unbekannte Spielstandversion","This save comes from an unknown game version"),("Spielstand zu groß","Save file too large"),("Stadt zu groß","City too large to save")};
        string Say(string text){
            if(!english||string.IsNullOrEmpty(text))return text;
            foreach(var (de,en) in new[]{(" Grundstücke freigegeben"," plots released"),(" Grundstücke ausgewiesen"," plots zoned")})
                if(text.EndsWith(de,StringComparison.Ordinal))return text.Substring(0,text.Length-de.Length)+en;
            foreach(var (de,en) in phrases)if(text.StartsWith(de,StringComparison.Ordinal)){
                var rest=text.Substring(de.Length);foreach(var s in Town.Stages)rest=rest.Replace(s.de,s.en);return en+rest;
            }
            return text;
        }

        // ── Werkzeugwahl ─────────────────────────────────────────────────
        void ClearPlan(){
            first=bend=null;pending=null;proposal=null;zonePlan=null;zoneChanged=true;lastPoint=Nowhere;hint="";hintBad=false;
            if(previewMesh)Destroy(previewMesh);previewMesh=null;
        }
        void OpenTool(string key){
            if(key!="Info")EndRide();
            bool opening=key!="Info"&&key!=tool;
            if(tool!="Info"&&selectedKey!="")remembered[tool]=selectedKey;
            ClearPlan();if(key!="line")lineStops.Clear();
            tool=key;selectedKey=remembered.TryGetValue(key,out var old)?old:"";
            foreach(var b in toolButtons)b.Value.EnableInClassList("on",b.Key==key);
            if(key!="Info"){selected=roadSelection=0;nodeSelection=null;DrawInspector();}
            DrawTray();if(opening)Reveal(tray,0);
        }
        // Beim Platzieren einer Einrichtung zeigt die Stadt gleich, wo ihre Leistung fehlt.
        static int LayerFor(Facility f)=>f.Cover=="schule"||f.Cover=="uni"?9:f.Cover=="klinik"?10:f.Cover=="feuer"?11:f.Cover=="polizei"?12:f.Cover=="park"&&f.Category=="parks"?13:f.Output[0]>0?2:f.Output[1]>0?3:f.Output[2]>0||f.Output[3]>0?4:f.Drain>0?14:0;
        void ApplyLayer(){
            autoLayer=catalog.TryGetValue(selectedKey,out var f)?LayerFor(f):tool=="district"?15:0;
            view.Layer=autoLayer>0?autoLayer:overlayId;view.ShowZones=tool=="zone";
        }
        Button Card(VisualElement row,string title,string price,bool on,int stage,Action<VisualElement> picture,Action pick,Action hover){
            bool open=City.Unlocked(stage);
            var b=Btn(row,"",()=>{if(!open){Warning(L("Verfügbar ab ","Unlocks at ")+StageName(stage)+" ("+Number(Town.Stages[stage].residents)+L(" Einwohner)"," residents)"));return;}pick();ClearPlan();DrawTray();},"asset"+(open?"":" locked"));
            var thumb=Box(b,"thumb",false);picture(thumb);Text(b,title,title.Length>13?"name longName":"name");Text(b,open?price:StageName(stage),"cost");
            if(!open){var l=Sign(b,"lock",26);l.AddToClassList("lockicon");}
            b.EnableInClassList("on",on);
            b.RegisterCallback<PointerEnterEvent>(_=>hover());b.RegisterCallback<PointerLeaveEvent>(_=>Describe());
            return b;
        }
        VisualElement details;
        void DrawTray(){
            tray.Clear();details=null;
            if(tool=="Info"){ApplyLayer();return;}
            VisualElement options=null;
            VisualElement Options(){if(options==null){options=Box(tray,"traybox");options.name="options";options.style.flexShrink=0;}return options;}
            void Choice(string caption,params (string icon,string help,bool on,Action pick)[] list){
                var row=Box(Options(),"row");Text(row,caption,"optname");
                foreach(var o in list)Btn(row,"",()=>{o.pick();ClearPlan();DrawTray();},"opt"+(o.on?" on":""),o.help,o.icon);
            }
            void Brush(params int[] sizes){
                brush=Clamp(brush,sizes[0],sizes[sizes.Length-1]);
                var row=Box(Options(),"row");
                Text(row,L("Pinsel","Brush"),"optname");
                void Resize(int size){brush=size;ClearPlan();DrawTray();}
                Btn(row,"",()=>Resize(sizes.Last(v=>v<brush)),"opt",L("Kleiner","Smaller"),"minus").SetEnabled(brush>sizes[0]);
                Text(row,brush+" m","brushSize");
                Btn(row,"",()=>Resize(sizes.First(v=>v>brush)),"opt",L("Größer","Larger"),"plus").SetEnabled(brush<sizes[sizes.Length-1]);
            }
            var main=new VisualElement();Classes(main,"traybox row");
            if(tool=="road"){
                Choice(L("Bauweise","Mode"),("straight",L("Gerade","Straight"),roadMode==0,()=>roadMode=0),("curve",L("Kurve: Anfang, Bogen, Ende","Curve: start, bend, end"),roadMode==1,()=>roadMode=1),("upgrade",L("Umbauen: Straße anklicken","Upgrade: click a road"),roadMode==2,()=>roadMode=2)); Choice(L("Linien","Lines"),("energie",L("Leitungen: Wasser + Strom unter der Straße","Utilities: water + power under road"),roadMode==3,()=>roadMode=3),("undo",L("Einbahn umkehren","Reverse one-way"),roadMode==4,()=>roadMode=4));
                Choice(L("Einrasten","Snapping"),("angle",L("Winkel in 15°-Schritten","15° angle steps"),snapAngle,()=>snapAngle=!snapAngle),("grid",L("Länge in 8-m-Schritten","8 m length steps"),snapLength,()=>snapLength=!snapLength));
                tray.Add(main);
                foreach(Street s in Enum.GetValues(typeof(Street))){var t=s;Card(main,StreetName(t),Road.Prices[(int)t]+L(" € je m"," €/m"),roadType==t,Town.StageFor(t),p=>RoadPicture(p,t),()=>roadType=t,()=>Describe(t));}
            }else if(tool=="zone"){
                if(selectedKey=="")selectedKey="R";
                Choice(L("Bebauung","Density"),("low",L("Locker","Low density"),!denseMode,()=>denseMode=false),("high",L("Dicht","High density"),denseMode,()=>denseMode=true));
                Brush(10,24,42,78);tray.Add(main);
                foreach(char ch in Town.Zones){var k=ch.ToString();int i=Town.Zones.IndexOf(ch);
                    var card=Card(main,BuildingName(k),L("Nachfrage ","Demand ")+RoundToInt(City.Demand[i])+" %",selectedKey==k,Town.StageFor(k,denseMode),p=>Picture(p,ZonePicture(k,denseMode),k),()=>selectedKey=k,()=>Describe(k));
                    var strip=Box(card,"",false);strip.style.position=Position.Absolute;strip.style.left=strip.style.right=0;strip.style.top=0;strip.style.height=4;strip.style.backgroundColor=ModelLibrary.ColorOf(zoneColors[i]);}
                Card(main,L("Freigeben","De-zone"),L("kostenlos","free"),selectedKey=="-",0,p=>Sign(p,"dehome",44),()=>selectedKey="-",()=>Describe("-"));
            }else if(tool=="district"){
                if(selectedKey=="")selectedKey="1";
                Brush(24,42,78,130);
                Btn(Options(),L("Viertel benennen","Name district"),()=>{cityTab=1;Panel("life",true);},"primary");
                tray.Add(main);
                for(int j=1;j<=5;j++){int i=j%5;var d=(District)i;
                    Card(main,DistrictName(d),L("kostenlos","free"),selectedKey==i.ToString(),0,p=>{var s=Sign(p,i==0?"dehome":"district",46);if(i>0)s.style.color=ModelLibrary.ColorOf(CityRenderer.DistrictColors[i]);},()=>selectedKey=i.ToString(),()=>Describe("D"+i));}
            }else if(tool=="land"){
                if(selectedKey=="")selectedKey="up";
                Brush(10,24,42,78);tray.Add(main);
                foreach(var (k,icon,name) in new[]{("up","raise",L("Anheben","Raise")),("down","lower",L("Absenken","Lower")),("flat","smooth",L("Glätten","Smooth"))})
                    Card(main,name,"320 €",selectedKey==k,0,p=>Sign(p,icon,48),()=>selectedKey=k,()=>Describe("L"+k));
            }else if(tool=="remove"||tool=="line"){}
            else{
                var list=catalog.Values.Where(f=>GroupOf(f)==tool).OrderBy(f=>f.Stage).ThenBy(f=>f.Price).ToList();
                if(!catalog.TryGetValue(selectedKey,out var now)||GroupOf(now)!=tool||!City.Unlocked(now.Stage))selectedKey=(list.Find(f=>City.Unlocked(f.Stage))??list[0]).Key;
                tray.Add(main);
                foreach(var item in list){var f=item;Card(main,FacilityText(f).name,Euros(f.Price),selectedKey==f.Key,f.Stage,p=>Picture(p,f.Key,GroupIcon(tool)),()=>selectedKey=f.Key,()=>Describe(f));}
            }
            details=Box(tray,"traybox");details.name="details";
            details.EnableInClassList("compact",main.parent==null); // ohne Baukarten daneben nur so hoch wie der Text
            Describe();ApplyLayer();
        }
        void Describe(object what=null){
            if(details==null)return;details.Clear();
            what??=tool=="road"?roadType:tool=="district"?"D"+selectedKey:tool=="land"?"L"+selectedKey:catalog.TryGetValue(selectedKey,out var chosen)?chosen:selectedKey;
            void Head(string title,string text){Text(details,title,"head").style.fontSize=20;Text(details,text,"note");}
            if(tool=="remove"){
                Head(L("Abreißen","Demolish"),L("Klicke auf ein Gebäude oder eine Straße. Du bekommst ein Viertel des Baupreises zurück, bei Straßen ein Fünftel.","Click a building or road. A quarter of the price is refunded, a fifth for roads."));return;
            }
            if(tool=="line"){
                Head(L("Neue Linie: ","New line: ")+ModeName(lineMode)+(lineMode==TransitMode.Ferry&&!english?"e":""),lineMode==TransitMode.Metro?L("U-Bahn-Stationen anklicken. Tunnel kosten 56 €/m.","Select metro stations. Tunnels cost €56/m."):lineMode==TransitMode.Rail?L("Hochbahnhöfe anklicken. Gleise kosten 32 €/m.","Select rail stations. Tracks cost €32/m."):lineMode==TransitMode.Ferry?L("Klicke nacheinander Fähranleger an.","Click ferry piers in order."):lineMode==TransitMode.Tram?L("Klicke nacheinander Gebäude an Alleen oder Boulevards an.","Click buildings on avenues or boulevards in order."):L("Klicke nacheinander Gebäude an, die der Bus anfahren soll.","Click the buildings the bus should serve, in order."));
                Line(details,"lines",L("Haltestellen","Stops"),lineStops.Count+" / 16");Line(details,"money",L("Kosten","Cost"),Euros(City.LinePrice(lineMode,lineStops)));
                var row=Box(details,"row");Btn(row,L("Anlegen","Create"),FinishLine,"primary grow").SetEnabled(lineStops.Count>1);Btn(row,L("Abbrechen","Cancel"),()=>OpenTool("Info"),"grow");return;
            }
            if(tool=="road"&&roadMode==4){
                Head(L("Einbahn umkehren","Reverse one-way"),L("Klicke eine Einbahnstraße, um ihre Fahrtrichtung umzukehren (kostenlos, Leitungen bleiben liegen).","Click a one-way street to reverse its direction (free, utilities stay)."));return;
            }
            if(tool=="road"&&roadMode==3){
                Head(L("Leitungen unter der Straße","Utilities under the road"),L("Neue Straßen bekommen Wasser- und Stromleitungen automatisch. Klicke eine Straße, um fehlende Leitungen für 6 €/m je Leitung zu verlegen – ein weiterer Klick entfernt sie wieder. Versorgung läuft nur über Straßen mit Leitungen.","New roads include water and power lines automatically. Click a road to lay missing lines for 6 €/m per line – click again to remove them. Supply only flows along roads with lines."));return;
            }
            if(what is Street t){
                int i=(int)t;
                Head(StreetName(t),english?new[]{"Quiet access for homes.","Two lanes for everyday traffic.","Four lanes, suitable for trams.","Fast link without driveways.","Holds back water up to 4.5 m.","One direction, narrow and cheap.","Six lanes with a median, suitable for trams.","Only for bicycles and pedestrians."}[i]:
                    new[]{"Ruhige Zufahrt für Wohnhäuser.","Zwei Spuren für den Alltag.","Vier Spuren, auch für die Tram.","Schnelle Verbindung ohne Zufahrten.","Hält Wasser bis 4,5 m zurück.","Eine Richtung, schmal und günstig.","Sechs Spuren mit Mittelstreifen, auch für die Tram.","Nur für Rad und Fuß."}[i]);
                Line(details,"road",L("Breite","Width"),Road.Widths[i]+" m");Line(details,"arrow",L("Tempo","Speed"),RoundToInt(Road.Speeds[i]*3.6f/5)*5+" km/h");
                Line(details,"zone",L("Bauland am Rand","Zoning alongside"),new Road(City.Land,new Point(-336,-900),new Point(-336,-890),new Point(-336,-880),t).Lots?L("ja","yes"):L("nein","no"));return;
            }
            if(what is Facility f){
                var (name,info)=FacilityText(f);Head(name,info+".");
                for(int i=0;i<4;i++)if(f.Output[i]>0)Line(details,utilityIcons[i],UtilityName(i),"+"+Number(f.Output[i]),"good");
                if(f.Range>0)Line(details,"road",L("Reichweite","Range"),Number(City.ServiceRange(f))+" m");
                if(f.Drain>0)Line(details,"tide",L("Entwässert im Umkreis","Drains within"),f.Drain+" m");
                if(f.Bonus>0)Line(details,"happy",L("Zufriedenheit","Happiness"),"+"+f.Bonus,"good");
                Line(details,"money",L("Unterhalt pro Tag","Upkeep per day"),Euros(f.Upkeep));
                if(f.Jobs>0)Line(details,"work",L("Arbeitsplätze","Jobs"),f.Jobs.ToString());
                if(f.Dirt>0)Line(details,"smoke",L("Verschmutzung","Pollution"),f.Dirt.ToString(),f.Dirt>20?"bad":"warn");
                if(f.Noise>9)Line(details,"noise",L("Lärm","Noise"),f.Noise.ToString(),"warn");
                if(f.Shore)Line(details,"tide",L("Standort","Location"),L("am Wasser","shoreline"),"warn");return;
            }
            string key=(string)what;
            if(key=="-")Head(L("Bauland freigeben","De-zone"),L("Nimmt unbebaute Grundstücke zurück. Gebäude bleiben stehen.","Removes empty plots. Buildings stay."));
            else if(key.StartsWith("D")){var d=(District)(key[1]-'0');Head(DistrictName(d),DistrictInfo(d));}
            else if(key.StartsWith("L"))Head(key=="Lup"?L("Anheben","Raise"):key=="Ldown"?L("Absenken","Lower"):L("Glätten","Smooth"),L("Formt das Gelände unter dem Pinsel. Straßen und Gebäude brauchen Abstand.","Shapes the ground under the brush. Keep clear of roads and buildings."));
            else{
                int z=Town.Zones.IndexOf(key);
                Head(BuildingName(key)+(denseMode?L(", dicht",", dense"):L(", locker",", low density")),english?new[]{"Homes for residents. They want work, parks and schools nearby.","Shops need customers and goods from local industry.","Produces goods and jobs, but pollutes and is noisy.","Clean jobs for educated residents."}[z]:
                    new[]{"Wohnungen. Bewohner wünschen sich Arbeit, Parks und Schulen in der Nähe.","Läden brauchen Kundschaft und Waren aus der Industrie.","Liefert Waren und Arbeit, macht aber Lärm und Schmutz.","Saubere Arbeitsplätze für gebildete Einwohner."}[z]);
                Line(details,key,L("Nachfrage","Demand"),RoundToInt(City.Demand[z])+" %");Bar(details,City.Demand[z]/100,zoneColors[z]);
                foreach(var f2 in City.DemandFactors(z).OrderByDescending(x=>Abs(x.Value)).Take(4))Line(details,"",english?f2.English:f2.Name,(f2.Value>0?"+":"")+RoundToInt(f2.Value),f2.Value>=0?"good":"bad");
            }
        }
        // Straße von oben, maßstäblich
        static void RoadPicture(VisualElement box,Street type)=>box.generateVisualContent+=c=>{
            var r=box.contentRect;var pen=c.painter2D;float m=2.5f,x=r.width/2,w=Road.Widths[(int)type]*m;
            void Fill(float a,float b,string color,float from=0,float to=1){
                pen.fillColor=ModelLibrary.ColorOf(color);pen.BeginPath();pen.MoveTo(new Vector2(a,r.height*from));pen.LineTo(new Vector2(b,r.height*from));pen.LineTo(new Vector2(b,r.height*to));pen.LineTo(new Vector2(a,r.height*to));pen.ClosePath();pen.Fill();
            }
            Fill(4,r.width-4,"52713f");
            if(type==Street.Deich){Fill(x-w,x+w,"7f9a55");Fill(x-w*.75f,x+w*.75f,"93ab66");}
            float walk=type==Street.Schnellstrasse?.9f*m:type==Street.Radweg?0:w>=12*m?1.8f*m:1.1f*m;
            Fill(x-w/2,x+w/2,"b9b2a2");Fill(x-w/2+walk,x+w/2-walk,type==Street.Radweg?"a85a48":type==Street.Wohnweg?"6d706e":"484d52");
            bool median=type==Street.Schnellstrasse||type==Street.Boulevard;
            if(median)Fill(x-2,x+2,"c9c4b6");
            for(int i=0;i<6;i++){
                float a=i/6f+.03f,b=a+.085f;
                if(!median&&type!=Street.Einbahn&&w>=10*m)Fill(x-.8f,x+.8f,"efe9d6",a,b);
                if(w>=20*m)foreach(float k in new[]{-.25f,.25f})Fill(x+w*k-.6f,x+w*k+.6f,"e6e0cf",a,b);
            }
            if(type==Street.Einbahn){
                pen.strokeColor=ModelLibrary.ColorOf("f3eedd");pen.lineWidth=2.4f;pen.BeginPath();
                pen.MoveTo(new Vector2(x,r.height*.7f));pen.LineTo(new Vector2(x,r.height*.3f));pen.MoveTo(new Vector2(x-5,r.height*.42f));pen.LineTo(new Vector2(x,r.height*.3f));pen.LineTo(new Vector2(x+5,r.height*.42f));pen.Stroke();
            }
        };

        // ── Rückgängig ───────────────────────────────────────────────────
        void Remember(byte[] snapshot){if(undo.Count>=12)undo.RemoveAt(0);undo.Add(snapshot);nextHud=0;}
        void Undo(){
            if(undo.Count==0){Notify(L("Kein Bauschritt vorhanden","Nothing to undo"),"undo");return;}
            var restored=Town.Restore(undo[undo.Count-1],catalog);undo.RemoveAt(undo.Count-1);
            string keep=tool=="line"?"Info":tool;ChangeCity(restored,false,true);OpenTool(keep);SetSpeed(0);Notify(L("Zurückgesetzt, die Zeit steht","Rewound and paused"),"undo");
        }
        bool Execute(Func<bool> command,bool quiet=false){
            var before=City.Snapshot();City.Status="";
            if(!command()){if(!quiet)Warning(City.Status!=""?Say(City.Status):L("Hier nicht möglich","Unavailable here"));return false;}
            Remember(before);City.Refresh();City.EstimateBudget();ClearPlan();nextAdvice=0;return true;
        }
        // Ein Strich mit gedrückter Maustaste ist ein einziger Bauschritt.
        bool stroke;
        void Stroke(Func<bool> command){
            if(clicked||!stroke)stroke=Execute(command,!clicked);
            else if(command())City.Refresh();
        }

        // ── Bauen in der Stadt ───────────────────────────────────────────
        static readonly Color blue=new Color(.27f,.73f,.95f),white=new Color(.92f,.97f,1f),red=new Color(.95f,.3f,.24f),green=new Color(.36f,.85f,.5f);
        void Hint(string text,bool bad=false){hint=text;hintBad=bad;}
        void HandleTools(){
            hint="";hintBad=false;view.Drape.Clear();
            var mouse=Mouse.current;if(mouse!=null){pointer=mouse.position.ReadValue();clicked=mouse.leftButton.wasPressedThisFrame;pointerHeld=mouse.leftButton.isPressed;}
            if(!pointerHeld)stroke=false;
            ShowSelection();
            if(overUI||cinematic||menu||ride!=null)return;
            UseTool(Cursor(pointer));
        }
        void UseTool(Point p){
            if(Abs(p.X)>1024||Abs(p.Z)>1024)return;
            if(tool=="Info")Inspect(p);
            else if(tool=="line")LineTool();
            else if(tool=="road")RoadTool(p);
            else if(tool=="zone")ZoneTool(p);
            else if(tool=="district")DistrictTool(p);
            else if(tool=="land")LandTool(p);
            else if(tool=="remove")RemoveTool(p);
            else if(catalog.TryGetValue(selectedKey,out var f))PlaceTool(p,f);
        }
        void ShowSelection(){
            if(menu||cinematic)return;
            var d=view.Drape;
            if(City.NeedsEntrance){
                d.Ring(City,Town.Gateway,12,2.4f,new Color(1,.70f,.16f));
                d.Ring(City,Town.Gateway,15+2*Sin(Time.unscaledTime*3),.95f,white);
                if(tool=="road"&&roadMode==0&&City.Roads.All(r=>r.Outside)){
                    var start=Town.Gateway;
                    var route=new Point(0,248);
                    var gold=new Color(1,.74f,.25f);
                    for(int i=1;i<12;i++)
                        d.Segment(City,start+route*(i/12f),start+route*((i+.52f)/12f),1.6f,gold);
                    d.Ring(City,start+route,9,1.4f,gold);
                }
            }
            if(City.Plot(selected) is Lot b){
                d.Frame(City,b.P,b.Front,b.Width+1.4f,b.Depth+1.4f,.9f,white);
                if(b.Service!=null&&b.Service.Range>0)d.Ring(City,b.P,City.ServiceRange(b.Service,b.Level),2.4f,blue);
            }
            if(City.Link(roadSelection) is Road r)d.Road(r,0,r.Length,r.Half*2+1.6f,new Color(.92f,.97f,1,.34f));
            if(nodeSelection!=null)d.Ring(City,nodeSelection.P,nodeSelection.Radius+2.4f,.9f,white);
            if(tool=="line"||panel=="lines")foreach(var l in City.Lines)ShowLine(l);
        }
        void ShowLine(BusLine l){
            var c=l.Mode==TransitMode.Bus?new Color(.27f,.73f,.95f,.75f):l.Mode==TransitMode.Tram?new Color(.95f,.55f,.3f,.8f):new Color(.45f,.9f,.8f,.8f);
            if(!l.Active)c=new Color(.95f,.3f,.24f,.75f);
            foreach(var h in l.Outbound)view.Drape.Road(h.Link,Min(h.From,h.To),Max(h.From,h.To),3.4f,c);
            for(int i=1;i<l.Course.Count;i++)view.Drape.Segment(City,l.Course[i-1],l.Course[i],3.4f,c);
            foreach(int id in l.Stops)if(City.Plot(id) is Lot b)view.Drape.Ring(City,b.P,8,1.6f,c);
        }
        void Inspect(Point p){
            if(range<180){
                Vehicle nearest=null;float best=3.1f*3.1f;
                foreach(var car in City.Cars){
                    if(car.Kind>=6)continue;
                    float d=(car.P-p).Squared;
                    if(d<best){nearest=car;best=d;}
                }
                if(nearest!=null){
                    Hint(L("Mitfahren","Ride along")+"   ·   "+RoundToInt(nearest.Speed*3.6f)+" km/h");
                    if(clicked)BeginRide(nearest);return;
                }
            }
            var b=PickLot(p);Junction node=null;Road r=null;
            if(b==null){
                foreach(var n in City.Graph.Nodes)if(n.Arms>=3&&(n.P-p).Length<n.Radius+2)node=n;
                if(node==null)r=City.Near(p,14,out float s);
            }
            if(b!=null){view.Drape.Frame(City,b.P,b.Front,b.Width+1,b.Depth+1,.7f,new Color(.92f,.97f,1,.7f));var problem=Problem(b);Hint(BuildingName(b.Key)+(problem!=null?"\n"+ProblemName(problem):""));}
            else if(node!=null){view.Drape.Ring(City,node.P,node.Radius+2,.7f,new Color(.92f,.97f,1,.7f));Hint(L("Kreuzung","Junction"));}
            else if(r!=null&&range<520)Hint(r.Name+"\n"+StreetName(r.Type));
            if(!clicked)return;
            SoundClick();if(b!=null)Select(b);else if(node!=null)SelectNode(node);else SelectRoad(r);
        }
        void StartLine(TransitMode mode){lineMode=mode;lineStops.Clear();OpenTool("line");}
        void FinishLine(){
            if(lineStops.Count<2){Warning(L("Wähle mindestens zwei Haltestellen","Choose at least two stops"));return;}
            if(!Execute(()=>City.CreateLine(lineMode,lineStops)))return;
            Notify(L("Linie eingerichtet","Line created"),ModeIcon(lineMode));OpenTool("Info");Panel("lines",true);
        }
        void LineTool(){
            for(int i=0;i<lineStops.Count;i++){
                var s=City.Plot(lineStops[i]);if(s==null)continue;
                view.Drape.Ring(City,s.P,10,2,white);if(i>0)view.Drape.Segment(City,City.Plot(lineStops[i-1]).P,s.P,1.5f,new Color(1,1,1,.5f));
            }
            var b=PickLot(Cursor(pointer));bool ok=City.ValidStop(lineMode,b);
            if(b!=null)view.Drape.Frame(City,b.P,b.Front,b.Width+1,b.Depth+1,1,ok?green:red);
            Hint(b==null?L("Haltestelle ","Stop ")+(lineStops.Count+1)+L(" wählen"," – choose a building"):ok?lineStops.Contains(b.Id)?L("Klick entfernt den Halt","Click removes the stop"):BuildingName(b.Key):
                lineMode==TransitMode.Metro?L("Nur U-Bahn-Stationen","Metro stations only"):lineMode==TransitMode.Rail?L("Nur Hochbahnhöfe","Rail stations only"):lineMode==TransitMode.Ferry?L("Nur Fähranleger","Ferry piers only"):lineMode==TransitMode.Tram?L("Tram braucht Allee oder Boulevard","Trams need an avenue or boulevard"):L("Ein fertiges Gebäude wählen","Choose a finished building"),b!=null&&!ok);
            if(!clicked||b==null)return;
            if(!ok){Warning(hint);return;}
            if(!lineStops.Remove(b.Id)&&lineStops.Count<16)lineStops.Add(b.Id);
            SoundClick();Describe();
        }
        // Einrasten: Knoten und Straßen zuerst, dann Winkel zur anliegenden Straße und Länge.
        Point SnapEnd(Point from,Point p){
            if(!City.HasAccess&&City.HasInterchange&&roadMode==0&&City.Roads.All(r=>r.Outside)){
                var suggested=Town.Gateway+new Point(0,248);
                if((suggested-p).Squared<18*18)return suggested;
            }
            var s=City.Snap(p);if((s-p).Squared>.0001f)return s;
            var d=p-from;float length=d.Length;if(length<4)return p;
            float angle=Atan2(d.Z,d.X);
            if(snapAngle){
                float zero=0;var road=City.Near(from,2,out float at);if(road!=null){road.At(at,out _,out var dir);zero=Atan2(dir.Z,dir.X);}
                const float step=PI/12;angle=zero+Round((angle-zero)/step)*step;
            }
            if(snapLength)length=Max(8,Round(length/8)*8);
            return from+new Point(Cos(angle),Sin(angle))*length;
        }
        void RoadTool(Point p){
            var d=view.Drape;
            if(roadMode==4){
                var existing=City.Near(p,14,out _);
                Hint(L("Einbahnstraße zum Umkehren anklicken","Click a one-way street to reverse it"));if(existing==null)return;
                bool ok=existing.Type==Street.Einbahn&&!existing.Outside;
                d.Road(existing,0,existing.Length,existing.Half*2+1.6f,ok?new Color(.27f,.73f,.95f,.45f):new Color(.95f,.3f,.24f,.45f));
                Hint(existing.Outside?L("Außenanschluss geschützt","Outside connection is protected"):existing.Type!=Street.Einbahn?L("Nur Einbahnstraßen lassen sich umkehren","Only one-way streets can be reversed"):L("Klick kehrt die Richtung um","Click reverses the direction"),!ok);
                if(clicked&&ok)Execute(()=>City.ReverseRoad(existing));return;
            }
            if(roadMode==3){
                var existing=City.Near(p,14,out _);
                Hint(L("Straße für Leitungen anklicken","Click a road for utilities"));if(existing==null)return;
                bool has=existing.PowerLine&&existing.WaterLine;
                d.Road(existing,0,existing.Length,existing.Half*2+1.6f,has?new Color(.95f,.3f,.24f,.45f):new Color(.27f,.73f,.95f,.45f));
                Hint(existing.Outside?L("Außenanschluss geschützt","Outside connection is protected"):has?L("Leitungen liegen schon hier – Klick entfernt sie (6 €/m je Leitung zum Nachrüsten)","Utilities in place – click removes them (6 €/m per line to retrofit)"):L("Leitungen verlegen: ","Lay utilities: ")+Euros(Town.UtilityCost(existing)),existing.Outside);
                if(clicked&&!existing.Outside)Execute(()=>City.SetUtilities(existing));return;
            }
            if(roadMode==2){
                var existing=City.Near(p,14,out _);
                Hint(L("Straße zum Umbauen anklicken","Click a road to upgrade"));if(existing==null)return;
                bool same=existing.Type==roadType,fixedRoad=existing.Outside;
                d.Road(existing,0,existing.Length,existing.Half*2+1.6f,same||fixedRoad?new Color(.95f,.3f,.24f,.45f):new Color(.27f,.73f,.95f,.45f));
                Hint(fixedRoad?L("Außenanschluss geschützt","Outside connection is protected"):same?L("Ist bereits: ","Already: ")+StreetName(roadType):StreetName(existing.Type)+" → "+StreetName(roadType)+"\n"+L("rund ","about ")+Euros(existing.Length*Road.Prices[(int)roadType]),same||fixedRoad);
                if(clicked)Execute(()=>City.Upgrade(existing,roadType));return;
            }
            if(!first.HasValue){
                var s=City.Snap(p);bool ok=City.Land.Height(s)>=1.15f;
                if(!City.Sandbox&&City.NeedsEntrance&&(s-Town.Gateway).Squared>.16f){
                    Hint(L("Am gelben Ring der A 7 beginnen","Begin at the gold ring by the A 7"));
                    if(clicked)Warning(hint);
                    return;
                }
                d.Ring(City,s,Road.Widths[(int)roadType]*.5f+1.5f,1,ok?blue:red);
                Hint(ok?L("Anfang der Straße anklicken","Click the start of the road"):L("Straßen beginnen an Land","Roads start on dry land"),!ok);
                if(clicked){if(ok){first=s;SoundClick();}else Warning(hint);}
                return;
            }
            var a=first.Value;var end=SnapEnd(a,p);
            if(roadMode==1&&!bend.HasValue){
                d.Segment(City,a,end,1.4f,blue);d.Ring(City,end,4,1,blue);Hint(L("Scheitel der Kurve setzen","Set the bend of the curve"));
                if(clicked&&(end-a).Length>8){bend=end;SoundClick();}return;
            }
            if(bend.HasValue)end=City.Snap(p);
            if(clicked||(end-lastPoint).Length>.55f||pending==null){
                pending=City.Plan(a,bend??Point.Mix(a,end,.5f),end,roadType);lastPoint=end;
                if(previewMesh)Destroy(previewMesh);previewMesh=null;
            }
            bool good=pending.Error==null;
            // Ein gültiger Klick baut gleich die echte Straße, eine Vorschau dafür wäre umsonst.
            if(!previewMesh&&pending.Length>3&&!(clicked&&good)){var geo=new Viaduct();geo.Add(City,pending,true);previewMesh=geo.Finish();}
            if(previewMesh)view.Hologram(previewMesh,Matrix4x4.Translate(Vector3.up*.16f),good);
            d.Ring(City,end,pending.Half+1.5f,1,good?blue:red);
            string line=RoundToInt(pending.Length)+" m";
            Hint(good?line+"  ·  "+Euros(pending.Cost)+(City.Sandbox?"":"\n"+L("Danach ","Remaining ")+Euros(City.Money-pending.Cost))+(pending.BridgeLength>0?"\n"+L("davon Brücke ","bridge ")+RoundToInt(pending.BridgeLength)+" m":""):Say(pending.Error)+"\n"+line,!good);
            if(!clicked)return;
            if(!good){Warning(Say(pending.Error));return;}
            var road=pending;if(Execute(()=>City.AddRoad(road))){first=road.B;SoundClick();}
        }
        void ZoneTool(Point p){
            bool clear=selectedKey=="-";var tone=clear?white:ModelLibrary.ColorOf(zoneColors[Max(0,Town.Zones.IndexOf(selectedKey))]);
            view.Drape.Ring(City,p,brush,1,tone);
            if(!clear){
                if(zoneChanged||(p-lastPoint).Length>2){zonePlan=City.Zoning(p,selectedKey,denseMode,brush);lastPoint=p;zoneChanged=false;}
                foreach(var b in zonePlan)view.Drape.Plate(City,b.P,b.Front,b.Width-.6f,b.Depth-.6f,.3f,new Color(tone.r,tone.g,tone.b,.5f));
            }
            int n=clear?City.Lots.Count(b=>!b.Built&&(b.P-p).Squared<=brush*brush):zonePlan.Count;
            Hint(clear?L("Freigeben: ","De-zone: ")+n+L(" Grundstücke"," plots"):n>0?BuildingName(selectedKey)+": "+n+L(" neue Grundstücke"," new plots"):L("Bauland entsteht nur entlang von Straßen","Zones only appear along roads"));
            if(!clicked&&!(pointerHeld&&Time.unscaledTimeAsDouble>nextStroke))return;
            string key=clear?"":selectedKey;nextStroke=Time.unscaledTimeAsDouble+.12;
            Stroke(()=>City.Zone(p,key,denseMode,brush)>0);
            zoneChanged=true;
        }
        void DistrictTool(Point p){
            int i=selectedKey==""?0:selectedKey[0]-'0';var d=(District)i;
            view.Drape.Ring(City,p,brush,1.2f,i==0?white:ModelLibrary.ColorOf(CityRenderer.DistrictColors[i]));Hint(DistrictName(d));
            if(clicked)Remember(City.Snapshot());
            if(clicked||pointerHeld)City.PaintDistrict(p,brush,d);
        }
        void LandTool(Point p){
            bool ok=City.CanSculpt(p,brush);view.Drape.Ring(City,p,brush,1.2f,ok?blue:red);
            Hint(ok?"320 €":L("Abstand zu Gebäuden und Straßen halten","Keep clear of roads and buildings"),!ok);
            if(clicked||ok&&pointerHeld&&Time.unscaledTimeAsDouble>nextStroke){
                nextStroke=Time.unscaledTimeAsDouble+.4;
                Stroke(()=>City.Terraform(p,brush,selectedKey=="up"?2:selectedKey=="down"?-2:0));
            }
        }
        void RemoveTool(Point p){
            var b=PickLot(p);var r=b==null?City.Near(p,13,out _):null;
            if(b!=null){view.Drape.Plate(City,b.P,b.Front,b.Width+1,b.Depth+1,.4f,new Color(.95f,.3f,.24f,.55f));view.Drape.Frame(City,b.P,b.Front,b.Width+1.4f,b.Depth+1.4f,1,red);Hint(BuildingName(b.Key)+L(" abreißen"," – demolish")+(b.Service!=null?"\n+"+Euros(b.Service.Price/4):""),true);}
            else if(r!=null){view.Drape.Road(r,0,r.Length,r.Half*2+1,new Color(.95f,.3f,.24f,.55f));Hint(r.Outside?L("Außenanschluss geschützt","Outside connection is protected"):r.Name+L(" abreißen"," – demolish")+"\n+"+Euros(r.Cost/5),true);}
            else Hint(L("Gebäude oder Straße anklicken","Click a building or road"));
            if(clicked&&(b!=null||r!=null))Execute(()=>City.Remove(b?.P??p));
        }
        void PlaceTool(Point p,Facility f){
            if(clicked||(p-lastPoint).Length>.4f||proposal==null&&proposalError==null){proposal=City.Preview(p,selectedKey,false,out proposalError);lastPoint=p;}
            bool ok=proposal!=null&&proposalError==null;
            if(proposal!=null){
                view.Hologram(view.Library[f.Key],Matrix4x4.TRS(V(proposal.P,proposal.Y+.05f),CityRenderer.Facing(proposal.Front),Vector3.one),ok);
                if(ok){
                    view.Drape.Plate(City,proposal.P,proposal.Front,proposal.Width,proposal.Depth,.35f,new Color(.13f,.87f,.73f,.32f));
                    var door=proposal.P+proposal.Front*(proposal.Depth*.5f);
                    view.Drape.Segment(City,door,door+proposal.Front*4,2.1f,green);
                    view.Drape.Ring(City,door,2.4f,.55f,green);
                }
                view.Drape.Frame(City,proposal.P,proposal.Front,proposal.Width+1,proposal.Depth+1,.8f,ok?blue:red);
                if(f.Range>0)view.Drape.Ring(City,proposal.P,City.ServiceRange(f),2.4f,ok?blue:red);
                if(f.Drain>0)view.Drape.Ring(City,proposal.P,f.Drain,2,ok?blue:red);
            }else view.Drape.Ring(City,p,8,1,red);
            string budget=City.Sandbox?"":"\n"+L("Danach ","Remaining ")+Euros(City.Money-f.Price);
            Hint(ok?FacilityText(f).name+"   ·   "+Euros(f.Price)+"\n"+f.W+" × "+f.D+" m   ·   "+Euros(f.Upkeep)+L(" / Tag"," / day")+budget:Say(proposalError),!ok);
            if(!clicked)return;
            if(!ok){Warning(Say(proposalError));return;}
            var lot=proposal;if(Execute(()=>City.Insert(lot)))SoundClick();proposalError=null;
        }
        Lot PickLot(Point ground){
            var ray=eye.ScreenPointToRay(pointer);Lot hit=null;float best=float.MaxValue;
            foreach(var b in City.Lots){
                if(!b.Built&&b.Progress<=0&&tool=="Info")continue;
                var inverse=Quaternion.Inverse(CityRenderer.Facing(b.Front));
                var local=new Ray(inverse*(ray.origin-V(b.P,b.Y)),inverse*ray.direction);
                float h=b.Built?view.Library[b.Model].bounds.max.y:.35f;
                var box=new Bounds(Vector3.up*h*.5f,new Vector3(b.Width,h,b.Depth));
                if(box.IntersectRay(local,out float d)&&d<best){best=d;hit=b;}
            }
            return hit;
        }
    }
}
