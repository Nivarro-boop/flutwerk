using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;
using Button=UnityEngine.UIElements.Button;
using Application=UnityEngine.Application;

namespace Flutwerk
{
    // Grundgerüst der Oberfläche: Bausteine, Kopfzeile, Statusleiste, Hinweise und Tooltips.
    public sealed partial class Player
    {
        VisualElement home,hud,modal,markers,topLeft,topRight,left,right,advisor,toasts,tray,toolbar,status,tip;
        PanelSettings settings;
        bool menu=true,started,english;
        int graphics=2,overlayId;
        string panel="";
        double nextHud,nextSave,nextPanel,nextAdvice;
        float uiScale=1,sensitivity=1,volume=.55f;
        readonly List<byte[]> undo=new List<byte[]>();
        Task saving;
        string userRoot;
        const string Accent="45baf2",Good="6bcf73",Warn="f7c64b",Bad="f0655c";
        static readonly string[] zoneColors={"6bcf73","53a7f2","f2bd4a","b08cf0"};

        // ── Texte ────────────────────────────────────────────────────────
        string L(string de,string en)=>english?en:de;
        System.Globalization.CultureInfo Culture=>System.Globalization.CultureInfo.GetCultureInfo(english?"en-GB":"de-DE");
        string Number(double v)=>v.ToString("N0",Culture);
        string Euros(double v)=>Number(Math.Round(v))+" €";
        string Signed(double v)=>(Math.Round(v)>0?"+":"")+Euros(v);
        string StageName(int i)=>english?Town.Stages[i].en:Town.Stages[i].de;

        // ── Bausteine ────────────────────────────────────────────────────
        static void Show(VisualElement e,bool on)=>e.style.display=on?DisplayStyle.Flex:DisplayStyle.None;
        static VisualElement Box(VisualElement parent,string klass="",bool pick=true){
            var e=new VisualElement();if(!pick)e.pickingMode=PickingMode.Ignore;
            Classes(e,klass);parent.Add(e);return e;
        }
        static void Classes(VisualElement e,string list){foreach(var c in list.Split(' '))if(c!="")e.AddToClassList(c);}
        static Label Text(VisualElement parent,string title,string klass=""){
            var e=new Label(title){pickingMode=PickingMode.Ignore};Classes(e,klass);parent.Add(e);return e;
        }
        static Icon Sign(VisualElement parent,string icon,float size=22){var e=new Icon(icon,size);parent.Add(e);return e;}
        Button Btn(VisualElement parent,string label,Action action,string klass="",string help="",string icon=""){
            var b=new Button(()=>{SoundClick();action();}){text=icon==""?label:"",focusable=false};
            Classes(b,klass);parent.Add(b);
            if(icon!=""){
                var sign=Sign(b,icon,label==""?22:20);
                if(label!=""){
                    b.style.flexDirection=FlexDirection.Row;b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;
                    Text(b,label).style.marginLeft=8;
                }
            }
            if(help!="")Tip(b,()=>help);
            return b;
        }
        VisualElement tipOwner;Func<string> tipText;
        void Tip(VisualElement e,Func<string> text){
            e.RegisterCallback<PointerEnterEvent>(_=>{tipOwner=e;tipText=text;});
            void Clear(){if(tipOwner==e){tipOwner=null;tipText=null;}}
            e.RegisterCallback<PointerLeaveEvent>(_=>Clear());e.RegisterCallback<DetachFromPanelEvent>(_=>Clear());
        }
        VisualElement Header(VisualElement parent,string icon,string title,Action close){
            var h=Box(parent,"header");Sign(h,icon,24);Text(h,title,"title");
            Btn(h,"",close,"",L("Schließen (Esc)","Close (Esc)"),"close");return h;
        }
        VisualElement Content(VisualElement parent){
            var scroll=new ScrollView(ScrollViewMode.Vertical){name="scroll",horizontalScrollerVisibility=ScrollerVisibility.Hidden,mouseWheelScrollSize=60};
            parent.Add(scroll);Classes(scroll.contentContainer,"content");return scroll.contentContainer;
        }
        static Label Section(VisualElement parent,string title){
            var l=Text(parent,title,"section");if(parent.childCount==1)l.AddToClassList("first");return l;
        }
        static Label Line(VisualElement parent,string icon,string caption,string value,string tone=""){
            var row=Box(parent,"line");var name=Box(row,"caption",false);
            if(icon!="")Sign(name,icon,19);Text(name,caption);return Text(row,value,"value "+tone);
        }
        static VisualElement Bar(VisualElement parent,float fill,string color){
            var bar=Box(parent,"bar");var inner=Box(bar,"fillbar");
            inner.style.width=Length.Percent(Clamp(fill*100,0,100));inner.style.backgroundColor=ModelLibrary.ColorOf(color);return bar;
        }
        void Stepper(VisualElement parent,string icon,string caption,int value,int step,int min,int max,Func<int,string> show,Action<int> change,string help=""){
            var row=Box(parent,"line");var name=Box(row,"caption grow",false);if(icon!="")Sign(name,icon,19);Text(name,caption);
            if(help!="")Tip(row,()=>help);
            void Set(int v){change(Clamp(v,min,max));City.Refresh();City.EstimateBudget();nextHud=0;DrawPanel();DrawInspector();}
            Btn(row,"",()=>Set(value-step),"step","","minus").SetEnabled(value>min);
            Text(row,show(value),"stepvalue");
            Btn(row,"",()=>Set(value+step),"step","","plus").SetEnabled(value<max);
        }
        void Tabs(VisualElement parent,int active,Action<int> pick,params string[] names){
            var row=Box(parent,"tabs");
            for(int i=0;i<names.Length;i++){int n=i;Btn(row,names[i],()=>pick(n)).EnableInClassList("on",i==active);}
        }
        // Verlaufskurve mit Füllung und Nulllinie
        static void Chart(VisualElement parent,IReadOnlyList<float> values,string color,bool zero=true){
            var box=Box(parent,"chart");
            box.generateVisualContent+=c=>{
                var r=box.contentRect;if(values.Count<2||r.width<9)return;
                float lo=values.Min(),hi=values.Max();if(zero)lo=Min(0,lo);if(hi-lo<1)hi=lo+1;hi+=(hi-lo)*.08f;
                var pen=c.painter2D;var tone=ModelLibrary.ColorOf(color);
                Vector2 P(int i)=>new Vector2(r.width*i/(values.Count-1f),r.height-4-(values[i]-lo)/(hi-lo)*(r.height-10));
                float ground=r.height-4-(0-lo)/(hi-lo)*(r.height-10);if(!zero)ground=r.height;
                pen.fillColor=new Color(tone.r,tone.g,tone.b,.22f);pen.BeginPath();pen.MoveTo(new Vector2(0,ground));
                for(int i=0;i<values.Count;i++)pen.LineTo(P(i));
                pen.LineTo(new Vector2(r.width,ground));pen.ClosePath();pen.Fill();
                if(lo<0){pen.strokeColor=new Color(1,1,1,.25f);pen.lineWidth=1;pen.BeginPath();pen.MoveTo(new Vector2(0,ground));pen.LineTo(new Vector2(r.width,ground));pen.Stroke();}
                pen.strokeColor=tone;pen.lineWidth=2.2f;pen.lineJoin=LineJoin.Round;pen.BeginPath();pen.MoveTo(P(0));
                for(int i=1;i<values.Count;i++)pen.LineTo(P(i));pen.Stroke();
            };
        }
        // Vorschaubilder entstehen im Hintergrund. Das Feld füllt sich, sobald das Bild fertig ist.
        void Picture(VisualElement box,string model,string fallback){
            var t=view.Library.Previews.Get(model);
            if(t){box.style.backgroundImage=t;return;}
            var wait=Sign(box,fallback,34);
            box.schedule.Execute(()=>{
                var done=view.Library.Previews.Get(model);if(!done||wait.parent==null)return;
                box.style.backgroundImage=done;wait.RemoveFromHierarchy();
            }).Every(120).Until(()=>wait.parent==null);
        }

        // ── Meldungen ────────────────────────────────────────────────────
        readonly List<(VisualElement box,double until)> notes=new List<(VisualElement,double)>();
        void Notify(string msg,string icon="advice",string klass=""){
            if(toasts==null||string.IsNullOrEmpty(msg))return;
            foreach(var n in notes)if(n.box.Q<Label>().text==msg){notes.Remove(n);notes.Add((n.box,Time.unscaledTimeAsDouble+4.5));return;}
            var t=Box(toasts,"toast "+klass,false);Sign(t,icon,22);Text(t,msg);
            notes.Add((t,Time.unscaledTimeAsDouble+(klass=="event"?7:4.5)));
            if(notes.Count>4){notes[0].box.RemoveFromHierarchy();notes.RemoveAt(0);}
        }
        void Warning(string msg)=>Notify(msg,"advice","error");

        void InitUI(){
            userRoot=Application.persistentDataPath;
            if(qa)userRoot=Arg("-deltaQA");
            settings=Instantiate(Resources.Load<PanelSettings>("DeltaPanel"));
            settings.themeStyleSheet=Resources.Load<ThemeStyleSheet>("DeltaTheme");
            settings.scaleMode=PanelScaleMode.ScaleWithScreenSize;
            settings.screenMatchMode=PanelScreenMatchMode.MatchWidthOrHeight;
            var doc=gameObject.AddComponent<UIDocument>();doc.panelSettings=settings;
            ui=doc.rootVisualElement;ui.pickingMode=PickingMode.Ignore;
            Resources.Load<VisualTreeAsset>("Harbour").CloneTree(ui);
            ui.Q("layout").styleSheets.Add(Resources.Load<StyleSheet>("HarbourSkin"));
            home=ui.Q("home");hud=ui.Q("hud");modal=ui.Q("modal");markers=ui.Q("markers");topLeft=ui.Q("topleft");topRight=ui.Q("topright");
            left=ui.Q("left");right=ui.Q("right");advisor=ui.Q("advisor");toasts=ui.Q("toasts");tray=ui.Q("tray");toolbar=ui.Q("toolbar");
            status=ui.Q("status");tip=ui.Q("tip");tipHead=Text(tip,"","tiphead");tipBody=Text(tip,"");
            var dockEl=new VisualElement{name="dock",pickingMode=PickingMode.Ignore};ui.Add(dockEl);dock=dockEl;message=status;seenStage=City.Milestone;seenResult=City.Result;
            Show(tip,false);Show(modal,false);Show(left,false);Show(right,false);
            if(!qa){
                english=PlayerPrefs.GetInt("language",0)==1;graphics=Clamp(PlayerPrefs.GetInt("quality",2),0,3);
                sensitivity=PlayerPrefs.GetFloat("sensitivity",1);uiScale=PlayerPrefs.GetFloat("scale",1);
                volume=PlayerPrefs.GetFloat("volume",.55f);
            }
            ApplyOptions();BuildHud();Main();
        }
        void ApplyOptions(){
            settings.referenceResolution=new Vector2Int(RoundToInt(1600/uiScale),RoundToInt(900/uiScale));
            if(view.Quality!=graphics)view.Reset();
            view.Sky.Quality(graphics);view.Quality=graphics;
            if(qa)return;
            PlayerPrefs.SetInt("language",english?1:0);PlayerPrefs.SetInt("quality",graphics);
            PlayerPrefs.SetFloat("sensitivity",sensitivity);PlayerPrefs.SetFloat("scale",uiScale);
            PlayerPrefs.SetFloat("volume",volume);PlayerPrefs.Save();
        }

        string SlotPath(int slot)=>Path.Combine(userRoot,$"slot{slot}.fw");
        void QuickSave(int slot){try{saving=SaveStore.Write(SlotPath(slot),City.Snapshot());}catch(Exception e){Warning(e.Message);}}
        void LoadSlot(int slot){
            var p=SlotPath(slot);
            if(!File.Exists(p)){Warning(L("Kein Spielstand in Slot ","No save in slot ")+slot);return;}
            try{var loaded=SaveStore.Load(p,catalog,out var backup);ChangeCity(loaded,false,false);Notify(backup?L("Backup geladen","Backup loaded"):L("Spielstand geladen","Save loaded"),"save");}
            catch(Exception e){Warning(e.Message);}
        }
        void ChangeCity(Town next,bool fresh,bool rewind){
            City=next;view.Reset();ClearPlan();selected=0;roadSelection=0;nodeSelection=null;
            if(fresh){started=false;menu=true;}
            if(rewind)speed=0;
            seenStage=City.Milestone;seenResult=City.Result;nextHud=0;nextAdvice=0;
            DrawPanel();DrawInspector();
        }
        void OpenTab(string key){if(key=="Info"){OpenTool("Info");Panel("");}else OpenTool(key);}
        void Play(){menu=false;started=true;Show(home,false);Show(hud,true);if(speed==0)speed=lastSpeed>0?lastSpeed:1;}
        void Main(){
            menu=true;Show(home,true);Show(hud,false);Show(modal,false);
            if(start==null){start=Box(home,"menu");start.style.position=Position.Absolute;start.style.left=64;start.style.top=110;start.style.flexDirection=FlexDirection.Column;}
            start.Clear();
            Text(start,"Flutwerk","title");
            if(started)Btn(start,L("Weiterspielen","Continue"),Play,"primary");
            Btn(start,L("Neue Stadt","New city"),()=>{var t=new Town(catalog,UnityEngine.Random.Range(1,100000),0);t.Start(false,false);ChangeCity(t,true,false);Play();},"primary");
            Btn(start,L("Laden (Slot 4)","Load (slot 4)"),()=>LoadSlot(4));
            Btn(start,L("Beenden","Quit"),()=>Application.Quit());
        }
        void StageDialog(int stage){
            modal.Clear();var box=Box(modal,"dialog");
            Text(box,L("Neue Stadtstufe: ","New city stage: ")+StageName(stage),"title");
            Text(box,L("Prämie: ","Reward: ")+Euros(Town.Stages[stage].reward),"body");
            Unlocks(box,stage,160);
            Btn(box,L("Weiter","Continue"),()=>Show(modal,false),"primary");
            Show(modal,true);
        }
        void ResultDialog(){
            modal.Clear();var box=Box(modal,"dialog");
            bool won=City.Result==Outcome.Won;
            Text(box,won?L("Szenario geschafft","Scenario complete"):City.Result==Outcome.Insolvent?L("Zahlungsunfähig","Insolvent"):L("Zeit um","Time is up"),"title");
            Text(box,won?L("Die Stadt steht! Du kannst weiterbauen.","The city stands! You can keep building."):L("Bereit für eine neue Stadt?","Ready for a new city?"),"body");
            if(won)Btn(box,L("Weiterbauen","Keep building"),()=>{City.Result=Outcome.Continuing;seenResult=Outcome.Continuing;Show(modal,false);},"primary");
            Btn(box,L("Hauptmenü","Main menu"),()=>{Show(modal,false);Main();},"primary");
            Show(modal,true);
        }

        // ── Kopfzeile, Werkzeuge und Statusleiste ────────────────────────
        readonly Dictionary<string,Button> panelButtons=new Dictionary<string,Button>(),toolButtons=new Dictionary<string,Button>();
        readonly Button[] speedButtons=new Button[4];
        readonly VisualElement[] demandBars=new VisualElement[4];
        Label tipHead,tipBody,badge,stageLabel,nameLabel,clockLabel,dateLabel,skyLabel,seaLabel,cashLabel,netLabel,peopleLabel,growthLabel,moodLabel;
        VisualElement stageBar;Icon skyIcon,seaIcon,moodIcon,cashTrend,peopleTrend;
        void BuildHud(){
            topLeft.Clear();topRight.Clear();status.Clear();toolbar.Clear();panelButtons.Clear();toolButtons.Clear();tray.Clear();
            foreach(var (key,icon,de,en) in new[]{
                ("views","view","Infoansichten","Info views"),("progress","progress","Fortschritt und Aufträge","Progress and contracts"),
                ("money","money","Wirtschaft: Haushalt, Steuern, Etats, Kredite","Economy: budget, taxes, funding, loans"),("stats","stats","Statistik","Statistics"),
                ("lines","lines","Nahverkehrslinien","Transit lines"),("policy","policy","Verordnungen","Policies")}){
                var b=Btn(topLeft,"",()=>Panel(key),"round",L(de,en),icon);panelButtons[key]=b;
            }
            var bell=Btn(topRight,"",()=>Panel("advice"),"round",L("Berater: offene Probleme der Stadt","Advisor: open city issues"),"advice");
            panelButtons["advice"]=bell;badge=Text(bell,"","badge");
            Btn(topRight,"",Undo,"round",L("Letzten Bauschritt zurücknehmen, auch die Zeit läuft zurück (Strg+Z)","Rewind to before the last build step (Ctrl+Z)"),"undo");
            Btn(topRight,"",()=>SetPhoto(true),"round",L("Fotomodus (F10), Bild speichern mit F12","Photo mode (F10), F12 saves an image"),"photo");
            Btn(topRight,"",Main,"round",L("Menü","Menu"),"menu");

            Button Cell(Action act,Func<string> help,float width){
                var b=Btn(status,"",act);b.style.width=width;Tip(b,help);return b;
            }
            (Label name,Label value) Pair(VisualElement cell,string caption){
                var col=Box(cell,"stattext",false);return(Text(col,caption,"statname"),Text(col,"","statvalue"));
            }
            var stage=Cell(()=>Panel("progress"),()=>L("Stadtstufe ","City stage ")+(City.Milestone+1)+": "+StageName(City.Milestone)+(City.Milestone+1<Town.Stages.Length?"\n"+L("Nächste Stufe bei ","Next stage at ")+Number(Town.Stages[City.Milestone+1].residents)+L(" Einwohnern"," residents"):""),236);
            stageLabel=Text(stage,"","stage");var col0=Box(stage,"grow",false);nameLabel=Text(col0,"","statvalue");nameLabel.style.fontSize=17;
            stageBar=Bar(col0,0,Warn);stageBar.pickingMode=PickingMode.Ignore;stageBar=stageBar[0];stageBar.pickingMode=PickingMode.Ignore;
            var demand=Cell(()=>OpenTool("zone"),DemandTip,132);demand.style.justifyContent=Justify.Center;
            for(int i=0;i<4;i++){var slot=Box(demand,"demand",false);demandBars[i]=Box(slot,"",false);demandBars[i].style.backgroundColor=ModelLibrary.ColorOf(zoneColors[i]);}
            var time=Box(status);time.style.width=318;
            var clock=Box(time,"",false);clock.style.width=112;dateLabel=Text(clock,"","statname");clockLabel=Text(clock,"","statvalue");
            for(int i=0;i<4;i++){int n=i;
                speedButtons[i]=Btn(time,"",()=>SetSpeed(n),"time",n==0?L("Pause (Leertaste)","Pause (Space)"):L("Tempo ","Speed ")+n+L(" (Taste "," (key ")+n+")",n==0?"pause":"play"+n);
            }
            var sky=Cell(()=>Panel("tide"),()=>L("Wetter und Gezeiten: Vorhersage öffnen","Weather and tides: open forecast"),214);
            skyIcon=Sign(sky,"sun",28);var a=Pair(sky,L("WETTER","WEATHER"));skyLabel=a.value;
            seaIcon=Sign(sky,"tide",24);seaIcon.style.marginLeft=12;var s=Pair(sky,L("PEGEL","TIDE"));seaLabel=s.value;
            var cash=Cell(()=>Panel("money"),()=>City.Sandbox?L("Unbegrenztes Geld","Unlimited funds"):L("Einnahmen ","Income ")+Euros(City.Income)+L(" pro Tag\nAusgaben "," per day\nExpenses ")+Euros(City.Expenses)+L(" pro Tag"," per day"),244);
            Sign(cash,"money",28);var c1=Box(cash,"stattext",false);cashLabel=Text(c1,"","statvalue");
            var r1=Box(c1,"row",false);cashTrend=Sign(r1,"up",12);netLabel=Text(r1,"","trend");
            var pop=Cell(()=>Panel("stats"),()=>L("Einwohner. Vergleich mit gestern.","Residents, compared with yesterday."),182);
            Sign(pop,"people",28);var c2=Box(pop,"stattext",false);peopleLabel=Text(c2,"","statvalue");
            var r2=Box(c2,"row",false);peopleTrend=Sign(r2,"up",12);growthLabel=Text(r2,"","trend");
            var mood=Cell(()=>{SetLayer(overlayId==1?0:1);},()=>L("Zufriedenheit der Einwohner. Klick zeigt sie in der Stadt.","Happiness of residents. Click to show it in the city."),124);
            moodIcon=Sign(mood,"happy",28);moodLabel=Text(mood,"","statvalue");moodLabel.style.marginLeft=9;

            foreach(var t in tools){
                if(t.key=="|"){Box(toolbar,"gap");continue;}
                string key=t.key;toolButtons[key]=Btn(toolbar,"",()=>OpenTool(tool==key?"Info":key),"tool",L(t.de,t.en),t.icon);
                toolButtons[key].Q<Icon>().style.width=30;toolButtons[key].Q<Icon>().style.height=30;
            }
            OpenTool("Info");DrawPanel();DrawInspector();nextHud=nextAdvice=0;
        }
        string DemandTip(){
            string text=L("Nachfrage nach Bauland","Demand for zoned land");
            for(int i=0;i<4;i++)text+="\n"+BuildingName(Town.Zones[i].ToString())+": "+RoundToInt(City.Demand[i])+" %";
            return text;
        }
        void SetSpeed(int n){if(n>0)lastSpeed=n;speed=n;nextHud=0;}
        void SetPhoto(bool on){cinematic=on;Show(ui,!on);if(on)ClearPlan();}
        static string SkyIcon(int weather,bool night)=>weather==0?night?"moon":"sun":weather==1?"cloud":weather==2?"rain":weather==3?"storm":"snow";
        string SkyName(int w)=>english?new[]{"Clear","Clouds","Rain","Storm","Snow"}[w]:City.Skies[w];
        string SeasonName=>english?new[]{"Spring","Summer","Autumn","Winter"}[City.Season]:City.Seasons[City.Season];

        void UpdateHud(){
            double now=Time.unscaledTimeAsDouble;
            if(saving!=null&&saving.IsCompleted){
                if(saving.IsFaulted)Warning(saving.Exception.GetBaseException().Message);else Notify(L("Stadt gespeichert","City saved"),"save");
                saving=null;
            }
            for(int i=notes.Count-1;i>=0;i--)if(notes[i].until<now){notes[i].box.RemoveFromHierarchy();notes.RemoveAt(i);}
            UpdateTip();
            if(menu)return;
            if(now>nextSave&&!qa){QuickSave(0);nextSave=now+180;}
            while(City.Announcements.Count>0){
                var (de,en)=City.Announcements.Dequeue();
                Notify(L(de,en),de.Contains("Sturmflut")?"flood":de.Contains("Brand")?"fire":"progress","event");
            }
            if(City.Milestone>seenStage){seenStage=City.Milestone;StageDialog(seenStage);}
            if(City.Result!=seenResult){seenResult=City.Result;if(seenResult!=Outcome.Playing&&seenResult!=Outcome.Continuing)ResultDialog();}
            UpdateMarkers(now);
            if(now>=nextAdvice){nextAdvice=now+1;UpdateAdvisor();}
            if(now<nextHud)return;nextHud=now+.25;
            stageLabel.text=(City.Milestone+1).ToString();nameLabel.text=City.Name;
            float from=Town.Stages[City.Milestone].residents,to=City.Milestone+1<Town.Stages.Length?Town.Stages[City.Milestone+1].residents:from+1;
            stageBar.style.width=Length.Percent(Clamp01((City.People.Count-from)/(to-from))*100);
            for(int i=0;i<4;i++)demandBars[i].style.height=Length.Percent(Max(5,City.Demand[i]));
            dateLabel.text=L("Tag ","Day ")+City.Day+"  ·  "+SeasonName;
            clockLabel.text=$"{City.Hours%24:00}:{(int)(City.HourFraction*60)/5*5:00}";
            for(int i=0;i<4;i++)speedButtons[i].EnableInClassList("on",i==speed);
            skyIcon.Key=SkyIcon(City.Weather,City.Sun<=0);skyLabel.text=RoundToInt(City.Temperature)+"°";
            seaLabel.text=City.Sea.ToString("0.0",Culture)+" m";Tone(seaLabel,City.Sea>1.6f?"bad":"");
            cashLabel.text=City.Sandbox?L("Unbegrenzt","Unlimited"):Euros(City.Money);Tone(cashLabel,City.Money<0&&!City.Sandbox?"bad":"");
            cashTrend.Key=City.Balance>=0?"up":"down";netLabel.text=Signed(City.Balance)+L(" / Tag"," / day");Tone(netLabel,City.Balance>=0?"good":"bad");
            int change=City.History.Count>0?City.People.Count-City.History[City.History.Count-1]:0;
            peopleLabel.text=Number(City.People.Count);peopleTrend.Key=change>0?"up":change<0?"down":"flat";
            growthLabel.text=(change>0?"+":"")+Number(change)+L(" heute"," today");Tone(growthLabel,change>0?"good":change<0?"bad":"muted");
            moodIcon.Key=City.Happiness>=60?"happy":City.Happiness>=42?"neutral":"sad";moodLabel.text=RoundToInt(City.Happiness)+" %";
            // Während eines Mausklicks nicht neu aufbauen, sonst geht der Klick verloren.
            if(now>nextPanel&&!pointerHeld){DrawPanel();DrawInspector();}
        }
        static void Tone(VisualElement e,string tone){foreach(var c in new[]{"good","warn","bad","muted"})e.EnableInClassList(c,c==tone);}

        void UpdateTip(){
            string text=tipOwner!=null&&tipText!=null?tipText():!menu&&!overUI&&!cinematic?hint:"";
            bool wrong=tipOwner==null&&hintBad;
            if(string.IsNullOrEmpty(text)||modal.style.display==DisplayStyle.Flex&&tipOwner==null){Show(tip,false);return;}
            int cut=text.IndexOf('\n');
            tipHead.text=cut<0?text:text.Substring(0,cut);tipBody.text=cut<0?"":text.Substring(cut+1);Show(tipBody,cut>=0);
            tip.EnableInClassList("wrong",wrong);Show(tip,true);
            var at=RuntimePanelUtils.ScreenToPanel(ui.panel,new Vector2(pointer.x,Screen.height-pointer.y));
            if(qa)at=new Vector2(pointer.x/eye.pixelWidth,1-pointer.y/eye.pixelHeight)*ui.layout.size;
            float w=float.IsNaN(tip.layout.width)?200:tip.layout.width,h=float.IsNaN(tip.layout.height)?40:tip.layout.height;
            float x=at.x+20,y=at.y+20;
            if(x+w>ui.layout.width-8)x=at.x-w-12;if(y+h>ui.layout.height-8)y=at.y-h-14;
            tip.style.translate=new Translate(Max(6,x),Max(6,y));
        }

        // ── Berater: die drei wichtigsten Hinweise stehen immer rechts am Rand ──
        List<Advice> advice=new List<Advice>();
        static string AdviceIcon(string key)=>key switch{
            "fire"=>"fire","flood"=>"flood","surge"=>"storm","start"=>"road","link"=>"noroad","housing"=>"R","power"=>"energie","water"=>"wasser","sewage"=>"sewage",
            "waste"=>"muell","jobs"=>"work","labour"=>"people","debt"=>"money","money"=>"money","traffic"=>"car","dirt"=>"smoke","damage"=>"remove","line"=>"lines",_=>"advice"};
        void AdviceCard(VisualElement parent,Advice a){
            var b=Btn(parent,"",()=>Follow(a),"advice"+(a.Warning?"":" info"));
            Sign(b,AdviceIcon(a.Key),26);var body=Box(b,"body",false);
            Text(body,(english?a.English:a.Title)+(a.Count>1?"  ("+Number(a.Count)+")":""),"name");Text(body,english?a.Help:a.Action,"help");
        }
        void UpdateAdvisor(){
            advice=City.Diagnose();int n=advice.Count(a=>a.Warning);
            badge.text=n.ToString();Show(badge,n>0);
            advisor.Clear();bool free=right.style.display==DisplayStyle.None&&panel!="advice";Show(advisor,free);
            if(free&&!pointerHeld)foreach(var a in advice.Take(3))AdviceCard(advisor,a);
        }
        void Follow(Advice a){
            if(a.Place.HasValue)Focus(a.Place.Value,190);
            if(a.Tool=="road"){OpenTool("road");if(a.Choice=="Deich")roadType=Street.Deich;DrawTray();}
            else if(a.Tool=="money"||a.Tool=="policy")Panel(a.Tool,true);
            else if(a.Tool=="transit")Panel("lines",true);
            else if(a.Tool=="data"){Panel("views",true);SetLayer(6);}
            else if(a.Tool=="zone"){OpenTool("zone");if(a.Choice!="")selectedKey=a.Choice;DrawTray();}
            else if(catalog.TryGetValue(a.Choice,out var f)){OpenTool(GroupOf(f));selectedKey=f.Key;DrawTray();}
        }
        void Focus(Point p,float distance){target=Viaduct.V(p,City.Land.Height(p));destRange=distance;}

        // ── Symbole über Gebäuden mit Problemen ──────────────────────────
        sealed class Mark{public Button Box;public Icon Icon;public Lot Lot;public string Key;public Vector3 At;}
        readonly List<Mark> marks=new List<Mark>();int markCount;double nextMarks;
        static string Problem(Lot b)=>b.Fire?"fire":b.WaterDepth>.12f?"flood":!b.Linked?"noroad":!b.Built?null:!b.Supply[0]?"energie":!b.Supply[1]?"wasser":!b.Supply[2]?"sewage":!b.Supply[3]?"muell":b.Damage>50?"remove":null;
        string ProblemName(string key)=>key switch{"fire"=>L("Gebäude brennt","Building on fire"),"flood"=>L("Überflutet","Flooded"),"noroad"=>L("Kein Anschluss ans Festland","Not connected to the mainland"),
            "energie"=>L("Kein Strom","No electricity"),"wasser"=>L("Kein Trinkwasser","No drinking water"),"sewage"=>L("Abwasser staut sich","Sewage is backing up"),"muell"=>L("Müll bleibt liegen","Garbage is piling up"),_=>L("Schwer beschädigt","Badly damaged")};
        void UpdateMarkers(double now){
            if(now>=nextMarks){
                nextMarks=now+.6;var found=new List<(float d,Lot lot,string key)>();
                foreach(var b in City.Lots){var key=Problem(b);if(key!=null)found.Add((new Vector2(b.P.X-focus.x,b.P.Z-focus.z).sqrMagnitude*(key=="fire"?.05f:1),b,key));}
                found.Sort((x,y)=>x.d.CompareTo(y.d));markCount=0;
                var taken=new HashSet<(int,int)>();float cell=Max(16,range*.075f);
                foreach(var f in found){
                    if(markCount>=36)break;
                    if(!taken.Add((FloorToInt(f.lot.P.X/cell),FloorToInt(f.lot.P.Z/cell))))continue;
                    if(markCount==marks.Count){
                        var m=new Mark();m.Box=Btn(markers,"",()=>{Select(m.Lot);},"marker","","fire");m.Icon=m.Box.Q<Icon>();Tip(m.Box,()=>ProblemName(m.Key)+"\n"+BuildingName(m.Lot.Key));marks.Add(m);
                    }
                    var k=marks[markCount++];k.Lot=f.lot;k.Key=f.key;k.Icon.Key=f.key;
                    k.At=Viaduct.V(f.lot.P,f.lot.Y+(f.lot.Built?view.Library[f.lot.Model].bounds.max.y:1)+3);
                }
            }
            var size=ui.layout.size;
            for(int i=0;i<marks.Count;i++){
                bool on=i<markCount;
                if(on){
                    var p=eye.WorldToViewportPoint(marks[i].At);on=p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1;
                    if(on)marks[i].Box.style.translate=new Translate(p.x*size.x-17,(1-p.y)*size.y-17);
                }
                Show(marks[i].Box,on);
            }
        }
    }
}
