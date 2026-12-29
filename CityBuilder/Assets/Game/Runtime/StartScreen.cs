using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    public sealed partial class Player
    {
        VisualElement page;
        Label menuNote,exitLabel;
        readonly System.Collections.Generic.Dictionary<(int map,int seed),Texture2D> previews=new();
        readonly int[] mapSeeds={11,63,907,144};
        int mapChoice;
        bool guideCompact;
        readonly System.Collections.Generic.Dictionary<string,Button> navigation=new();
        int LatestSlot(){
            int latest=-1;var stamp=DateTime.MinValue;
            for(int i=0;i<=4;i++){
                string path=ReadSlot(i,out bool legacy);
                if(!File.Exists(path))path+=".bak";
                if(!File.Exists(path))continue;
                try{
                    var time=File.GetLastWriteTimeUtc(path);
                    if(time<=stamp)continue;
                    SaveStore.Header(path,!legacy);
                    latest=i;stamp=time;
                }catch(Exception){continue;}
            }
            return latest;
        }
        string cityTitle="Marschhafen";
        string MapName(int i)=>(english?new[]{"Marsh harbour","Twin rivers","Lake country","Storm bay"}:
            new[]{"Marschhafen","Zweistromland","Seenplatte","Sturmbucht"})[i];

        void Main(){
            EndRide();menu=true;Show(home,true);Show(hud,false);Show(modal,false);view.Drape.Clear();
            home.Clear();navigation.Clear();start=Box(home);start.name="rail";page=null;
            Text(start,L("KÜSTENREGION   /   A 7","COASTAL REGION   /   A 7"),"eyebrow");
            Text(start,"FLUTWERK","logo");
            Text(start,L("Städtebau zwischen Ebbe und Flut","Build a city with the tides"),"sub");
            void Nav(string title,Action act,string icon,string style=""){
                var b=Btn(start,"",act,"nav "+style);Sign(b,icon,23);Text(b,title);navigation[icon]=b;
            }
            int latest=started?-1:LatestSlot();
            if(started)Nav(L("Weiterspielen","Resume"),Play,"play1","primary");
            else if(latest>=0)Nav(L("Letzten Stand laden","Continue last save"),()=>LoadSlot(latest),"play1","primary");
            Nav(L("Neue Stadt","New city"),ChooseMap,"zone",started||latest>=0?"":"primary");
            Nav(L("Szenarien","Scenarios"),Missions,"progress");
            Nav(L("Spielstände","Saved cities"),Slots,"save");
            Nav(L("Einstellungen","Settings"),Options,"policy");
            Nav(L("Beenden","Quit"),()=>Application.Quit(),"close");
            Box(start,"grow",false);
            menuNote=Text(start,started?City.Name+"   /   "+Number(City.People.Count)+L(" Einwohner"," residents"):
                L("A 7   •   Anschluss Marschhafen","A 7   •   Marsh Harbour interchange"),"note");
            menuNote.enableRichText=false;
            Text(start,started?L("Esc   Zurück zur Stadt","Esc   Back to city"):L("F1   Steuerung im Spiel","F1   In-game controls"),"small muted");
        }
        VisualElement Page(string title,string icon){
            foreach(var entry in navigation){
                entry.Value.RemoveFromClassList("primary");
                entry.Value.EnableInClassList("on",entry.Key==icon);
            }
            page?.RemoveFromHierarchy();page=Box(home);page.name="page";
            Header(page,icon,title,Main);Reveal(page);
            return Content(page);
        }
        // Bild genau des Geländes, auf dem gespielt wird. Szenarien haben eigene Landschaften.
        Texture2D MapImage(int map,int seed){
            if(previews.TryGetValue((map,seed),out var known)&&known)return known;
            var land=new Landscape(seed,map);
            const int w=276,h=210;
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var colors=new Color32[w*h];
            var sea=ModelLibrary.ColorOf("22627c");var shore=ModelLibrary.ColorOf("5bb3ba");
            var grass=ModelLibrary.ColorOf("85a575");var high=ModelLibrary.ColorOf("d5bd8c");
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                float x=(i+.5f)*2048/w-1024,z=(j+.5f)*2048/h-1024;
                float y=land.Height(x,z);
                Color c=y<.7f?Color.Lerp(sea,shore,InverseLerp(-6,1,y)):
                    Color.Lerp(grass,high,InverseLerp(6,82,y))*Clamp(.97f+(land.Height(x-7,z+5)-y)*.107f,.53f,1.31f);
                if(Abs(z+600)<7||Abs(x+336)<6&&z>=-600&&z<-384)c=Color.white;
                float radius=new Vector2(x+336,z+384).magnitude;
                if(radius<43)c=radius<28?ModelLibrary.ColorOf("ffb64d"):Color.white;
                colors[i+j*w]=c;
            }
            t.SetPixels32(colors);t.Apply(false,true);return previews[(map,seed)]=t;
        }
        void ChooseMap(){
            var box=Page(L("Neue Stadt","New city"),"zone");
            var row=Box(box,"maps");
            for(int i=0;i<4;i++){
                int k=i;
                var card=Btn(row,"",()=>{if(cityTitle==MapName(mapChoice))cityTitle=MapName(k);mapChoice=k;ChooseMap();},"map"+(mapChoice==i?" on":""));
                Box(card,"picture",false).style.backgroundImage=MapImage(i,mapSeeds[i]);
                Text(card,MapName(i),"name");
                Text(card,(english?new[]{"Wide, flat banks","An island by the river","A sheltered lake","Deep coastal inlet"}:
                    new[]{"Breite, flache Ufer","Insel am Fluss","Geschützter Binnensee","Tiefe Meeresbucht"})[i],"help");
            }
            var field=Box(box,"field");Text(field,L("Stadtname","City name"));
            var input=new TextField{value=cityTitle,maxLength=36};input.AddToClassList("grow");field.Add(input);
            input.RegisterValueChangedCallback(e=>cityTitle=e.newValue);
            Section(box,L("Dein erster Anschluss","Your first connection"));
            Text(box,L("Starte am gelben Ring. Ziehe eine Straße ins Land und baue ein Kraftwerk, einen Brunnen und einen Klärteich. Weise anschließend Bauland zum Wohnen aus.",
                "Start at the gold ring. Build a street inland, then provide power, water and sewage treatment before zoning homes."),"text");
            Line(box,"money",L("Startkapital","Starting funds"),Euros(130000),"good");
            Btn(box,L("Stadt gründen","Found city"),()=>{
                var t=new Town(catalog,mapSeeds[mapChoice],mapChoice){Name=CleanTitle()};
                t.Start(false,false);BeginCity(t);
            },"primary");
            Section(box,L("Ohne Geldlimit","Unlimited funds"));
            Text(box,L("Baue frei auf der gewählten Karte oder entdecke Westkai mit Hafenviertel, Flughafen und zwei Bahnlinien.",
                "Build freely on the selected map or explore Westkai with its port district, airport and two rail lines."),"note");
            var choices=Box(box,"row");
            Btn(choices,L("Freies Bauen","Free build"),()=>{
                var t=new Town(catalog,mapSeeds[mapChoice],mapChoice){Name=CleanTitle()};
                t.Start(false,true);BeginCity(t);
            },"grow","","zone");
            Btn(choices,L("Westkai erkunden","Explore Westkai"),ExploreWestkai,"grow","","people");
        }
        void ExploreWestkai(){
            ChangeCity(Town.Westkai(catalog),true,false);
            speed=lastSpeed=1;Play();
            target=new Vector3(-350,6,-76);destRange=344;destPitch=38;destYaw=-24;MoveCamera(1);
            Notify(L("Willkommen in Westkai! Mit V fährst du mit. Unter Stadt findest du die Viertel.",
                "Welcome to Westkai! Press V to follow traffic. Open City for neighborhoods."),"people");
        }
        string CleanTitle(){
            string name=cityTitle.Trim().Replace("<","").Replace(">","");
            return name.Length==0?MapName(mapChoice):name;
        }
        void Missions(){
            var box=Page(L("Szenarien","Scenarios"),"progress");
            foreach(var mission in Campaign.All){
                var b=Btn(box,"",()=>BeginCity(mission.Create(catalog,english?mission.English:mission.Name)),"mission");
                var image=Box(b,"missionMap",false);image.style.backgroundImage=MapImage(mission.Map,mission.Seed);
                var info=Box(b,"grow",false);
                Text(info,L(mission.Name,mission.English),"semi");
                Text(info,L(mission.Description,mission.Summary),"note");
                Text(info,Euros(mission.Funds)+"   /   "+mission.Days+L(" Tage"," days"),"good");
            }
        }
        void BeginCity(Town t){
            ChangeCity(t,true,false);
            speed=lastSpeed=1;Play();
            OpenTool("road");
        }
        void StartAdvice(){
            var box=Box(advisor,"startGuide");
            var u=City.Utilities;
            bool plots=City.Lots.Any(b=>b.Home&&b.Linked);
            bool supplied(int i)=>u.Capacity[i]>u.Need[i]+2;
            var steps=new (bool done,string de,string en,string icon,Action select)[]{
                (City.HasAccess,"Straße an die A 7 anschließen","Connect to the A 7","road",()=>{
                    if(!City.HasAccess)FrameCity();roadMode=0;roadType=Street.Strasse;OpenTool("road");
                }),
                (supplied(0),"Strom erzeugen","Generate power","energie",()=>ChooseFacility("wind")),
                (supplied(1),"Trinkwasser liefern","Supply drinking water","wasser",()=>ChooseFacility("brunnen")),
                (supplied(2),"Abwasser klären","Treat sewage","sewage",()=>ChooseFacility("sicker")),
                (plots,"Wohngebiet ausweisen","Zone homes","R",()=>{denseMode=false;OpenTool("zone");selectedKey="R";DrawTray();})
            };
            void ChooseFacility(string key){OpenTool(GroupOf(catalog[key]));selectedKey=key;DrawTray();}
            int step=Array.FindIndex(steps,x=>!x.done);
            int complete=steps.Count(x=>x.done);
            var heading=Box(box,"row between");
            Text(heading,L("STADTGRÜNDUNG","FOUNDING A CITY")+"    "+complete+" / 5","eyebrow");
            Btn(heading,"",()=>{guideCompact=!guideCompact;nextAdvice=0;},"fold",
                guideCompact?L("Alle Schritte","All steps"):L("Nur nächster Schritt","Next step only"),guideCompact?"plus":"minus");
            Bar(box,complete/(float)steps.Length,"53d6be").AddToClassList("guideProgress");
            for(int i=0;i<steps.Length;i++){
                if(guideCompact&&i!=step)continue;
                var item=steps[i];
                var b=Btn(box,"",item.select,"guideItem"+(item.done?" done":step==i?" next":""));
                Sign(b,item.icon,18);Text(b,L(item.de,item.en),"grow");Text(b,item.done?L("OK","OK"):(i+1).ToString(),"small");
            }
            string hint=step switch{
                0=>L("Gelben Ring anklicken, dann etwa 250 m ins freie Land bauen.","Click the gold ring, then extend the road about 250 m inland."),
                1=>L("Ein Windrad genügt zum Start. Strom und Wasser fließen entlang deiner Straßen.","Start with one turbine. Roads include power lines and pipes."),
                2=>L("Setze einen Brunnen an dieselbe Straße.","Place a well on the same road."),
                3=>L("Baue den Klärteich mit Abstand zu Wohnhäusern.","Keep the sewage pond away from homes."),
                4=>L("Male mit der Maus entlang der freien Straßenseite.","Paint along the free side of the street."),
                _=>speed==0?L("Starte die Zeit mit der Leertaste.","Press Space to resume time."):
                    L("Die ersten Häuser entstehen in wenigen Spielstunden.","The first homes take a few in-game hours.")
            };
            if(!guideCompact||step<0)Text(box,hint,"note");
        }
        void FrameCity(){
            EndRide();
            if(!City.HasAccess){
                target=focus=new Vector3(-269,4,-350);
                range=destRange=540;pitch=destPitch=59;azimuth=destYaw=-79;
            }else{
                var lot=City.Lots.FirstOrDefault(b=>b.Home);
                var p=lot?.P??Town.Gateway;
                target=focus=Viaduct.V(p,City.Land.Height(p));
                range=destRange=385;pitch=destPitch=46;azimuth=destYaw=-30;
            }
            MoveCamera(1);
        }
        void Slots(){
            var box=Page(L("Spielstände","Saved cities"),"save");
            for(int i=0;i<=4;i++){
                int index=i;
                string path=ReadSlot(i,out bool legacy);
                bool present=File.Exists(path)||File.Exists(path+".bak");
                var row=Box(box,"slot row");var info=Box(row,"grow");
                Text(info,i==0?L("Automatisch","Autosave"):i==4?L("Schnellspeicherung","Quick save"):L("Stadt ","City ")+i,"semi");
                string title=L("Leer","Empty");
                if(present)try{
                    var h=SaveStore.Header(File.Exists(path)?path:path+".bak",!legacy);
                    title=(legacy?L("Altstand  /  ","Legacy  /  "):"")+h.name+L("    /    Tag ","    /    Day ")+h.day+"    /    "+Euros(h.cash);
                }catch(Exception){title=L("Fehler beim Lesen. Beim Laden wird die Sicherung geprüft.","Unreadable file. Loading will check the backup.");}
                Text(info,title,"note").enableRichText=false;
                if(started&&i!=0){
                    bool confirmed=!present;Button save=null;
                    save=Btn(row,L("Speichern","Save"),()=>{
                        if(!confirmed){confirmed=true;save.text=L("Überschreiben?","Overwrite?");return;}
                        QuickSave(index);Play();
                    });
                }
                Btn(row,L("Laden","Load"),()=>LoadSlot(index),"primary").SetEnabled(present);
            }
            if(Application.platform==RuntimePlatform.WindowsPlayer)Text(box,L("Neue Speicherstände sind an dein Windows-Profil gebunden. Alte Dateien bleiben beim Umstieg erhalten.","New saves are bound to your Windows profile. Legacy files are preserved."),"note");
            Text(box,L("Alle drei Minuten wird automatisch gespeichert. F5 und F9 verwenden den Schnellslot.",
                "Autosaves run every three minutes. F5 and F9 use the quick slot."),"note");
        }
        void Options(){
            var box=Page(L("Einstellungen","Settings"),"policy");
            Section(box,L("Grafik","Graphics"));
            var row=Box(box,"row");
            for(int i=0;i<4;i++){
                int level=i;
                Btn(row,(english?new[]{"Low","Medium","High","Ultra"}:new[]{"Niedrig","Mittel","Hoch","Ultra"})[i],
                    ()=>{graphics=level;ApplyOptions();Options();},graphics==i?"on":"");
            }
            Section(box,L("Bilder pro Sekunde","Frames per second"));
            var rates=Box(box,"row");
            foreach(var (rate,name) in new[]{(30,L("30 Sparsam","30 Economy")),(60,L("60 Normal","60 Normal")),(100,L("100 Flüssig","100 Smooth"))})
                Btn(rates,name,()=>{frameRate=rate;ApplyOptions();Options();},frameRate==rate?"on":"");
            void Setting(string name,float from,float to,float current,Action<float> change){
                var field=Box(box,"field");Text(field,name);
                var slider=new Slider(from,to){value=current};slider.AddToClassList("grow");field.Add(slider);
                var readout=Text(field,RoundToInt(current*100)+" %","settingValue");
                slider.RegisterValueChangedCallback(e=>{
                    change(e.newValue);
                    readout.text=RoundToInt(e.newValue*100)+" %";
                    ApplyOptions();
                });
            }
            Setting(L("Oberflächengröße","Interface scale"),.85f,1.05f,uiScale,v=>uiScale=v);
            Setting(L("Lautstärke","Volume"),0,1,volume,v=>volume=v);
            Setting(L("Kameratempo","Camera speed"),.4f,2,sensitivity,v=>sensitivity=v);
            Section(box,L("Sprache","Language"));
            Btn(box,english?"Deutsch":"English",()=>{
                bool defaultName=cityTitle==MapName(mapChoice);
                english=!english;if(defaultName)cityTitle=MapName(mapChoice);
                ApplyOptions();BuildHud();Main();Options();
            });
            Section(box,L("Steuerung","Controls"));
            var keys=Box(box,"row between");
            var cameraKeys=Box(keys,"keyColumn");
            var buildKeys=Box(keys,"keyColumn");
            Line(cameraKeys,"",L("Kamera bewegen","Move camera"),"W A S D","shortcut");
            Line(cameraKeys,"",L("Drehen","Rotate"),"Q / E","shortcut");
            Line(cameraKeys,"",L("Zoomen","Zoom"),L("Mausrad","Wheel"),"shortcut");
            Line(cameraKeys,"",L("Stadtkarte","City map"),"M","shortcut");
            Line(buildKeys,"",L("Straßen / Bauland / Abriss","Roads / Zones / Demolish"),"R / B / X","shortcut");
            Line(buildKeys,"",L("Rückgängig","Undo"),L("Strg + Z","Ctrl + Z"),"shortcut");
            Line(buildKeys,"",L("Pause / Weiter","Pause / Resume"),L("Leertaste","Space"),"shortcut");
            Line(buildKeys,"",L("Alle Tasten im Spiel","All in-game shortcuts"),"F1","shortcut");
        }
    }
}
