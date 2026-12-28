using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    [BurstCompile]
    struct SoilJob:IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Height;
        [WriteOnly] public NativeArray<Color32> Pixels;
        public int Size,Seed;
        public void Execute(int index){
            float2 uv=new float2(index%Size,index/Size)/Size;
            float2 p=uv*2048;
            float2 f=uv*512;
            int k=(int)f.x+513*(int)f.y;
            float h=math.lerp(math.lerp(Height[k],Height[k+1],math.frac(f.x)),math.lerp(Height[k+513],Height[k+514],math.frac(f.x)),math.frac(f.y));
            float n=noise.snoise(p*.012f+Seed)*.19f+noise.snoise(p*.045f)*.08f+noise.snoise(p*.18f)*.055f+noise.snoise(p*.57f)*.048f;
            float3 grass=math.lerp(new float3(62,107,81),new float3(142,162,100),math.saturate(.38f+n*1.65f));
            float3 shore=math.lerp(new float3(69,92,88),new float3(196,185,158),math.smoothstep(-3,1,h));
            float3 c=math.lerp(shore,grass,math.smoothstep(.72f,2.25f,h+n));
            c=math.lerp(c,new float3(112,114,106),math.smoothstep(29,78,h+n*52));
            c=math.clamp(c*(1+n*.41f),0,255);
            Pixels[index]=new Color32((byte)c.x,(byte)c.y,(byte)c.z,255);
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
        readonly PhysicallyBasedSky atmosphere;
        readonly Exposure exposure;
        readonly Fog fog;
        readonly VolumetricClouds clouds;
        readonly VolumeProfile profile;
        readonly HDShadowSettings shadows;
        readonly ScreenSpaceAmbientOcclusion ao;
        readonly ScreenSpaceReflection ssr;
        public readonly HDAdditionalCameraData Data;
        public EnvironmentView(Camera camera){
            Data=camera.GetComponent<HDAdditionalCameraData>()??camera.gameObject.AddComponent<HDAdditionalCameraData>();
            Data.antialiasing=HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            Data.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
            Data.customRenderingSettings=true;
            void Enable(FrameSettingsField field){
                Data.renderingPathCustomFrameSettings.SetEnabled(field,true);
                Data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
            }
            Enable(FrameSettingsField.WaterExclusion);Enable(FrameSettingsField.Water);Enable(FrameSettingsField.SSR);Enable(FrameSettingsField.SSAO);
            var volume=Root.AddComponent<Volume>();volume.isGlobal=true;volume.priority=12;
            profile=volume.profile;
            var visual=profile.Add<VisualEnvironment>();visual.skyType.Override((int)SkyType.PhysicallyBased);
            visual.skyAmbientMode.Override(SkyAmbientMode.Dynamic); // sonst bleiben Schatten und Wasser schwarz
            var sky=atmosphere=profile.Add<PhysicallyBasedSky>();
            sky.updateMode.Override(EnvironmentUpdateMode.OnChanged);
            sky.groundTint.Override(new Color(.38f,.46f,.48f));
            sky.horizonTint.Override(new Color(.82f,.92f,1f));
            sky.zenithTint.Override(new Color(.58f,.78f,1f));
            var ambient=profile.Add<IndirectLightingController>();
            ambient.indirectDiffuseLightingMultiplier.Override(1.65f);
            ambient.reflectionLightingMultiplier.Override(1.32f);
            fog=profile.Add<Fog>();fog.enabled.Override(true);fog.meanFreePath.Override(2260);
            fog.baseHeight.Override(-12);fog.maximumHeight.Override(192);
            fog.enableVolumetricFog.Override(true);
            clouds=profile.Add<VolumetricClouds>();clouds.enable.Override(true);
            exposure=profile.Add<Exposure>();exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(12.9f);
            var grading=profile.Add<ColorAdjustments>();grading.contrast.Override(2);grading.saturation.Override(3);
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom=profile.Add<Bloom>();bloom.intensity.Override(.24f);
            ao=profile.Add<ScreenSpaceAmbientOcclusion>();ao.intensity.Override(.94f);ao.radius.Override(2.1f);
            ssr=profile.Add<ScreenSpaceReflection>();ssr.enabled.Override(true);
            shadows=profile.Add<HDShadowSettings>();shadows.maxShadowDistance.Override(595);
            var sun=new GameObject("Tageslicht");sun.transform.SetParent(Root.transform);
            Sun=sun.AddComponent<Light>();Sun.type=LightType.Directional;Sun.lightUnit=LightUnit.Lux;
            Sun.shadows=LightShadows.Soft;Sun.intensity=70000;
            var solar=sun.AddComponent<HDAdditionalLightData>();
            solar.interactsWithSky=true;solar.angularDiameter=.85f;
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
            terrain=new Material(Resources.Load<Material>("Lit"));
            terrain.SetFloat("_Smoothness",.19f);
            Root.AddComponent<MeshRenderer>().sharedMaterial=terrain;
        }
        public void Quality(int level){
            shadows.maxShadowDistance.Override(new[]{170,340,595,925}[level]);
            ao.active=level>=1;ssr.active=level>=2;
            clouds.enable.Override(level>=2);fog.enableVolumetricFog.Override(level>=2);
            Data.antialiasing=level==0?HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing:HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        }
        public void Build(Landscape land){
            const int side=Landscape.Side,size=2048;
            var ground=new NativeArray<float>(land.Grid,Allocator.TempJob);
            var pixels=new NativeArray<Color32>(size*size,Allocator.TempJob);
            var job=new SoilJob{Height=ground,Pixels=pixels,Size=size,Seed=land.Seed}.Schedule(pixels.Length,256);
            var vertices=new Vector3[side*side];var uv=new Vector2[vertices.Length];var indices=new int[(side-1)*(side-1)*6];
            for(int j=0,k=0;j<side;j++)for(int i=0;i<side;i++){
                int a=i+j*side;
                vertices[a]=new Vector3(i*4-1024,land.Grid[a],j*4-1024);
                uv[a]=new Vector2(i/512f,j/512f);
                if(i==side-1||j==side-1)continue;
                indices[k++]=a;indices[k++]=a+side;indices[k++]=a+1;
                indices[k++]=a+side;indices[k++]=a+side+1;indices[k++]=a+1;
            }
            if(mesh)Object.Destroy(mesh);
            mesh=new Mesh{name="Delta",indexFormat=IndexFormat.UInt32,vertices=vertices,uv=uv,triangles=indices};
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.UploadMeshData(true);filter.sharedMesh=mesh;
            job.Complete();
            if(!soil)soil=new Texture2D(size,size,TextureFormat.RGBA32,true){anisoLevel=8};
            soil.SetPixelData(pixels,0);soil.Apply();pixels.Dispose();ground.Dispose();
            terrain.SetTexture("_BaseColorMap",soil);
        }
        public float Night,Fall;
        float wet,snow;
        static readonly int nightId=Shader.PropertyToID("_FwNight"),lightId=Shader.PropertyToID("_FwLight"),wetId=Shader.PropertyToID("_FwWet"),
            snowId=Shader.PropertyToID("_FwSnow"),fallId=Shader.PropertyToID("_FwFall"),windId=Shader.PropertyToID("_FwWind"),tideId=Shader.PropertyToID("_FwTide");
        // Für Bilder: Wetter sofort statt langsam übernehmen
        public bool Instant;
        public void Update(Town t,float hour,float dt){
            float sun=Sin((hour-6)*PI/12),light=SmoothStep(0,1,InverseLerp(-.12f,.29f,sun));
            float altitude=Max(7,51*Abs(sun)),bearing=54+(hour-10)*10;
            Sun.transform.rotation=Quaternion.Euler(altitude,bearing,0);
            fill.transform.rotation=Quaternion.Euler(43,bearing+166,0);
            float clarity=t.Weather==0?1:t.Weather==1?.8f:t.Weather==3?.42f:.58f;
            float lux=Lerp(5,Max(3800,sun*74000),light)*clarity;
            Sun.intensity=lux;
            fill.intensity=lux*Lerp(.46f,.19f,light*clarity);
            Sun.color=Color.Lerp(new Color(.55f,.70f,1),Color.Lerp(new Color(1,.68f,.44f),new Color(1,.972f,.94f),Clamp01(sun*1.76f)),light);
            atmosphere.exposure.Override(Lerp(1.2f,.64f,light));
            // Die Belichtung folgt der tatsächlichen Beleuchtungsstärke in Blendenstufen.
            // Eine lineare Interpolation der Blenden hätte in der Dämmerung starke Helligkeitssprünge.
            exposure.fixedExposure.Override(Log(Max(.05f,lux),2)-Lerp(1.38f,3.01f,light)-.46f*(1-Clamp01(sun*1.4f))*light);
            fog.meanFreePath.Override(t.Weather==3?455:t.Weather==2?790:t.Weather==4?940:1850);
            Water.transform.position=Vector3.up*(Instant?t.Sea:MoveTowards(Water.transform.position.y,t.Sea,dt*.55f));
            Water.ripplesWindSpeed=5+t.Wind*6;
            ExcludeDryLand(t);
            float Toward(float now,float goal,float rate)=>Instant?goal:MoveTowards(now,goal,dt*rate);
            Fall=Toward(Fall,t.Weather==2?.6f:t.Weather==3?1:t.Weather==4?.8f:0,.35f);
            wet=Toward(wet,t.Weather==2||t.Weather==3?1:0,t.Weather==2||t.Weather==3?.22f:.05f);
            snow=Toward(snow,t.Weather==4?1:0,.12f);
            Night=1-light;
            Shader.SetGlobalFloat(nightId,Night);Shader.SetGlobalFloat(lightId,light);Shader.SetGlobalFloat(wetId,wet);
            Shader.SetGlobalFloat(snowId,snow);Shader.SetGlobalFloat(fallId,Fall);Shader.SetGlobalFloat(windId,t.Wind);
            Shader.SetGlobalFloat(tideId,Water.transform.position.y);
            terrain.SetColor("_BaseColor",Color.Lerp(Color.white*(1-wet*.28f),new Color(2.8f,2.7f,3.8f),snow));
            terrain.SetFloat("_Smoothness",.19f+wet*.33f);
        }
        public void Dispose(){
            Object.Destroy(exclusion);Object.Destroy(soil);Object.Destroy(mesh);Object.Destroy(terrain);Object.Destroy(profile);Object.Destroy(Root);
        }
    }
}
