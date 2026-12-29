using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Flutwerk
{
    [BurstCompile]
    struct SoilJob:IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Height;
        [WriteOnly] public NativeArray<Color32> Pixels;
        public int Size,Seed,Left,Bottom,Width; // Ausschnitt der Bodenkarte
        public void Execute(int index){
            float2 uv=new float2(Left+index%Width,Bottom+index/Width)/Size;
            float2 p=uv*2048;
            float2 f=uv*512;
            int k=(int)f.x+513*(int)f.y;
            float h=math.lerp(math.lerp(Height[k],Height[k+1],math.frac(f.x)),math.lerp(Height[k+513],Height[k+514],math.frac(f.x)),math.frac(f.y));
            float n=noise.snoise(p*.012f+Seed)*.19f+noise.snoise(p*.045f)*.08f+noise.snoise(p*.18f)*.055f+noise.snoise(p*.57f)*.048f;
            float steep=math.length(new float2(Height[k+1]-Height[k],Height[k+513]-Height[k]))*.25f;
            float scrub=noise.snoise(p*.108f+Seed)*.32f+noise.snoise(p*.67f)*.31f;
            float3 grass=math.lerp(new float3(76,108,67),new float3(154,155,90),math.saturate(.39f+n*1.2f+.25f*scrub));
            grass=math.lerp(grass,new float3(86,110,73),.52f*(1-math.smoothstep(1,3.8f,h+n)));
            grass=math.lerp(grass,new float3(137,127,99),math.smoothstep(.26f,.84f,steep+scrub*.13f));
            float3 shore=math.lerp(new float3(69,92,88),new float3(196,185,158),math.smoothstep(-3,1,h));
            float3 c=math.lerp(shore,grass,math.smoothstep(.72f,2.25f,h+n));
            c=math.lerp(c,new float3(112,114,106),math.smoothstep(29,78,h+n*52));
            c=math.clamp(c*(1+n*.24f+scrub*.15f),0,255);
            Pixels[index]=new Color32((byte)c.x,(byte)c.y,(byte)c.z,255);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct GroundVertex{public float3 At,Normal;public float4 Tangent;public Color32 Kind;public float2 Uv;}
    [BurstCompile]
    struct GroundJob:IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Height;
        [WriteOnly] public NativeArray<GroundVertex> Out;
        public void Execute(int a){
            const int side=Landscape.Side;int i=a%side,j=a/side;
            int l=math.max(0,i-1),r=math.min(side-1,i+1),d=math.max(0,j-1),u=math.min(side-1,j+1);
            float x=(Height[r+j*side]-Height[l+j*side])/((r-l)*4),z=(Height[i+u*side]-Height[i+d*side])/((u-d)*4);
            Out[a]=new GroundVertex{At=new float3(i*4-1024,Height[a],j*4-1024),Normal=math.normalize(new float3(-x,1,-z)),
                Tangent=new float4(math.normalize(new float3(1,x,0)),-1),Kind=new Color32(255,255,255,255),Uv=new float2(i,j)/512}; // Weiß kennzeichnet Gelände im Stadt-Shader
        }
    }

    public sealed partial class EnvironmentView: System.IDisposable
    {
        public readonly GameObject Root=new GameObject("Wattenland");
        readonly Material terrain;
        Mesh mesh;
        Texture2D soil;
        MeshFilter filter;
        public readonly WaterSurface Water;
        public readonly Light Sun;
        readonly Light fill;
        readonly VisualEnvironment visual;
        readonly PhysicallyBasedSky atmosphere;
        readonly CloudLayer cirrus;
        readonly ColorAdjustments grading;
        readonly IndirectLightingController ambient;
        readonly Exposure exposure;
        readonly Fog fog;
        readonly VolumetricClouds clouds;
        readonly VolumeProfile profile;
        readonly HDShadowSettings shadows;
        readonly ScreenSpaceAmbientOcclusion ao;
        readonly ScreenSpaceReflection ssr;
        public readonly HDAdditionalCameraData Data;
        // Innenauflösung in Prozent. STP rechnet sie auf die Bildschirmauflösung hoch.
        public static float Scale=100;
        const float SkyExposure=.64f;
        public EnvironmentView(Camera camera){
            DynamicResolutionHandler.SetDynamicResScaler(()=>Scale,DynamicResScalePolicyType.ReturnsPercentage);
            Data=camera.GetComponent<HDAdditionalCameraData>()??camera.gameObject.AddComponent<HDAdditionalCameraData>();
            Data.antialiasing=HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            Data.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
            Data.customRenderingSettings=true;
            Data.allowDynamicResolution=true;camera.allowDynamicResolution=true;
            void Enable(FrameSettingsField field){
                Data.renderingPathCustomFrameSettings.SetEnabled(field,true);
                Data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
            }
            Enable(FrameSettingsField.WaterExclusion);Enable(FrameSettingsField.Water);Enable(FrameSettingsField.SSR);Enable(FrameSettingsField.SSAO);
            var volume=Root.AddComponent<Volume>();volume.isGlobal=true;volume.priority=12;
            profile=volume.profile;
            visual=profile.Add<VisualEnvironment>();visual.skyType.Override((int)SkyType.PhysicallyBased);
            visual.skyAmbientMode.Override(SkyAmbientMode.Dynamic); // sonst bleiben Schatten und Wasser schwarz
            var sky=atmosphere=profile.Add<PhysicallyBasedSky>();
            sky.updateMode.Override(EnvironmentUpdateMode.OnChanged);
            sky.groundTint.Override(new Color(.38f,.46f,.48f));
            sky.exposure.Override(SkyExposure);
            ambient=profile.Add<IndirectLightingController>();
            ambient.reflectionLightingMultiplier.Override(1.32f);
            fog=profile.Add<Fog>();fog.enabled.Override(true);fog.meanFreePath.Override(2260);
            fog.baseHeight.Override(-12);fog.maximumHeight.Override(192);
            fog.enableVolumetricFog.Override(true);
            clouds=profile.Add<VolumetricClouds>();clouds.enable.Override(true);
            clouds.shadows.Override(true);clouds.shadowOpacity.Override(.62f);
            // Einfache Wolkenkarte für die beiden sparsamen Grafikstufen
            cirrus=profile.Add<CloudLayer>();cirrus.upperHemisphereOnly.Override(true);cirrus.layerA.steps.Override(4);cirrus.layerA.lighting.Override(true);
            exposure=profile.Add<Exposure>();exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(12.9f);
            grading=profile.Add<ColorAdjustments>();grading.contrast.Override(8);
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom=profile.Add<Bloom>();bloom.intensity.Override(.19f);
            ao=profile.Add<ScreenSpaceAmbientOcclusion>();ao.intensity.Override(1.34f);ao.radius.Override(2.8f);
            ssr=profile.Add<ScreenSpaceReflection>();ssr.enabled.Override(true);
            shadows=profile.Add<HDShadowSettings>();shadows.maxShadowDistance.Override(595);
            var sun=new GameObject("Tageslicht");sun.transform.SetParent(Root.transform);
            Sun=sun.AddComponent<Light>();Sun.type=LightType.Directional;Sun.lightUnit=LightUnit.Lux;
            Sun.shadows=LightShadows.Soft;Sun.intensity=70000;
            var solar=sun.AddComponent<HDAdditionalLightData>();
            solar.interactsWithSky=true;solar.angularDiameter=1.3f;solar.flareSize=2;solar.flareFalloff=5;
            // Die Scheibe bleibt weiß, überstrahlt bei tiefem Stand aber nicht mehr die halbe Stadt.
            solar.flareMultiplier=.10f;solar.surfaceTint=new Color(.28f,.28f,.28f);
            var bounce=new GameObject("Himmelslicht");bounce.transform.SetParent(Root.transform);
            fill=bounce.AddComponent<Light>();fill.type=LightType.Directional;fill.lightUnit=LightUnit.Lux;
            fill.shadows=LightShadows.None;fill.color=new Color(.69f,.83f,1f);
            var ambientLight=bounce.AddComponent<HDAdditionalLightData>();
            ambientLight.interactsWithSky=false;ambientLight.affectSpecular=false;
            ambientLight.volumetricDimmer=0;
            RenderSettings.sun=Sun;
            profile.Add<WaterRendering>().enable.Override(true);
            var water=new GameObject("Gezeitenstrom");water.transform.SetParent(Root.transform);
            Water=water.AddComponent<WaterSurface>();
            Water.surfaceType=WaterSurfaceType.OceanSeaLake;Water.geometryType=WaterGeometryType.Infinite;
            Water.largeWindSpeed=13;Water.largeBand0Multiplier=.23f;Water.largeBand1Multiplier=.34f;
            Water.ripplesWindSpeed=6;Water.largeCurrentSpeedValue=3;
            Water.scatteringColor=new Color(.045f,.41f,.56f);
            Water.ambientScattering=.62f;Water.heightScattering=.22f;Water.directLightBodyScattering=.74f;
            Water.refractionColor=new Color(.08f,.54f,.67f);Water.absorptionDistance=4.8f;
            Water.caustics=false;
            filter=Root.AddComponent<MeshFilter>();
            terrain=new Material(Resources.Load<Material>("Architecture"));
            Root.AddComponent<MeshRenderer>().sharedMaterial=terrain;
        }
        public void Quality(int level){
            shadows.maxShadowDistance.Override(new[]{170,340,595,925}[level]);
            ao.active=level>=1;ssr.active=level>=2;
            clouds.enable.Override(level>=2);visual.cloudType.Override(level>=2?0:(int)CloudType.CloudLayer);fog.enableVolumetricFog.Override(level>=2);
            Data.antialiasing=level==0?HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing:HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        }
        bool Overcast=>!clouds.enable.value;
        float[] known;      // zuletzt gezeigte Höhen
        int knownSeed;
        const MeshUpdateFlags quiet=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        void Topology(){
            const int side=Landscape.Side;var indices=new int[(side-1)*(side-1)*6];
            for(int j=0,k=0;j<side-1;j++)for(int i=0;i<side-1;i++){
                int a=i+j*side;
                indices[k++]=a;indices[k++]=a+side;indices[k++]=a+1;
                indices[k++]=a+side;indices[k++]=a+side+1;indices[k++]=a+1;
            }
            mesh=new Mesh{name="Delta"};mesh.MarkDynamic();
            mesh.SetVertexBufferParams(side*side,new VertexAttributeDescriptor(VertexAttribute.Position),new VertexAttributeDescriptor(VertexAttribute.Normal),
                new VertexAttributeDescriptor(VertexAttribute.Tangent,VertexAttributeFormat.Float32,4),new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt32);mesh.SetIndexBufferData(indices,0,0,indices.Length,quiet);
            var box=new Bounds(new Vector3(0,72,0),new Vector3(2048,180,2048)); // Höhen liegen zwischen -16 und 160 m
            mesh.subMeshCount=1;mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices.Length){bounds=box,vertexCount=side*side},quiet);mesh.bounds=box;
            filter.sharedMesh=mesh;
        }
        // Beim Formen ändert sich nur ein kleines Stück der Karte, und nur dieses Stück der Bodenfarbe wird neu gerechnet.
        public void Build(Landscape land){
            const int side=Landscape.Side,size=2048;
            bool all=known==null||knownSeed!=land.Seed;int left=side,right=-1,bottom=side,top=-1;
            if(!all)for(int j=0,a=0;j<side;j++)for(int i=0;i<side;i++,a++)if(known[a]!=land.Grid[a]){
                if(i<left)left=i;if(i>right)right=i;if(j<bottom)bottom=j;if(j>top)top=j;
            }
            if(!all&&right<0)return;
            if(!mesh)Topology();
            if(known==null)known=new float[land.Grid.Length];
            Array.Copy(land.Grid,known,known.Length);knownSeed=land.Seed;
            // Der Ausschnitt liegt auf einem Raster von 64 Bildpunkten, damit auch die verkleinerten Stufen passen.
            int x=0,z=0,w=size,h=size;
            if(!all){
                x=Max(0,(left-1)*4)/64*64;z=Max(0,(bottom-1)*4)/64*64;
                w=Min(size,((right+1)*4/64+1)*64)-x;h=Min(size,((top+1)*4/64+1)*64)-z;
                all=w*h>size*size/3;if(all){x=z=0;w=h=size;}
            }
            var ground=new NativeArray<float>(land.Grid,Allocator.TempJob);
            var corners=new NativeArray<GroundVertex>(side*side,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            var pixels=new NativeArray<Color32>(w*h,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            var paint=new SoilJob{Height=ground,Pixels=pixels,Size=size,Seed=land.Seed,Left=x,Bottom=z,Width=w}.Schedule(pixels.Length,256);
            var shape=new GroundJob{Height=ground,Out=corners}.Schedule(corners.Length,512);
            JobHandle.ScheduleBatchedJobs();
            shape.Complete();mesh.SetVertexBufferData(corners,0,0,corners.Length,0,quiet);
            paint.Complete();
            var piece=new Texture2D(w,h,TextureFormat.RGBA32,all?-1:7,false){anisoLevel=8};
            piece.SetPixelData(pixels,0);piece.Apply(true,true);
            if(all){if(soil)Object.Destroy(soil);soil=piece;terrain.SetTexture("_BaseColorMap",soil);}
            else{
                for(int m=0;m<7;m++)Graphics.CopyTexture(piece,0,m,0,0,w>>m,h>>m,soil,0,m,x>>m,z>>m);
                Object.Destroy(piece);
            }
            pixels.Dispose();corners.Dispose();ground.Dispose();
        }
        public float Night,Fall;
        float wet,snow;
        // Je Wetter: klar, wolkig, Regen, Sturm, Schnee
        static readonly float[] covers={.03f,.36f,.80f,1,.66f},shapes={.955f,.875f,.54f,.42f,.58f},greys={0,.05f,.34f,.52f,.14f},sights={2540,2300,790,455,940};
        float gloom,shape=.955f,grey,sight=2540;
        static readonly int nightId=Shader.PropertyToID("_FwNight"),lightId=Shader.PropertyToID("_FwLight"),wetId=Shader.PropertyToID("_FwWet"),
            snowId=Shader.PropertyToID("_FwSnow"),fallId=Shader.PropertyToID("_FwFall"),windId=Shader.PropertyToID("_FwWind"),tideId=Shader.PropertyToID("_FwTide");
        // Für Bilder: Wetter sofort statt langsam übernehmen
        public bool Instant;
        public void Update(Town t,float hour,float dt){
            float sun=Sin((hour-6)*PI/12),light=SmoothStep(0,1,InverseLerp(-.12f,.29f,sun));
            float altitude=Max(7,51*Abs(sun)),bearing=54+(hour-10)*10;
            Sun.transform.rotation=Quaternion.Euler(altitude,bearing,0);
            fill.transform.rotation=Quaternion.Euler(43,bearing+166,0);
            float Toward(float now,float goal,float rate)=>Instant?goal:MoveTowards(now,goal,dt*rate);
            int sky=t.Weather;
            gloom=Toward(gloom,covers[sky],.10f);shape=Toward(shape,shapes[sky],.052f);grey=Toward(grey,greys[sky],.055f);sight=Toward(sight,sights[sky],230);
            // Eine geschlossene Wolkendecke nimmt der Sonne die Kraft und verteilt ihr Licht über den ganzen Himmel.
            float open=Lerp(5,Max(3800,sun*74000),light);
            Sun.intensity=open*Lerp(1,.16f,gloom);
            fill.intensity=open*Lerp(.60f,Lerp(.135f,.33f,gloom),light);
            var shine=Color.Lerp(new Color(1,.68f,.44f),new Color(1,.972f,.94f),Clamp01(sun*1.76f));
            Sun.color=Color.Lerp(new Color(.64f,.76f,1),Color.Lerp(shine,new Color(.90f,.95f,1),gloom*.8f),light);
            // Ändert sich exposure, berechnet HDRP alle Himmelstabellen neu, in der Dämmerung also in jedem Bild (rund 14 ms).
            // Die Helligkeit steckt deshalb in den beiden Farbtönen, die ohne Neuberechnung wirken.
            float lift=Pow(2,Lerp(1.05f,.64f,light)+gloom*light*1.25f-SkyExposure);
            atmosphere.horizonTint.Override(new Color(.82f,.92f,1f)*lift);
            atmosphere.zenithTint.Override(new Color(.58f,.78f,1f)*lift);
            atmosphere.colorSaturation.Override(Lerp(Lerp(.52f,1,light),.24f,gloom*gloom));
            ambient.indirectDiffuseLightingMultiplier.Override(Lerp(1.65f,1.95f,gloom));
            clouds.shapeFactor.Override(shape);clouds.erosionFactor.Override(Lerp(.8f,.52f,gloom));clouds.densityMultiplier.Override(Lerp(.40f,.33f,gloom));
            clouds.scatteringTint.Override(new Color(grey,grey*.95f,grey*.88f));
            if(Overcast){
                // HDRP kennt sein Wolkenbild erst nach dem ersten Bild. Ohne das Bild liegt statt einzelner Wolken eine graue Schicht am Himmel.
                if(!cirrus.layerA.cloudMap.value){
                    var fresh=ScriptableObject.CreateInstance<CloudLayer>();
                    if(fresh.layerA.cloudMap.value)cirrus.layerA.cloudMap.Override(fresh.layerA.cloudMap.value);
                    Object.Destroy(fresh);
                }
                // Nur grob abgestuft ändern, denn jede Änderung berechnet die Wolkenkarte neu.
                float step=Round(gloom*12)/12;
                cirrus.opacity.Override(Lerp(.4f,1,step));cirrus.layerA.opacityR.Override(Lerp(.26f,1,step));cirrus.layerA.opacityG.Override(step);
                cirrus.layerA.opacityB.Override(Lerp(.1f,1,step));cirrus.layerA.opacityA.Override(step);cirrus.layerA.thickness.Override(Lerp(.38f,.8f,step));
            }
            grading.saturation.Override(-7-gloom*9);
            // Die Belichtung folgt der tatsächlichen Beleuchtungsstärke in Blendenstufen.
            // Eine lineare Interpolation der Blenden hätte in der Dämmerung starke Helligkeitssprünge.
            exposure.fixedExposure.Override(Log(open*Lerp(1,.60f,gloom),2)-Lerp(1.38f,3.01f,light)-.46f*(1-Clamp01(sun*1.4f))*light-2.4f*light*(1-light)+snow*.72f*light);
            fog.meanFreePath.Override(sight);
            Water.scatteringColor=Color.Lerp(new Color(.045f,.41f,.56f),new Color(.09f,.27f,.32f),gloom*.85f);
            Water.transform.position=Vector3.up*(Instant?t.Sea:MoveTowards(Water.transform.position.y,t.Sea,dt*.55f));
            Water.ripplesWindSpeed=5+t.Wind*6;
            ExcludeDryLand(t);
            Fall=Toward(Fall,t.Weather==2?.6f:t.Weather==3?1:t.Weather==4?.8f:0,.35f);
            wet=Toward(wet,t.Weather==2||t.Weather==3?1:0,t.Weather==2||t.Weather==3?.22f:.05f);
            snow=Toward(snow,t.Weather==4?1:0,.12f);
            Night=1-light;
            Shader.SetGlobalFloat("_FwSeason",((t.Hours/24f)%120)/30f);
            Shader.SetGlobalFloat(nightId,Night);Shader.SetGlobalFloat(lightId,light);Shader.SetGlobalFloat(wetId,wet);
            Shader.SetGlobalFloat(snowId,snow);Shader.SetGlobalFloat(fallId,Fall);Shader.SetGlobalFloat(windId,t.Wind);
            Shader.SetGlobalFloat(tideId,Water.transform.position.y);
        }
        public void Dispose(){
            Object.Destroy(exclusion);Object.Destroy(soil);Object.Destroy(mesh);Object.Destroy(terrain);Object.Destroy(profile);Object.Destroy(Root);
        }
    }
}
