#if FLUTWERK_PREVIEW || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    // Prüfbilder und Messungen nach Liste, nur in der Vorschau-Version enthalten.
    // Aufruf: Flutwerk.exe -deltaQA <Ordner> -deltaShots <Datei>. Je Zeile ein Bild: Name;schlüssel=wert;…
    //   city=demo|fresh  map, seed, hours (Stunden vorspulen), quality, stage
    //   hour, weather    Tageszeit und Wetter        x, z, y, yaw, pitch, range  Kamera
    //   tool, key, dense, brush, mode, type, at=x:z, from=x:z   Werkzeug und Mauszeiger
    //   layer, panel, select   Infoansicht, Fenster, Grundstück      ui=1  mit Oberfläche
    //   wait  Sekunden bis zum Bild      run=1  Zeit läuft      bench=n  Bildzeit über n Bilder messen
    //   poke=version|foot|road|terrain   Kosten eines Neuaufbaus messen      hill=x:z:radius:höhe  Gelände formen
    //   stroke=x:z:x:z  mit gedrückter Maustaste ziehen, danach Rückgängig      build=x:z:x:z  Straße wie mit zwei Klicks bauen
    //   off=clouds+fog+…  Effekte abschalten, um ihre Kosten zu messen      scale=n  Innenauflösung in Prozent
    public sealed partial class EnvironmentView
    {
        public void Only(string off){
            var none=new HashSet<string>(off.Split('+'));
            cirrus.active=!none.Contains("cirrus");clouds.active=!none.Contains("clouds");clouds.shadows.Override(!none.Contains("cloudshadow"));fog.active=!none.Contains("fog");fog.enableVolumetricFog.Override(!none.Contains("volumetric"));
            ssr.active=!none.Contains("ssr");ao.active=!none.Contains("ssao");Water.enabled=!none.Contains("water");
            Sun.shadows=none.Contains("shadow")?LightShadows.None:LightShadows.Soft;
            if(profile.TryGet<Bloom>(out var bloom))bloom.active=!none.Contains("bloom");
            atmosphere.updateMode.Override(none.Contains("sky")?EnvironmentUpdateMode.OnDemand:EnvironmentUpdateMode.OnChanged);
            Root.GetComponent<MeshRenderer>().enabled=!none.Contains("ground");
        }
    }
    public sealed partial class Player
    {
        double drawCost,simCost;
        Town TestExtension(){
            var t=Town.Westkai(catalog,false);
            Debug.Log($"QA EXTENSION {t.Visitors} visitors {t.Lines.Count(l=>l.Active)} lines {t.Beds} beds");
            return t;
        }
        IEnumerator Shots(string file,RenderTexture rt,Action<RenderTexture,string> shot,Func<string,IEnumerator> composite){
            Play();
            foreach(var raw in File.ReadAllLines(file)){
                EndRide();Select(null);
                var line=raw.Trim();if(line==""||line[0]=='#')continue;
                var part=line.Split(';');var set=part.Skip(1).Select(p=>p.Split(new[]{'='},2)).Where(p=>p.Length==2).ToDictionary(p=>p[0].Trim(),p=>p[1].Trim());
                string S(string key,string other="")=>set.TryGetValue(key,out var v)?v:other;
                float F(string key,float other)=>set.TryGetValue(key,out var v)?float.Parse(v,CultureInfo.InvariantCulture):other;
                Point? P(string key){if(!set.TryGetValue(key,out var v))return null;var q=v.Split(':');return new Point(float.Parse(q[0],CultureInfo.InvariantCulture),float.Parse(q[1],CultureInfo.InvariantCulture));}
                if(set.ContainsKey("city")){
                    var town=S("city")=="kit"?TestExtension():S("city")=="west"?Town.Westkai(catalog):new Town(catalog,(int)F("seed",11),(int)F("map",0));
                    if(S("city")!="kit"&&S("city")!="west")town.Start(S("city")=="demo",false);
                    BeginCity(town);
                    for(int j=0;j<F("hours",0);j++)City.Hour(false);
                    City.Refresh();City.EstimateBudget();seenStage=City.Milestone;
                }
                if(set.ContainsKey("stage"))City.Milestone=seenStage=(int)F("stage",0);
                if(set.ContainsKey("rule")){
                    var near=P("node").Value;var spot=City.Graph.Nodes.Where(v=>v.Arms>=3).OrderBy(v=>(v.P-near).Squared).First();City.SetRule(spot,(JunctionRule)(int)F("rule",0));
                    Debug.Log($"QA NODE {part[0]} {spot.P.X:0}:{spot.P.Z:0} arms={spot.Arms} radius={spot.Radius:0.0} ring={spot.Ring:0.0} island={spot.Island:0.0}");
                }
                if(set.ContainsKey("hill")){
                    var q=S("hill").Split(':').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();bool done=true;
                    for(int j=0;j<4;j++)done&=City.Terraform(new Point(q[0],q[1]),q[2],q[3]/4);Debug.Log($"QA HILL {done} {City.Status}");
                }
                if(set.ContainsKey("lang")){english=S("lang")=="en";BuildHud();}
                if(set.ContainsKey("uiscale"))uiScale=Clamp(F("uiscale",1),.85f,1.05f);
                if(set.ContainsKey("quality")||set.ContainsKey("uiscale")){graphics=(int)F("quality",graphics);ApplyOptions();}
                menu=false;started=true;Show(home,false);Show(modal,false);Show(hud,true);
                foreach(var n in notes)n.box.RemoveFromHierarchy();notes.Clear();City.Announcements.Clear();
                bool withUi=S("ui")=="1";cinematic=!withUi;ui.style.display=withUi?DisplayStyle.Flex:DisplayStyle.None;
                view.Sky.Instant=true;speed=S("run")=="1"?1:0;
                if(set.ContainsKey("hour")){
                    int hour=(int)F("hour",12),weather=(int)F("weather",0),from=(int)F("season",0)*30;
                    for(int day=from;day<from+4000;day++){City.Hours=day*24+hour;City.Climate();if(City.Weather==weather)break;}
                    City.HourFraction=Max(.02f,F("hour",12)-hour);City.Refresh(); // Pegel und Überflutung gehören zusammen
                }
                if(set.ContainsKey("fire")){
                    var call=P("fire").Value;
                    var site=City.Homes.Where(b=>b.Residents>0||S("city")=="kit").OrderBy(b=>(b.P-call).Squared).First();
                    site.Fire=true;City.RefreshRefuges(false);
                    var station=City.Services.First(b=>b.Key=="wache");
                    City.Send(station,site,4);City.Move(F("elapsed",1.3f));
                    Debug.Log($"QA ALARM {site.P.X} {site.P.Z} fire engines {City.Cars.Count(c=>c.Kind==4)} sheltered {City.Sheltered}");
                }
                if(set.ContainsKey("clock"))City.TrafficClock=F("clock",0);
                view.Drape.Clear();view.Sky.Only(S("off"));if(!set.ContainsKey("off"))view.Sky.Quality(graphics);
                EnvironmentView.Scale=F("scale",100);
                float at=F("x",0),az=F("z",0);
                target=new Vector3(at,Max(F("y",3),City.Land.Height(at,az)),az);destYaw=F("yaw",0);destPitch=F("pitch",30);destRange=F("range",200);
                if(S("focus")=="engine"&&City.Cars.Find(c=>c.Kind==4) is Vehicle engine)
                    target=Viaduct.V(engine.P,engine.Y+1.6f);
                MoveCamera(1);MoveCamera(1);
                OpenTool(S("tool","Info"));
                if(set.ContainsKey("key"))selectedKey=S("key");
                denseMode=S("dense")=="1";brush=(int)F("brush",42);roadMode=(int)F("mode",0);roadType=(Street)(int)F("type",1);
                DrawTray();overlayId=(int)F("layer",0);ApplyLayer();if(set.ContainsKey("layer")){autoLayer=0;view.Layer=overlayId;}
                cityTab=(int)F("tab",0);moneyTab=cityTab;statTab=cityTab;
                Panel(S("panel"),true);
                if(set.ContainsKey("search")){
                    Catalogue();modal.Q<TextField>().value=S("search");
                }
                if(S("page")=="new"){Main();ChooseMap();}
                if(S("page")=="missions"){Main();Missions();}
                if(S("page")=="options"){Main();Options();}
                if(set.ContainsKey("ride")){BeginRide();cockpit=S("ride")=="cab";FollowVehicle(1);}
                if(set.ContainsKey("node")&&set.ContainsKey("rule")){
                    var near=P("node").Value;
                    SelectNode(City.Graph.Nodes.Where(n=>n.Arms>=3).OrderBy(n=>(n.P-near).Squared).First());
                }
                if(set.ContainsKey("select")){var near=P("select").Value;var lot=City.Lots.Where(b=>b.Built).OrderBy(b=>(b.P-near).Squared).FirstOrDefault();if(lot!=null)Select(lot);}
                first=P("from");var hover=P("at");overUI=!hover.HasValue;
                float until=Time.realtimeSinceStartup+F("wait",1.2f);int frames=0;
                var guard=new WaitForEndOfFrame();
                while(Time.realtimeSinceStartup<until||frames<14){
                    if(withUi||hover.HasValue){
                        clicked=pointerHeld=false;hint="";hintBad=false;view.Drape.Clear();
                        bool hidden=cinematic;cinematic=false;ShowSelection();
                        if(hover.HasValue){var h=hover.Value;var screen=eye.WorldToScreenPoint(Viaduct.V(h,City.Land.Height(h)));pointer=new Vector2(screen.x,screen.y);UseTool(h);}
                        cinematic=hidden;
                    }
                    eye.Render();frames++;yield return null;
                }
                if(set.ContainsKey("stroke")){
                    var q=S("stroke").Split(':').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
                    var from=new Point(q[0],q[1]);var to=new Point(q[2],q[3]);int lots=City.Lots.Count,steps=undo.Count;var before=City.Snapshot();float tall=City.Land.Height(to);double worst=0;
                    stroke=false;pointerHeld=true;var tick=new System.Diagnostics.Stopwatch();
                    for(int j=0;j<=40;j++){clicked=j==0;view.Drape.Clear();tick.Restart();UseTool(Point.Mix(from,to,j/40f));worst=Math.Max(worst,tick.Elapsed.TotalMilliseconds);eye.Render();yield return null;}
                    clicked=pointerHeld=stroke=false;int after=City.Lots.Count,gained=undo.Count-steps;float height=City.Land.Height(to);
                    if(set.ContainsKey("keep")){yield return guard;eye.Render();yield return composite(part[0]+"_strich");}
                    Undo();for(int j=0;j<10;j++){eye.Render();yield return null;}
                    Debug.Log($"QA STROKE {part[0]} plots {lots} -> {after} -> {City.Lots.Count}, height {tall:0.00} -> {height:0.00} -> {City.Land.Height(to):0.00}, undo steps {gained}, city as before {before.SequenceEqual(City.Snapshot())}, worst frame of the tool {worst:0.0} ms");
                }
                if(set.ContainsKey("build")){
                    var q=S("build").Split(':').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();int roads=City.Roads.Count;
                    var tick=new System.Diagnostics.Stopwatch();var spent=new List<string>();Cost.Parts.Clear();
                    for(int j=0;j<14;j++){
                        var p=j<6?new Point(q[0],q[1]):new Point(q[2],q[3]);clicked=j==4||j==10;pointerHeld=clicked;view.Drape.Clear();
                        tick.Restart();UseTool(p);double use=tick.Elapsed.TotalMilliseconds;yield return null;
                        if(j>8&&j<13)spent.Add($"{use:0.0}+{drawCost:0.0}");eye.Render();
                    }
                    clicked=pointerHeld=false;
                    Debug.Log($"QA BUILD {part[0]} roads {roads} -> {City.Roads.Count} {City.Status}, tool+view per frame around the click: {string.Join(" ",spent)} ms | "+string.Join(" ",Cost.Parts.Select(v=>$"{v.Key}={v.Value:0.0}")));
                }
                if(set.ContainsKey("acts")){
                    // Was ein Bauschritt auf der Seite der Simulation kostet
                    string Time(string name,Action run){
                        var list=new List<double>();for(int j=0;j<11;j++){var tick=System.Diagnostics.Stopwatch.StartNew();run();list.Add(tick.Elapsed.TotalMilliseconds);}
                        list.Sort();return $"{name}={list[5]:0.0}";
                    }
                    Debug.Log($"QA ACTS {part[0]} "+string.Join(" ",new[]{Time("Snapshot",()=>City.Snapshot()),Time("Graph",()=>City.Graph.Rebuild(City.Roads)),Time("Rebuild",()=>City.Rebuild()),
                        Time("Refresh",()=>City.Refresh()),Time("Budget",()=>City.EstimateBudget()),Time("Plan",()=>City.Plan(new Point(600,-500),new Point(645,-500),new Point(690,-500),Street.Strasse))})+$" ms cars={City.Cars.Count}");
                }
                if(set.ContainsKey("poke")){
                    var cost=new List<double>();var hours=new List<double>();Cost.Parts.Clear();
                    for(int j=0;j<12;j++){
                        foreach(var what in S("poke").Split('+')){
                            if(what=="foot")City.Footprints++;if(what=="road")City.RoadVersion++;if(what=="terrain"){City.Land.Sculpt(new Brush{At=new Point(F("x",0),F("z",0)),Radius=48,Height=j%2==0?3:-3});City.TerrainVersion++;}
                            if(what=="hour"){var tick=System.Diagnostics.Stopwatch.StartNew();City.Hour();hours.Add(tick.Elapsed.TotalMilliseconds);}
                        }
                        if(S("poke")!="hour")City.Version++;yield return null;cost.Add(drawCost);eye.Render();yield return null;
                    }
                    cost.Sort();Debug.Log($"QA POKE {part[0]} {S("poke")} median={cost[cost.Count/2]:0.0} ms max={cost[cost.Count-1]:0.0} ms "+string.Join(" ",Cost.Parts.Select(v=>$"{v.Key}={v.Value/cost.Count:0.0}"))+
                        (hours.Count>0?$" hour average={hours.Average():0.0} max={hours.Max():0.0}":""));
                }
                if(set.ContainsKey("bench")){
                    Application.targetFrameRate=(int)F("cap",-1);Debug.Log($"QA SPAN {part[0]} {DateTimeOffset.Now.ToUnixTimeMilliseconds()}");for(int j=0;j<30;j++){eye.Render();FrameTimingManager.CaptureFrameTimings();yield return null;}
                    int n=(int)F("bench",120);double draw=0,render=0,worst=0,sim=0,peak=0;var clock=System.Diagnostics.Stopwatch.StartNew();double last=0;
                    var timing=new FrameTiming[1];double gpu=0,main=0,thread=0;int samples=0;
                    for(int j=0;j<n;j++){
                        var watch=System.Diagnostics.Stopwatch.StartNew();eye.Render();render+=watch.Elapsed.TotalMilliseconds;draw+=drawCost;if(speed>0){sim+=simCost;peak=Math.Max(peak,simCost);}
                        FrameTimingManager.CaptureFrameTimings();yield return null;
                        double now=clock.Elapsed.TotalMilliseconds;worst=Math.Max(worst,now-last);last=now;
                        if(FrameTimingManager.GetLatestTimings(1,timing)>0){gpu+=timing[0].gpuFrameTime;main+=timing[0].cpuMainThreadFrameTime;thread+=timing[0].cpuRenderThreadFrameTime;samples++;}
                    }
                    double total=clock.Elapsed.TotalMilliseconds;samples=Math.Max(1,samples);
                    Debug.Log($"QA BENCH {part[0]} {rt.width}x{rt.height} q={graphics} fps={n*1000/total:0} frame={total/n:0.0} worst={worst:0.0} draw={draw/n:0.0} sim={sim/n:0.00}/{peak:0.0} camera={render/n:0.0} main={main/samples:0.0} renderthread={thread/samples:0.0} gpu={gpu/samples:0.0} ms lots={City.Lots.Count} people={City.People.Count} cars={City.Cars.Count}");
                }
                yield return guard;eye.Render();
                if(withUi)yield return composite(part[0]);else shot(rt,part[0]);
                Debug.Log($"QA SHOT {part[0]} hour={City.Hours%24} weather={City.Weather} people={view.Life.People}");
            }
        }
    }
}
#endif
