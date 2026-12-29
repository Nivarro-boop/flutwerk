using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;
using Button=UnityEngine.UIElements.Button;

namespace Flutwerk
{
    public sealed partial class Player
    {
        readonly HashSet<string> favorites=new HashSet<string>();
        int cityTab,historySpan=30;
        VisualElement dragging;
        Vector2 dragOrigin,windowOrigin;
        void MakeDraggable(VisualElement header,VisualElement window){
            if(window!=left&&window!=right)return;
            header.AddToClassList("draggable");
            header.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||e.target is Button)return;
                if(e.clickCount==2){
                    window.style.left=StyleKeyword.Null;window.style.right=StyleKeyword.Null;window.style.top=StyleKeyword.Null;
                    return;
                }
                dragOrigin=e.position;windowOrigin=window.layout.position;dragging=window;
                header.CapturePointer(e.pointerId);e.StopPropagation();
            });
            header.RegisterCallback<PointerMoveEvent>(e=>{
                if(dragging!=window||!header.HasPointerCapture(e.pointerId))return;
                var pos=windowOrigin+(Vector2)e.position-dragOrigin;
                window.style.right=StyleKeyword.Auto;
                window.style.left=Clamp(pos.x,6,Max(6,hud.layout.width-window.layout.width-6));
                window.style.top=Clamp(pos.y,70,Max(70,ui.Q("bottom").layout.y-window.layout.height-8));
            });
            header.RegisterCallback<PointerUpEvent>(e=>{
                if(dragging!=window)return;
                dragging=null;header.ReleasePointer(e.pointerId);e.StopPropagation();
            });
            header.RegisterCallback<PointerCaptureOutEvent>(_=>{if(dragging==window)dragging=null;});
        }
        void FitWindow(VisualElement window){
            if(menu||window.style.display==DisplayStyle.None||window.style.left.keyword!=StyleKeyword.Undefined||dragging==window)return;
            var bounds=window.layout;
            if(float.IsNaN(bounds.width)||bounds.width<1)return;
            if(bounds.xMax>hud.layout.width-6)window.style.left=Max(6,hud.layout.width-bounds.width-6);
            float maxY=ui.Q("bottom").layout.y-bounds.height-8;
            if(bounds.y>maxY+.5f)window.style.top=Max(70,maxY);
        }
        // Only animate opening, never the periodic data refresh.
        void Reveal(VisualElement element,float direction=1){
            float startTime=Time.unscaledTime;
            element.style.opacity=.32f;
            element.style.translate=new Translate(15*direction,5);
            element.schedule.Execute(()=>{
                float t=Clamp01((Time.unscaledTime-startTime)/.17f);
                float leftOver=(1-t)*(1-t)*(1-t);
                element.style.opacity=1-.68f*leftOver;
                element.style.translate=new Translate(15*direction*leftOver,5*leftOver);
            }).Every(12).Until(()=>Time.unscaledTime-startTime>.21f);
            element.schedule.Execute(()=>{element.style.opacity=1;element.style.translate=new Translate(0,0);}).StartingIn(208);
        }
        void ChooseBuilding(Facility f){
            if(!City.Unlocked(f.Stage))return;
            Show(modal,false);Panel("");OpenTool(GroupOf(f));selectedKey=f.Key;DrawTray();
        }
        void Catalogue(){
            ClearPlan();modal.Clear();
            var dialog=Box(modal,"catalogue");
            Header(dialog,"search",L("Gebäude suchen","Find a building"),()=>Show(modal,false));
            var content=Box(dialog,"catalogBody");
            var row=Box(content,"row");
            var input=new TextField{maxLength=48};input.AddToClassList("grow");row.Add(input);
            bool only=false;
            Button filter=null;
             
            var counter=Text(content,"","note");
            var scroll=new ScrollView(ScrollViewMode.Vertical);content.Add(scroll);
            scroll.AddToClassList("catalogScroll");
            Facility firstMatch=null;
            filter=Btn(row,L("Favoriten","Favourites"),()=>{only=!only;RenderResults();},"","","progress");
            void RenderResults(){
                scroll.Clear();firstMatch=null;
                string term=(input.value??"").Trim();
                filter.EnableInClassList("on",only);
                int hits=0;
                foreach(var f in catalog.Values.OrderByDescending(item=>favorites.Contains(item.Key))
                    .ThenByDescending(item=>City.Unlocked(item.Stage)).ThenBy(item=>item.Stage).ThenBy(item=>item.Price)){
                    bool pinned=favorites.Contains(f.Key);if(only&&!pinned)continue;
                    var (name,info)=FacilityText(f);
                    var group=ToolCaption(GroupOf(f));
                    if((name+" "+group+" "+info).IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                    hits++;bool open=City.Unlocked(f.Stage);
                    if(open&&firstMatch==null)firstMatch=f;
                    var card=Box(scroll.contentContainer,"catalogRow row");
                    var item=Btn(card,"",()=>ChooseBuilding(f),"catalogItem grow",info);
                    var image=Box(item,"catalogPicture",false);Picture(image,f.Key,GroupIcon(GroupOf(f)));
                    var caption=Box(item,"grow",false);
                    Text(caption,name,"semi");
                    Text(caption,group+"  /  "+(open?Euros(f.Upkeep)+L(" pro Tag"," per day"):L("Ab ","From ")+StageName(f.Stage)),"small muted");
                    Text(item,Euros(f.Price),City.CanPay(f.Price)?"good":"bad");
                    item.SetEnabled(open);
                    Btn(card,"",()=>{
                        if(!favorites.Add(f.Key))favorites.Remove(f.Key);
                        if(!qa){PlayerPrefs.SetString("favoriteBuildings",string.Join(",",favorites));PlayerPrefs.Save();}
                        var offset=scroll.scrollOffset;RenderResults();scroll.schedule.Execute(()=>scroll.scrollOffset=offset);
                    },"pin"+(pinned?" on":""),pinned?L("Aus Favoriten entfernen","Unpin"):L("Als Favorit merken","Pin"),"progress");
                }
                counter.text=hits+L(" Treffer   ·   Enter wählt den ersten verfügbaren Eintrag"," results   ·   Enter selects the first available building");
                if(hits==0)Text(scroll.contentContainer,only?L("Markiere Gebäude mit dem Stern, um sie hier zu sammeln.","Use the stars to pin buildings here."):L("Kein Treffer. Suche nach Name oder Kategorie.","No match. Search by name or category."),"text");
                scroll.scrollOffset=Vector2.zero;
            }
            input.RegisterValueChangedCallback(_=>RenderResults());
            input.RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Return&&firstMatch!=null){ChooseBuilding(firstMatch);e.StopPropagation();}});
            RenderResults();Show(modal,true);Reveal(dialog);input.schedule.Execute(input.Focus);
        }
        void NameQuarter(int block){
            modal.Clear();var dialog=Box(modal,"dialog");dialog.name="dialog";
            Text(dialog,L("Viertel benennen","Name district"),"title");
            Text(dialog,L("Der Name gilt für das zusammenhängende Gebiet. Ein leeres Feld entfernt den Namen.","The name applies to the connected area. Leave blank to clear it."),"text");
            var field=new TextField{maxLength=32,value=City.QuarterAt(Town.BlockCenter(block))};dialog.Add(field);
            var error=Text(dialog,"","note bad");
            void Save(){
                var before=City.Snapshot();
                if(!City.RenameQuarter(block,field.value)){error.text=L("Ungültiger Name oder Bezirk.","Invalid name or district.");return;}
                Remember(before);Show(modal,false);DrawPanel();DrawInspector();
            }
            field.RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Return){Save();e.StopPropagation();}});
            var row=Box(dialog,"row");Btn(row,L("Abbrechen","Cancel"),()=>Show(modal,false),"grow");
            Btn(row,L("Übernehmen","Apply"),Save,"primary grow");
            Show(modal,true);Reveal(dialog);field.schedule.Execute(field.Focus);
        }
        void CityLifePanel(){
            if(cityTab==0){
                Section(body,L("Immobilien","Property market"));
                Line(body,"R",L("Wohnpreis im Mittel","Average home price"),Euros(City.HousingPrice())+" / m²");
                Text(body,L("Bodenwert, Nachfrage, Gebäudestufe und Schäden verändern die Preise und damit die Wohnsteuern.","Land value, demand, building level and damage affect prices and residential tax."),"note");
                Section(body,L("Tourismus","Tourism"));
                Line(body,"people",L("Gäste pro Tag","Daily visitors"),Number(City.Visitors));
                Line(body,"money",L("Einnahmen pro Tag","Daily revenue"),Euros(City.VisitorRevenue),"good");
                Text(body,L("Attraktionen locken Gäste an. Bahnhöfe, Flughafen und aktive Linien erhöhen die Kapazität.","Attractions bring visitors. Stations, the airport and active lines expand capacity."),"note");
                foreach(var f in City.Services.Where(b=>Town.Appeal(b.Key)>0||b.Key=="airport").OrderByDescending(b=>Town.Appeal(b.Key))){
                    var item=Btn(body,"",()=>{Focus(f.P,126);Select(f);},"row cityItem");
                    Sign(item,GroupIcon(GroupOf(f.Service)));Text(item,BuildingName(f.Key),"grow");
                    Text(item,!Town.Operational(f)?L("inaktiv","offline"):f.Key=="airport"?"+1.800":f.Key=="stadion"&&City.Day%3==0?L("Spieltag","Match day"):"+"+Town.Appeal(f.Key),"small");
                }
                Btn(body,L("Gebäude suchen","Search buildings"),Catalogue,"primary","","search");
            }else if(cityTab==1){
                Btn(body,L("Bezirk malen","Paint district"),()=>OpenTool("district"),"primary","","district");
                Text(body,L("Male einen Bezirk und gib ihm hier einen Namen.","Paint a district and name it here."),"note");
                foreach(var (block,area) in Quarters()){
                    var set=new HashSet<int>(area);var plots=City.Lots.Where(b=>set.Contains(Town.BlockAt(b.P))).ToList();
                    string name=City.QuarterAt(Town.BlockCenter(block));
                    var card=Box(body,"card");string type=DistrictName((District)City.Districts[block]);
                    Text(card,name==""?type:name,"semi");
                    Text(card,type+"   ·   "+Number(plots.Sum(b=>b.Residents))+L(" Einwohner"," residents"),"note");
                    var row=Box(card,"row");
                    Btn(row,L("Zeigen","Show"),()=>Focus(Town.BlockCenter(block),236),"grow");
                    Btn(row,L("Benennen","Rename"),()=>NameQuarter(block),"grow");
                }
            }else{
                Section(body,L("Katastrophenschutz","Civil protection"));
                Line(body,"tide",L("Höchstpegel in 12 h","12 h peak"),City.PeakIn(12).ToString("0.0",Culture)+" m");
                Line(body,"fire",L("Brände","Fires"),City.Lots.Count(b=>b.Fire).ToString());
                Line(body,"flood",L("Überflutete Gebäude","Flooded buildings"),City.Lots.Count(b=>b.WaterDepth>.05f).ToString());
                Line(body,"people",L("Gefährdete Einwohner","Residents at risk"),Number(City.AtRisk),City.AtRisk>City.Sheltered?"bad":"");
                Line(body,"R",L("Belegte Schutzplätze","Shelter use"),Number(City.Sheltered)+" / "+Number(City.Beds));
                Bar(body,(float)City.Sheltered/Max(1,City.Beds),Accent);
                Text(body,L("Schulen, Schutzhalle und Stadion bieten auf sicherer Höhe Platz. Die Automatik reagiert auf Brände und auf Hochwasser bis vier Stunden im Voraus.","Schools, shelters and stadiums on high ground offer refuge. Automatic orders respond to fires and flood forecasts four hours ahead."),"note");
                Btn(body,City.AutoEvacuate?L("Automatik an","Automatic on"):L("Automatik aus","Automatic off"),()=>{
                    City.AutoEvacuate=!City.AutoEvacuate;City.RefreshRefuges(false);City.EstimateBudget();DrawPanel();
                },City.AutoEvacuate?"on":"");
                Btn(body,City.EvacuationOrdered?L("Evakuierung beenden","End evacuation"):L("Stadt für 12 h evakuieren","Evacuate city for 12 h"),()=>{
                    City.OrderEvacuation(!City.EvacuationOrdered);City.EstimateBudget();DrawPanel();
                },"danger").SetEnabled(City.EvacuationOrdered||City.Beds>0);
                if(City.EvacuationOrdered)Text(body,L("Verbleibend ","Remaining ")+(City.OrderUntil-City.Hours)+" h","warn");
                Line(body,"money",L("Schutzkosten pro Tag","Shelter cost per day"),Euros(City.Sheltered*1.25));
                Btn(body,L("Schutzhalle bauen","Build shelter"),()=>ChooseBuilding(catalog["schutzraum"]),"primary").SetEnabled(City.Unlocked(catalog["schutzraum"].Stage));
                foreach(var b in City.Lots.Where(b=>b.Fire||b.WaterDepth>.05f).Take(12))
                    Btn(body,BuildingName(b.Key)+"  ·  "+ProblemName(b.Fire?"fire":"flood"),()=>{Focus(b.P,100);Select(b);});
            }
        }

        void MoneyHistory(){
            var periods=Box(body,"row");
            foreach(int days in new[]{7,30,90})Btn(periods,days+L(" Tage"," days"),()=>{historySpan=days;DrawPanel();},"grow"+(historySpan==days?" on":""));
            void Plot(string title,List<int> list,float value,string color,string suffix=""){
                Section(body,title);
                var series=list.Skip(Max(0,list.Count-historySpan+1)).Select(v=>(float)v).ToList();
                series.Add(value);
                var row=Box(body,"row between");
                var day=Text(row,"","muted small");var amount=Text(row,"","semi");
                void Read(int i){day.text=L("Tag ","Day ")+(City.Day-series.Count+1+i);amount.text=Euros(series[i])+suffix;}
                Read(series.Count-1);
                if(series.Count<2)return;
                Chart(body,series,color,false);
                var plot=body[body.childCount-1];
                var cursor=Box(plot,"scrub",false);Show(cursor,false);
                void Sample(float x){
                    int index=RoundToInt(Clamp01(x/Max(1,plot.contentRect.width))*(series.Count-1));
                    cursor.style.left=Length.Percent(99.5f*index/(series.Count-1));Show(cursor,true);Read(index);
                }
                plot.RegisterCallback<PointerMoveEvent>(e=>Sample(e.localPosition.x));
                plot.RegisterCallback<PointerLeaveEvent>(_=>{Show(cursor,false);Read(series.Count-1);});
            }
            Text(body,City.CashHistory.Count==0?L("Ab dem ersten Tageswechsel siehst du den Verlauf.","History starts at midnight."):L("Bewege die Maus über die Kurven für Tageswerte.","Hover over a curve for daily values."),"note");
            Plot(L("Stadtkasse","Funds"),City.CashHistory,(float)City.Money,Accent);
            Plot(L("Tagessaldo","Daily balance"),City.NetHistory,(float)City.Balance,City.Balance>=0?Good:Bad);
            Plot(L("Wohnpreis","Home price"),City.PriceHistory,City.HousingPrice(),"d0a1ff"," / m²");
        }

        Vehicle ride;
        bool cockpit;
        VisualElement rideBar;
        Label rideReadout;
        Vector3 savedTarget;
        float savedYaw,savedRange,savedPitch;
        void BuildRideBar(){
            rideBar=Box(hud,"rideBar row");
            rideReadout=Text(rideBar,"","semi");
            Btn(rideBar,L("Ansicht","View"),()=>cockpit=!cockpit,"",L("Kamera wechseln (C)","Switch camera (C)"));
            Btn(rideBar,L("Weiter","Next"),()=>BeginRide(),"",L("Nächstes Fahrzeug (Tab)","Next vehicle (Tab)"));
            Btn(rideBar,"",EndRide,"step",L("Aussteigen (V)","Leave (V)"),"close");
            Show(rideBar,false);
        }
        void BeginRide(Vehicle chosen=null){
            if(chosen==null){
                var options=City.Cars.Where(c=>c.Kind<6).ToList();
                if(options.Count==0){Notify(L("Gerade ist kein Fahrzeug unterwegs.","There are no vehicles on the road."));return;}
                chosen=ride==null?options.OrderBy(c=>(Viaduct.V(c.P,c.Y)-focus).sqrMagnitude).First():options[(options.IndexOf(ride)+1)%options.Count];
            }
            if(ride==null){
                savedTarget=target;savedYaw=destYaw;savedRange=destRange;savedPitch=destPitch;
                OpenTab("Info");Select(null);SetLayer(0);
            }
            ride=chosen;Show(rideBar,true);
        }
        void EndRide(){
            if(ride==null)return;
            ride=null;Show(rideBar,false);
            target=savedTarget;destYaw=savedYaw;destRange=savedRange;destPitch=savedPitch;
            MoveCamera(1);
        }
        void FollowVehicle(float dt){
            if(!City.Cars.Contains(ride)){EndRide();Notify(L("Ziel erreicht oder Fahrt beendet.","Vehicle journey ended."));return;}
            var car=ride;
            var forward=Viaduct.V(car.Direction,0);
            float yaw=Atan2(forward.x,forward.z)*Rad2Deg;
            destYaw=azimuth+DeltaAngle(azimuth,yaw);
            target=Viaduct.V(car.P,car.Y+1.6f);
            destPitch=16;destRange=car.Kind==3?24:car.Kind==0?12:17;
            MoveCamera(dt);
            if(cockpit){
                float ahead=car.Kind==3?10.9f:car.Kind==2?5.65f:car.Kind==0?2.45f:4.55f;
                Vector3 p=target+forward*ahead+Vector3.up*(car.Kind==0?0:.93f);
                p.y=Max(p.y,City.Land.Height(p.x,p.z)+1.4f);
                var road=car.Leg.Link;
                road.At(Clamp(car.S+car.Leg.Direction*9,0,road.Length),out var y,out _);
                eye.transform.SetPositionAndRotation(p,Quaternion.LookRotation(forward+Vector3.up*(Clamp((y-car.Y)/9,-.15f,.15f)-.025f)));
            }
            rideReadout.text=car.Leg.Link.Name+"   ·   "+RoundToInt(car.Speed*3.6f)+" km/h";
        }
    }
}
