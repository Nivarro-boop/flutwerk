using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;
using static Flutwerk.Viaduct;
using Application=UnityEngine.Application;

namespace Flutwerk
{
    public sealed partial class Player:MonoBehaviour
    {
        [NonSerialized] public Town City;
        Dictionary<string,Facility> catalog;
        CityRenderer view;
        Camera eye;
        Vector3 focus=new Vector3(15,1,16),target;
        float range=370,azimuth=-52,pitch=32;
        float destRange,destYaw,destPitch;
        int frameRate=60; // Bilder je Sekunde in der Stadt, einstellbar
        int speed=1;
        string tool="Info";
        bool clicked,pointerHeld;
#if FLUTWERK_PREVIEW || UNITY_EDITOR
        bool qa;
        string qaDirectory;
#else
        readonly bool qa=false;
#endif
        bool DialogOpen=>modal!=null&&modal.style.display==DisplayStyle.Flex;
        Vector2 pointer;
        int lastSpeed=1,seenStage=-1;
        float turned;
        Outcome seenResult=Outcome.Playing;
        VisualElement dock,message,start;
        Material ghostPaint;
        Mesh marker;
        bool cinematic,overUI,orbiting;
        VisualElement ui;

#if FLUTWERK_PREVIEW || UNITY_EDITOR
        static string Arg(string flag){
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,flag);
            return i>=0&&i+1<args.Length?args[i+1]:null;
        }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(!FindAnyObjectByType<Player>())new GameObject("Flutwerk").AddComponent<Player>();
        }
        void Start(){
            Application.targetFrameRate=60;QualitySettings.vSyncCount=0;
            eye=new GameObject("Stadtkamera").AddComponent<Camera>();
            eye.gameObject.tag="MainCamera";eye.gameObject.AddComponent<AudioListener>();
            eye.fieldOfView=49;eye.nearClipPlane=.48f;eye.farClipPlane=30000; // Das Meer soll bis zum Horizont reichen, sonst bleibt dort ein heller Streifen.
            catalog=Facility.Read(Resources.Load<TextAsset>("Services").text);
            City=new Town(catalog);City.Start(true,false);
            var thumbs=new HashSet<string>(catalog.Keys);
            foreach(char zone in Town.Zones)foreach(bool dense in new[]{true,false})thumbs.Add(ZonePicture(zone.ToString(),dense));
            view=new CityRenderer(eye,Resources.Load<TextAsset>("Delta").bytes,thumbs);
            target=focus;destRange=range;destPitch=pitch;destYaw=azimuth;
            MoveCamera(1);
#if FLUTWERK_PREVIEW || UNITY_EDITOR
            qaDirectory=Arg("-deltaQA");qa=qaDirectory!=null;
#endif
            InitUI();InitSound();
            Debug.Log("FLUTWERK_READY "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+" "+City.People.Count);
#if FLUTWERK_PREVIEW || UNITY_EDITOR
            if(qa)StartCoroutine(Capture());
#endif
        }
#if FLUTWERK_PREVIEW || UNITY_EDITOR
        System.Collections.IEnumerator Capture(){
            string dir=qaDirectory;Directory.CreateDirectory(dir);
            var size=(Arg("-deltaSize")??"1440x810").Split('x');int w=int.Parse(size[0]),h=int.Parse(size[1]);
            var targetRT=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var hudRT=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            eye.targetTexture=targetRT;eye.enabled=false;settings.targetTexture=hudRT;settings.clearColor=true;settings.colorClearValue=Color.clear;
            Application.runInBackground=true;
            void Shot(RenderTexture rt,string name){
                var old=RenderTexture.active;RenderTexture.active=rt;
                var image=new Texture2D(w,h,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG());Destroy(image);
            }
            // Hidden players have no presented swap chain. Capture the two real
            // render targets after UI Toolkit has rendered its premultiplied panel.
            System.Collections.IEnumerator ScreenShot(string name){
                eye.Render();yield return new WaitForEndOfFrame();
                var old=RenderTexture.active;
                var frame=new Texture2D(w,h,TextureFormat.RGBA32,false);
                var rect=new Rect(0,0,w,h);
                RenderTexture.active=targetRT;frame.ReadPixels(rect,0,0);
                var city=frame.GetPixels32();
                RenderTexture.active=hudRT;frame.ReadPixels(rect,0,0);
                var panelPixels=frame.GetPixels32();RenderTexture.active=old;
                for(int i=0;i<city.Length;i++){
                    var fg=panelPixels[i];var bg=city[i];
                    int a=255-fg.a;
                    city[i]=new Color32((byte)Min(255,fg.r+bg.r*a/255),(byte)Min(255,fg.g+bg.g*a/255),
                        (byte)Min(255,fg.b+bg.b*a/255),255);
                }
                frame.SetPixels32(city);frame.Apply();
                File.WriteAllBytes(Path.Combine(dir,name+".png"),frame.EncodeToPNG());Destroy(frame);
            }
            cinematic=true;ui.style.display=DisplayStyle.None;speed=0;
            for(int i=0;i<40;i++){eye.Render();yield return null;}
            var end=new WaitForEndOfFrame();
            for(int i=0;i<5&&Arg("-deltaShots")==null;i++){
                if(i==1){destRange=161;destPitch=15;destYaw=-27;target=new Vector3(0,7,0);}
                if(i==2){destRange=470;destPitch=41;destYaw=32;target=new Vector3(-122,3,-58);ui.style.display=DisplayStyle.Flex;cinematic=false;Play();}
                if(i==3){roadMode=3;OpenTab("road");Panel("help");}
                if(i==4){Main();}
                MoveCamera(1);
                for(int j=0;j<20;j++){eye.Render();yield return null;}
                yield return end;
                eye.Render();
                Debug.Log($"QA FRAME {i} {eye.transform.position} {eye.transform.forward} target={targetRT.IsCreated()} pipeline={UnityEngine.Rendering.RenderPipelineManager.currentPipeline} camera={eye.pixelWidth} layout={dock.worldBound} panel={home.worldBound} buttons={dock.childCount}");
                Shot(targetRT,"Delta"+i);
                if(i>=2)Shot(hudRT,"HUD"+i);
                if(i==3){
                    yield return ScreenShot("Hilfe");
                    OpenTool("Info");Panel("map");
                    for(int j=0;j<10;j++){eye.Render();yield return null;}
                    yield return ScreenShot("Stadtkarte");
                    var before=target;float zoom=destRange;
                    JumpToMap(new Vector2(.25f,.75f));
                    if(target.x!=-512||target.z!=-512)throw new InvalidOperationException("Map coordinates");
                    target=before;destRange=zoom;
                    Debug.Log("FLUTWERK_MAP_OK");
                    Panel("");
                }
            }
            if(Arg("-deltaShots") is string list){
                yield return Shots(list,targetRT,Shot,ScreenShot);
                Debug.Log("FLUTWERK_SHOTS_OK");Application.Quit();yield break;
            }
            yield return Scenes(targetRT,Shot);
            Play();speed=1;
            double begin=Time.realtimeSinceStartupAsDouble;
            for(int j=0;j<150;j++){eye.Render();yield return null;}
            Debug.Log("FLUTWERK_QA fps="+150/(Time.realtimeSinceStartupAsDouble-begin)+" pop="+City.People.Count+" arrivals="+City.Arrivals);
            Main();Options();
            for(int j=0;j<8;j++){eye.Render();yield return null;}
            yield return ScreenShot("Optionen");
            ChooseMap();
            for(int j=0;j<12;j++){eye.Render();yield return null;}
            Shot(hudRT,"Karten");yield return ScreenShot("Gruendung");
            var fresh=new Town(catalog,11,0);fresh.Start(false,false);BeginCity(fresh);speed=0;
            view.Sky.Instant=true;
            for(int j=0;j<28;j++){view.Drape.Clear();ShowSelection();eye.Render();yield return null;}
            Shot(targetRT,"Start");Shot(hudRT,"StartUI");yield return ScreenShot("Anschluss");
            guideCompact=true;UpdateAdvisor();
            for(int j=0;j<6;j++){eye.Render();yield return null;}
            yield return ScreenShot("Kompakt");
            guideCompact=false;UpdateAdvisor();
            Debug.Log("FW_PICK "+(ui.panel.Pick(ui.layout.size*.5f)?.name??"clear")+" "+ui.panel.Pick(ui.layout.size*.5f)?.GetType().Name);
            OpenTool("Info");view.Drape.Clear();cinematic=true;Show(ui,false);
            target=new Vector3(-336,6,-600);destPitch=45;destYaw=27;destRange=380;
            for(int j=0;j<22;j++){MoveCamera(1);City.Move(.04f);eye.Render();yield return null;}
            Shot(targetRT,"A7");
            target=new Vector3(-554,9,-607);destPitch=8;destYaw=89;destRange=42;
            for(int j=0;j<22;j++){MoveCamera(1);City.Move(.04f);eye.Render();yield return null;}
            Shot(targetRT,"A7Strasse");
            var spine=City.Plan(Town.Gateway,new Point(-336,-244),new Point(-336,-104),Street.Strasse);
            if(!City.AddRoad(spine))throw new InvalidOperationException(City.Status);
            City.Milestone=seenStage=2;
            foreach(var item in new[]{("heizkraft",60f,1),("wind",125f,1),("brunnen",150f,1),("sicker",196f,1)}){
                var lot=City.Proposal(spine,item.Item2,item.Item3,item.Item1,false,out var error);
                if(error!=null||!City.Insert(lot))throw new InvalidOperationException(error??City.Status);
            }
            City.Zone(new Point(-317,-201),"R",false,65);
            for(int j=0;j<42;j++)City.Hour(false);
            City.Hours=12;City.Refresh();City.EstimateBudget();target=new Vector3(-367,19,-320);destPitch=21;destYaw=-56;destRange=104;
            for(int j=0;j<20;j++){MoveCamera(1);eye.Render();yield return null;}
            Debug.Log("FW_STEAM "+view.PuffCount);
            if(view.PuffCount<1)throw new InvalidOperationException("Power station inactive");
            Shot(targetRT,"Kraftwerk");
            target=new Vector3(-316,6,-205);destPitch=17;destYaw=68;destRange=44;
            for(int j=0;j<20;j++){MoveCamera(1);eye.Render();yield return null;}
            Shot(targetRT,"Wohngebiet");
            cinematic=false;Show(ui,true);OpenTool("energie");
            for(int j=0;j<22;j++){eye.Render();yield return null;}
            Shot(hudRT,"EnergieUI");yield return ScreenShot("Versorgung");
            StageDialog(2);
            for(int j=0;j<10;j++){eye.Render();yield return null;}
            yield return ScreenShot("Stufe");
            Show(modal,false);
            using(var press=NavigationSubmitEvent.GetPooled()){press.target=topRight.Q<Button>("savecity");press.target.SendEvent(press);}
            while(saving!=null&&!saving.IsCompleted)yield return null;
            var copy=SaveStore.Load(SlotPath(4),catalog,out _,true);
            if(!copy.Snapshot().SequenceEqual(City.Snapshot())||copy.People.Count==0)
                throw new InvalidDataException("Player save verification failed");
            if(LatestSlot()!=4)throw new InvalidDataException("Quick save not offered");
            Debug.Log("FLUTWERK_START_OK "+City.People.Count);
            Application.Quit();
        }
        // Prüfbilder für Tageszeiten, Wetter und Nahaufnahmen. Danach ist die Stadt wieder, wie sie war.
        System.Collections.IEnumerator Scenes(RenderTexture rt,Action<RenderTexture,string> shot){
            int hours=City.Hours;float fraction=City.HourFraction;
            Play();speed=1;cinematic=true;ui.style.display=DisplayStyle.None;view.Sky.Instant=true;
            var list=new (string name,int hour,int weather,Vector3 at,float yaw,float pitch,float range)[]{
                ("Morgen",7,0,new Vector3(0,4,40),38,14,240),("Mittag",12,0,new Vector3(170,3,0),-38,30,190),
                ("Strasse",12,0,new Vector3(200,3,2),84,11,42),("Wasser",12,0,new Vector3(0,1,90),12,21,150),
                ("Ufer",15,1,new Vector3(-120,2,60),70,24,120),("Abend",18,0,new Vector3(40,6,0),-70,13,300),
                ("Nacht",22,0,new Vector3(170,5,0),-38,26,230),("Nachtstrasse",22,0,new Vector3(200,3,2),84,11,48),
                ("Regen",13,2,new Vector3(200,3,2),70,14,60),("Regennacht",21,2,new Vector3(200,3,2),84,13,70),
                ("Sturm",14,3,new Vector3(0,3,60),25,17,210),("Schnee",11,4,new Vector3(-250,3,60),40,26,130)};
            foreach(var s in list){
                // Das Wetter hängt an der Stunde: den ersten passenden Tag suchen.
                for(int day=0;day<4000;day++){City.Hours=day*24+s.hour;City.Climate();if(City.Weather==s.weather)break;}
                City.Refresh(); // Pegel und Überflutung gehören zusammen
                target=s.at;target.y=Max(s.at.y,City.Land.Height(s.at.x,s.at.z));destYaw=s.yaw;destPitch=s.pitch;destRange=s.range;MoveCamera(1);MoveCamera(1);
                float end=Time.realtimeSinceStartup+2.6f;int frames=0;float begin=Time.realtimeSinceStartup;
                while(Time.realtimeSinceStartup<end||frames<24){City.HourFraction=.2f;eye.Render();frames++;yield return null;}
                Debug.Log($"QA SCENE {s.name} fps={frames/(Time.realtimeSinceStartup-begin):0} people={view.Life.People} boats={view.Life.Boats} gulls={view.Life.Gulls}");
                eye.Render();shot(rt,s.name);
            }
            City.Hours=hours;City.HourFraction=fraction;City.Refresh();
            view.Sky.Instant=false;cinematic=false;ui.style.display=DisplayStyle.Flex;
        }
#endif
        void MoveCamera(float dt){
            float f=1-Exp(-dt*13);
            focus=Vector3.Lerp(focus,target,f);
            range=Lerp(range,destRange,f);pitch=Lerp(pitch,destPitch,f);azimuth=Lerp(azimuth,destYaw,f);
            var rot=Quaternion.Euler(pitch,azimuth,0);
            Vector3 p=focus-rot*Vector3.forward*range;
            p.y=Max(p.y,City.Land.Height(p.x,p.z)+3,City.Sea+3);
            eye.transform.SetPositionAndRotation(p,rot);
        }
        Point Cursor(Vector2 pointer){
            var ray=eye.ScreenPointToRay(pointer);
            if(ray.direction.y>=-.025f)return new Point(5000,5000);
            float s=0;
            for(int i=0;i<96;i++){
                var p=ray.GetPoint(s);
                float diff=p.y-Max(City.Sea,City.Land.Height(p.x,p.z));
                if(Abs(diff)<.03f)break;
                s+=Clamp(diff/(-ray.direction.y),-16,Max(12,diff));
            }
            var hit=ray.GetPoint(s);
            return new Point(hit.x,hit.z);
        }
        void CapturePhoto()=>ScreenCapture.CaptureScreenshot(Path.Combine(Application.persistentDataPath,"Delta-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"));
        void CameraInput(float dt){
            var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
            if(ride!=null){
                if(k.cKey.wasPressedThisFrame)cockpit=!cockpit;
                if(k.tabKey.wasPressedThisFrame)BeginRide();
                if(k.spaceKey.wasPressedThisFrame)SetSpeed(speed==0?lastSpeed:0);
                if(k.f10Key.wasPressedThisFrame)SetPhoto(!cinematic);
                if(k.f12Key.wasPressedThisFrame)CapturePhoto();
                FollowVehicle(dt);return;
            }
            var delta=m.delta.ReadValue();
            float Down(Key code)=>k[code].isPressed?1:0;
            var yaw=Quaternion.Euler(0,azimuth,0);
            float rate=Max(28,range*.72f)*dt*(k.leftShiftKey.isPressed?2:1);
            target+=yaw*new Vector3(Down(Key.D)-Down(Key.A),0,Down(Key.W)-Down(Key.S))*rate;
            destYaw+=(Down(Key.E)-Down(Key.Q))*dt*68;
            // Gehalten dreht die rechte Taste die Kamera, ein kurzer Klick bricht erst den Plan und dann das Werkzeug ab.
            if(m.rightButton.wasPressedThisFrame){orbiting=!overUI;turned=overUI?99:0;}
            if(m.rightButton.isPressed)turned+=delta.magnitude;
            if(m.rightButton.wasReleasedThisFrame&&turned<6&&!cinematic){if(first.HasValue)ClearPlan();else if(tool!="Info")OpenTool("Info");}
            if(m.rightButton.isPressed&&orbiting){destYaw+=delta.x*.24f*sensitivity;destPitch=Clamp(destPitch-delta.y*.19f*sensitivity,9,88);}
            if(m.middleButton.isPressed&&!overUI)target-=yaw*new Vector3(delta.x,0,delta.y)*range*.0013f;
            // Das Input System meldet 1 je Raste, nicht 120 wie Windows. Eine Raste ändert den Abstand um gut ein Fünftel.
            if(!overUI)destRange=Clamp(destRange*Exp(-m.scroll.ReadValue().y*.25f*sensitivity),12,1450);
            target.x=Clamp(target.x,-1010,1010);target.z=Clamp(target.z,-1010,1010);
            target.y=Max(0,City.Land.Height(target.x,target.z));
            if(k.f10Key.wasPressedThisFrame)SetPhoto(!cinematic);
            if(k.f12Key.wasPressedThisFrame)CapturePhoto();
            if(k.spaceKey.wasPressedThisFrame)SetSpeed(speed==0?lastSpeed:0);
            MoveCamera(dt);
        }
        void Update(){
            if(view==null)return;
#if FLUTWERK_PREVIEW || UNITY_EDITOR
            if(qa&&Time.realtimeSinceStartup>(Arg("-deltaShots")==null?180:900)){Debug.LogError("Player QA timed out");Application.Quit(3);return;}
#endif
            float dt=Min(Time.unscaledDeltaTime,.12f);
            // Mehr Bilder kosten vor allem Strom und Wärme. In Menüs reichen 30.
            int pace=menu||DialogOpen?30:frameRate;
            if(!qa&&!benchmarking&&Application.targetFrameRate!=pace)Application.targetFrameRate=pace;
            if(!qa&&Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame){
                if(DialogOpen){
                    if(City.Result==Outcome.Playing||City.Result==Outcome.Continuing)Show(modal,false);
                    else Main();
                    return;
                }
                if(menu&&page!=null)Main();
                else if(menu&&started)Play();
                else if(cinematic)SetPhoto(false);
                else if(ride!=null)EndRide();
                else if(first.HasValue)ClearPlan();
                else if(selected!=0||roadSelection!=0||nodeSelection!=null)Select(null);
                else if(panel!="")Panel("");
                else if(tool!="Info")OpenTool("Info");
                else if(view.Layer!=0)SetLayer(0);
                else Main();
            }
            if(benchmarking)MoveCamera(dt);
            else if(!menu && !DialogOpen && Mouse.current!=null && !qa){
                var mouse=Mouse.current.position.ReadValue();
                var point=RuntimePanelUtils.ScreenToPanel(ui.panel,new Vector2(mouse.x,Screen.height-mouse.y));
                var picked=ui.panel.Pick(point);
                overUI=!cinematic && picked!=null && picked!=ui && picked!=message;
                CameraInput(dt);HandleTools();
                var k=Keyboard.current;
                if(k!=null&&!cinematic){
                    if(tool=="line"&&(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame))FinishLine();
                    if(k.ctrlKey.isPressed&&k.fKey.wasPressedThisFrame)Catalogue();
                    if(k.vKey.wasPressedThisFrame){if(ride==null)BeginRide();else EndRide();}
                    if(k.f1Key.wasPressedThisFrame)Panel("help");
                    if(k.mKey.wasPressedThisFrame)Panel("map");
                    if(k.ctrlKey.isPressed && k.zKey.wasPressedThisFrame)Undo();
                    if(k.rKey.wasPressedThisFrame)OpenTab("road");
                    if(k.bKey.wasPressedThisFrame)OpenTab("zone");
                    if(k.xKey.wasPressedThisFrame)OpenTab("remove");
                    if(k.f5Key.wasPressedThisFrame)QuickSave(4);
                    if(k.f9Key.wasPressedThisFrame)LoadSlot(4);
                    if(k.digit1Key.wasPressedThisFrame)SetSpeed(1);
                    if(k.digit2Key.wasPressedThisFrame)SetSpeed(2);
                    if(k.digit3Key.wasPressedThisFrame)SetSpeed(3);
                }
            }else if(!started && !benchmarking){destYaw+=dt*.48f;MoveCamera(dt);}
            UpdateHud();UpdateSound(dt);
            if(speed>0&&!menu&&!DialogOpen&&!benchmarking){
#if FLUTWERK_PREVIEW || UNITY_EDITOR
                var clock=System.Diagnostics.Stopwatch.StartNew();
#endif
                City.HourFraction+=dt*speed/20;
                if(City.HourFraction>=1){City.HourFraction-=1;City.Hour();}
                City.Move(dt*speed);
#if FLUTWERK_PREVIEW || UNITY_EDITOR
                simCost=clock.Elapsed.TotalMilliseconds;
#endif
            }
            view.ShowTransit=!menu&&(panel=="lines"||tool=="line"||panel=="map");
            view.Speed=DialogOpen?0:menu||benchmarking?1:speed;view.Look=focus;view.Distance=range;
#if FLUTWERK_PREVIEW || UNITY_EDITOR
            var watch=System.Diagnostics.Stopwatch.StartNew();
            view.Render(City,(City.Hours+City.HourFraction)%24,dt);
            drawCost=watch.Elapsed.TotalMilliseconds;
#else
            view.Render(City,(City.Hours+City.HourFraction)%24,dt);
#endif
        }
        void OnDestroy(){ if(cityMap)Destroy(cityMap);foreach(var t in previews.Values)if(t)Destroy(t); if(ghostPaint)Destroy(ghostPaint);if(marker)Destroy(marker);if(previewMesh)Destroy(previewMesh);view?.Dispose(); }
    }
}
