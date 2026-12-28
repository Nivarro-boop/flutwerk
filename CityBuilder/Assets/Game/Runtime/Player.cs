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
        public Town City;
        Dictionary<string,Facility> catalog;
        CityRenderer view;
        Camera eye;
        Vector3 focus=new Vector3(15,1,16),target;
        float range=370,azimuth=-52,pitch=32;
        float destRange,destYaw,destPitch;
        int speed=1;
        string tool="Info";
        bool clicked,pointerHeld,qa;
        Vector2 pointer;
        int lastSpeed=1,seenStage=-1;
        Outcome seenResult=Outcome.Playing;
        VisualElement dock,message,start;
        Material ghostPaint;
        Mesh marker;
        bool cinematic,overUI;
        VisualElement ui;

        static string Arg(string flag){
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,flag);
            return i<0?null:i+1<args.Length?args[i+1]:"";
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(!FindAnyObjectByType<Player>())new GameObject("Flutwerk").AddComponent<Player>();
        }
        void Start(){
            Application.targetFrameRate=100;QualitySettings.vSyncCount=0;
            eye=new GameObject("Stadtkamera").AddComponent<Camera>();
            eye.gameObject.tag="MainCamera";eye.gameObject.AddComponent<AudioListener>();
            eye.fieldOfView=49;eye.nearClipPlane=.48f;eye.farClipPlane=4300;
            catalog=Facility.Read(Resources.Load<TextAsset>("Services").text);
            City=new Town(catalog);City.Start(true,false);
            view=new CityRenderer(eye,Resources.Load<TextAsset>("Delta").bytes);
            target=focus;destRange=range;destPitch=pitch;destYaw=azimuth;
            MoveCamera(1);
            qa=Arg("-deltaQA")!=null;InitUI();InitSound();
            Debug.Log("FLUTWERK_READY "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+" "+City.People.Count);
            if(Arg("-deltaQA")!=null)StartCoroutine(Capture());
        }
        System.Collections.IEnumerator Capture(){
            string dir=Arg("-deltaQA");Directory.CreateDirectory(dir);
            const int w=1440,h=810;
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
            cinematic=true;ui.style.display=DisplayStyle.None;speed=0;
            for(int i=0;i<40;i++){eye.Render();yield return null;}
            var end=new WaitForEndOfFrame();
            for(int i=0;i<5;i++){
                if(i==1){destRange=161;destPitch=15;destYaw=-27;target=new Vector3(0,7,0);}
                if(i==2){destRange=470;destPitch=41;destYaw=32;target=new Vector3(-122,3,-58);ui.style.display=DisplayStyle.Flex;cinematic=false;Play();}
                if(i==3){roadMode=3;OpenTab("road");Panel("city");}
                if(i==4){Main();}
                MoveCamera(1);
                for(int j=0;j<20;j++){eye.Render();yield return null;}
                yield return end;
                eye.Render();
                Debug.Log($"QA FRAME {i} {eye.transform.position} {eye.transform.forward} target={targetRT.IsCreated()} pipeline={UnityEngine.Rendering.RenderPipelineManager.currentPipeline} camera={eye.pixelWidth} layout={dock.worldBound} panel={home.worldBound} buttons={dock.childCount}");
                Shot(targetRT,"Delta"+i);
                if(i>=2)Shot(hudRT,"HUD"+i);
            }
            yield return Scenes(targetRT,Shot);
            Play();speed=1;
            double begin=Time.realtimeSinceStartupAsDouble;
            for(int j=0;j<150;j++){eye.Render();yield return null;}
            Debug.Log("FLUTWERK_QA fps="+150/(Time.realtimeSinceStartupAsDouble-begin)+" pop="+City.People.Count+" arrivals="+City.Arrivals);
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
                target=s.at;target.y=Max(s.at.y,City.Land.Height(s.at.x,s.at.z));destYaw=s.yaw;destPitch=s.pitch;destRange=s.range;MoveCamera(1);MoveCamera(1);
                float end=Time.realtimeSinceStartup+2.6f;int frames=0;float begin=Time.realtimeSinceStartup;
                while(Time.realtimeSinceStartup<end||frames<24){City.HourFraction=.2f;eye.Render();frames++;yield return null;}
                Debug.Log($"QA SCENE {s.name} fps={frames/(Time.realtimeSinceStartup-begin):0} people={view.Life.People} boats={view.Life.Boats} gulls={view.Life.Gulls}");
                eye.Render();shot(rt,s.name);
            }
            City.Hours=hours;City.HourFraction=fraction;City.Climate();
            view.Sky.Instant=false;cinematic=false;ui.style.display=DisplayStyle.Flex;
        }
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
        void CameraInput(float dt){
            var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
            var delta=m.delta.ReadValue();
            float Down(Key code)=>k[code].isPressed?1:0;
            var yaw=Quaternion.Euler(0,azimuth,0);
            float rate=Max(28,range*.72f)*dt*(k.leftShiftKey.isPressed?2:1);
            target+=yaw*new Vector3(Down(Key.D)-Down(Key.A),0,Down(Key.W)-Down(Key.S))*rate;
            destYaw+=(Down(Key.E)-Down(Key.Q))*dt*68;
            if(m.rightButton.isPressed){destYaw+=delta.x*.24f*sensitivity;destPitch=Clamp(destPitch-delta.y*.19f*sensitivity,9,88);}
            if(m.middleButton.isPressed)target-=yaw*new Vector3(delta.x,0,delta.y)*range*.0013f;
            if(!overUI)destRange=Clamp(destRange*Exp(-m.scroll.ReadValue().y*.00135f),12,1450);
            target.x=Clamp(target.x,-1010,1010);target.z=Clamp(target.z,-1010,1010);
            target.y=Max(0,City.Land.Height(target.x,target.z));
            if(k.f10Key.wasPressedThisFrame){cinematic=!cinematic;ui.style.display=cinematic?DisplayStyle.None:DisplayStyle.Flex;}
            if(k.f12Key.wasPressedThisFrame)ScreenCapture.CaptureScreenshot(Path.Combine(Application.persistentDataPath,"Delta-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"));
            if(k.spaceKey.wasPressedThisFrame)speed=speed==0?1:0;
            MoveCamera(dt);
        }
        void Update(){
            if(view==null)return;
            float dt=Min(Time.unscaledDeltaTime,.12f);
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame){
                if(menu&&started)Play();
                else if(cinematic){cinematic=false;Show(ui,true);}
                else if(first.HasValue)ClearPlan();
                else if(panel!=""||tool!="Info")OpenTab("Info");
                else Main();
            }
            if(benchmarking)MoveCamera(dt);
            else if(!menu && Mouse.current!=null && Arg("-deltaQA")==null){
                var mouse=Mouse.current.position.ReadValue();
                var point=RuntimePanelUtils.ScreenToPanel(ui.panel,new Vector2(mouse.x,Screen.height-mouse.y));
                var picked=ui.panel.Pick(point);
                overUI=!cinematic && picked!=null && picked!=ui && picked!=message;
                CameraInput(dt);HandleTools();
                var k=Keyboard.current;
                if(k!=null&&!cinematic){
                    if(k.ctrlKey.isPressed && k.zKey.wasPressedThisFrame)Undo();
                    if(k.f5Key.wasPressedThisFrame)QuickSave(4);
                    if(k.f9Key.wasPressedThisFrame)LoadSlot(4);
                    if(k.digit1Key.wasPressedThisFrame)speed=1;
                    if(k.digit2Key.wasPressedThisFrame)speed=2;
                    if(k.digit3Key.wasPressedThisFrame)speed=3;
                }
            }else if(!started && !benchmarking){destYaw+=dt*.48f;MoveCamera(dt);}
            UpdateHud();UpdateSound(dt);
            if(speed>0&&!menu&&!benchmarking){
                City.HourFraction+=dt*speed/20;
                if(City.HourFraction>=1){City.HourFraction-=1;City.Hour();}
                City.Move(dt*speed);
            }
            view.Speed=menu||benchmarking?1:speed;view.Look=focus;view.Distance=range;
            view.Render(City,(City.Hours+City.HourFraction)%24,dt);
        }
        void OnDestroy(){ if(ghostPaint)Destroy(ghostPaint);if(marker)Destroy(marker);if(previewMesh)Destroy(previewMesh);view?.Dispose(); }
    }
}
