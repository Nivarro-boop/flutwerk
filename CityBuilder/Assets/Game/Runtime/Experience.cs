using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    public sealed partial class Player
    {
        AudioSource windSound,trafficSound,rainSound,buttonSound;
        AudioClip click;
        void InitSound(){
            AudioSource Make(string name,float smooth,float bass){
                var source=gameObject.AddComponent<AudioSource>();source.loop=true;
                // Eine halbe Sekunde mehr rechnen und in den Anfang überblenden: So läuft der Ton ohne Loch und ohne Knacken im Kreis.
                const int blend=24000;
                var clip=AudioClip.Create(name,48000*7,1,48000,false);var samples=new float[clip.samples];
                var random=new System.Random((int)(smooth*10000));float a=0,b=0;
                for(int i=0;i<samples.Length+blend;i++){
                    float noise=(float)random.NextDouble()*2-1;
                    a+=smooth*(noise-a);b+=bass*(a-b);
                    float tone=(a-b)*1.38f;int k=i-samples.Length;
                    if(k<0)samples[i]=tone;
                    else{float t=(k+.5f)/blend;samples[k]=samples[k]*Sqrt(t)+tone*Sqrt(1-t);}
                }
                for(int i=0;i<samples.Length;i++)samples[i]=Clamp(samples[i],-1,1);
                clip.SetData(samples,0);source.volume=0;source.clip=clip;source.Play();return source;
            }
            windSound=Make("Deichwind",.027f,.003f);trafficSound=Make("Stadtrauschen",.012f,.001f);
            rainSound=Make("Regen",.38f,.06f);buttonSound=gameObject.AddComponent<AudioSource>();
            click=AudioClip.Create("Schalter",1600,1,48000,false);
            var pcm=new float[1600];for(int i=0;i<pcm.Length;i++)pcm[i]=Sin(.107f*i)*Exp(-.0038f*i)*.16f;
            click.SetData(pcm,0);
        }
        void SoundClick(){if(buttonSound)buttonSound.PlayOneShot(click,volume);}
        void UpdateSound(float dt){
            float vol=menu?0:volume;
            windSound.volume=Lerp(windSound.volume,vol*City.Wind*.42f,dt*3);
            trafficSound.volume=Lerp(trafficSound.volume,vol*Clamp01(City.Cars.Count/80f)*Clamp01(1-range/750),dt*2);
            rainSound.volume=Lerp(rainSound.volume,City.Weather==2||City.Weather==3?vol*.16f:0,dt*2);
        }
        bool benchmarking;
        IEnumerator Benchmark(){
            benchmarking=true;Application.targetFrameRate=100;menu=false;cinematic=true;Show(ui,false);
            var times=new List<float>();var old=target;float yaw=destYaw,dist=destRange;
            target=Vector3.zero;destRange=395;
            for(int i=0;i<240;i++){
                destYaw=yaw+i*.38f;
                yield return null;
                if(i>=40)times.Add(Time.unscaledDeltaTime*1000);
            }
            float total=0;foreach(float f in times)total+=f;
            times.Sort();float fps=times.Count*1000/total;float p95=times[(int)(times.Count*.95f)];
            int recommended=Clamp(graphics+(p95>29?-1:p95<13?1:0),0,3);
            target=old;destYaw=yaw;destRange=dist;
            benchmarking=false;Main();start.Clear();Text(start,"Benchmark","title");
            string report=SystemInfo.graphicsDeviceName+"\n"+Screen.width+" × "+Screen.height+"   /   "+City.People.Count+L(" Einwohner"," residents")+"\n"+
                fps.ToString("0.0")+" FPS   ·   P95 "+p95.ToString("0.0")+" ms\n"+
                (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576)+" MB Unity";
            Text(start,report,"body");
            Text(start,L("Empfehlung für diese Stadt","Suggested for this city")+"   ·   "+new[]{"Low","Medium","High","Ultra"}[recommended],"body");
            Btn(start,L("Übernehmen","Apply"),()=>{graphics=recommended;ApplyOptions();view.Reset();Main();},"primary");
            Btn(start,L("Zurück","Back"),Main);
            File.WriteAllText(Path.Combine(userRoot,"Benchmark.txt"),report);
        }
    }
}
