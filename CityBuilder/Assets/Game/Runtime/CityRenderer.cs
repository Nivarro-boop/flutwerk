using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using Unity.Collections;
using Object=UnityEngine.Object;
using static UnityEngine.Mathf;
using static Flutwerk.Viaduct;

namespace Flutwerk
{
    public sealed partial class CityRenderer : IDisposable
    {
        public readonly EnvironmentView Sky;
        public readonly ModelLibrary Library;
        public readonly GameObject Root=new GameObject("Stadt");
        // Straßennetz nach Kartenfeldern. Nur geänderte Felder gehen neu an die Grafikkarte.
        readonly MeshFilter[] streets=new MeshFilter[Fields];
        readonly Mesh[] streetMeshes=new Mesh[Fields];
        readonly ulong[] streetSums=new ulong[Fields];
        Viaduct pavedRoads;
        // Farben für Werkzeuge und Infoansichten: Fläche mit Rand, Linie, Leitung unter der Straße
        readonly Material plate,stroke,pipe;
        readonly Mesh square,wake;
        readonly Material trail;
        int terrain=-1,last=-1,roadCount=-1,treesAt=-1;
        Town current;
        Entity[] forest=Array.Empty<Entity>();
        // Alle Exemplare eines Modells. Häuser kennen ihr Grundstück, damit Infoansichten sie einfärben können.
        sealed class Batch{
            public readonly List<Matrix4x4> At=new List<Matrix4x4>();
            public readonly List<Lot> Owner=new List<Lot>(),Twin=new List<Lot>();
        }
        readonly Dictionary<string,Batch> batches=new Dictionary<string,Batch>();
        readonly Crowd parcels=new Crowd(),patches=new Crowd(),network=new Crowd(),rotors=new Crowd(),ghost=new Crowd();
        readonly Crowd[] fleet=new Crowd[6];
        readonly Crowd wagons=new Crowd();
        readonly Crowd lampGlow=new Crowd(),carGlow=new Crowd();
        readonly Material pools,weather,steam;
        readonly Mesh drops;
        public readonly Life Life;
        public readonly DrapePainter Drape;
        Mesh holoMesh;Matrix4x4 holoMatrix;bool holoGood=true;
        static readonly Vector4 ghostGood=Crowd.Tint("8fdcff",Crowd.Ghost),ghostBad=Crowd.Tint("ff4a38",Crowd.Ghost);
        const int Pack=511;
        readonly Matrix4x4[] upload=new Matrix4x4[Pack],farUpload=new Matrix4x4[Pack];
        readonly Vector4[] tints=new Vector4[Pack],farTints=new Vector4[Pack];
        readonly MaterialPropertyBlock tintBlock=new MaterialPropertyBlock();
        static readonly int tintId=Shader.PropertyToID("_FwTint");
        readonly Camera eye;
        static readonly Vector4[] paints=System.Array.ConvertAll(new[]{"9a352c","637775","e7e5df","364b66","aaa292","373e43","90999e","deded7","233040","d7d2c8","616970","1c2023","455869","862d25"},h=>Crowd.Tint(h,Crowd.Part));
        static readonly Vector4[] company=System.Array.ConvertAll(new[]{"ffffff","ffffff","e8a13c","e4572e","ffffff","2e86ab"},h=>Crowd.Tint(h,Crowd.Whole));
        readonly List<Vector4> trees=new List<Vector4>();
        public int Layer;
        public bool ShowZones;
        public static readonly string[] DistrictColors={"9aa39b","529ee7","f7c64b","b08cf0","54be76"};
        public static readonly string[] ZoneColors={"6bcf73","53a7f2","f2bd4a","b08cf0"};
        public int Quality=2;
        // Vom Spieler gesetzt: Tempo der Stadt und wohin die Kamera schaut
        public int Speed;
        public Vector3 Look;
        public float Distance=300;
        public CityRenderer(Camera camera,byte[] pack,ICollection<string> thumbnails){
            eye=camera;Sky=new EnvironmentView(camera);
            Library=new ModelLibrary(pack,thumbnails);
            for(int i=0;i<Fields;i++){
                var field=new GameObject("Straßen "+i,typeof(MeshFilter),typeof(MeshRenderer));field.transform.SetParent(Root.transform,false);
                field.GetComponent<MeshRenderer>().sharedMaterial=Library.Surface;streets[i]=field.GetComponent<MeshFilter>();
            }
            square=new Mesh{name="Grundfläche",vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)},
                uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)},triangles=new[]{0,1,2,0,2,3}};
            square.RecalculateNormals();
            for(int i=0;i<fleet.Length;i++)fleet[i]=new Crowd();
            var effects=Resources.Load<Material>("Effects");
            Material Marker(int mode){var m=new Material(effects){enableInstancing=true,renderQueue=3000+mode};m.SetFloat("_Mode",mode);return m;}
            plate=Marker(4);stroke=Marker(5);pipe=Marker(6);
            pools=new Material(effects){enableInstancing=true};pools.SetFloat("_Mode",1);
            weather=new Material(effects){enableInstancing=false};weather.SetFloat("_Mode",2);
            steam=new Material(effects){enableInstancing=true};steam.SetFloat("_Mode",3);
            wake=new Mesh{name="Kielwasser",vertices=new[]{new Vector3(-.5f,0,0),new Vector3(-.5f,0,1),new Vector3(.5f,0,1),new Vector3(.5f,0,0)},uv=square.uv,triangles=square.triangles};
            trail=new Material(effects){enableInstancing=true};trail.SetFloat("_Mode",0);
            Life=new Life(Library,trail,wake);drops=Drops(7000);
            Drape=new DrapePainter(Root,stroke);
        }
        // Zufallspunkte im Einheitswürfel; der Effekt-Shader macht daraus Tropfen oder Flocken.
        static Mesh Drops(int n){
            var random=new System.Random(5);var p=new Vector3[n*4];var uv=new Vector2[n*4];var ix=new int[n*6];
            for(int i=0;i<n;i++){
                var at=new Vector3((float)random.NextDouble(),(float)random.NextDouble(),(float)random.NextDouble());
                for(int c=0;c<4;c++){p[i*4+c]=at;uv[i*4+c]=new Vector2(c>1?1:0,c==1||c==2?1:0);}
                int a=i*4;var q=new[]{a,a+1,a+2,a,a+2,a+3};System.Array.Copy(q,0,ix,i*6,6);
            }
            var m=new Mesh{name="Niederschlag",vertices=p,uv=uv,triangles=ix};m.UploadMeshData(true);return m;
        }
        // Farbe für Flächen und Linien. Etwas heller als am Bildschirm gewünscht, weil die Tonwertkurve sie noch abdunkelt.
        public static Vector4 Ink(Color c,float alpha){Vector4 v=c.linear*1.35f;v.w=alpha;return v;}
        void ClearForest(){
            var world=World.DefaultGameObjectInjectionWorld;
            if(world!=null&&world.IsCreated&&forest.Length>0){
                using var all=new NativeArray<Entity>(Array.FindAll(forest,e=>e!=Entity.Null),Allocator.Temp);
                world.EntityManager.DestroyEntity(all);
            }
            forest=Array.Empty<Entity>();trees.Clear();
        }
        static bool Ecs=>World.DefaultGameObjectInjectionWorld is World w&&w.IsCreated&&w.GetExistingSystemManaged<EntitiesGraphicsSystem>()!=null;
        (int seed,int map,int quality) planted=(-1,-1,-1);
        // Wo Bäume stehen können, hängt nur am Gelände. Beim Bauen verschwinden oder erscheinen einzelne Bäume,
        // der übrige Wald bleibt unberührt.
        void PlantForest(Town t){
            var site=(t.Land.Seed,t.Land.Map,Quality);
            if(planted==site){
                // Gleiche Landschaft, nur umgeformt: Bäume auf die neue Höhe setzen.
                for(int i=0;i<trees.Count;i++){
                    var p=trees[i];float y=t.Land.Height(p.x,p.z);if(Abs(y-p.y)<.01f)continue;
                    p.y=y;trees[i]=p;
                    if(forest[i]!=Entity.Null){World.DefaultGameObjectInjectionWorld.EntityManager.DestroyEntity(forest[i]);forest[i]=Entity.Null;}
                }
                return;
            }
            planted=site;ClearForest();
            int budget=Quality==0?2600:Quality==1?5200:Quality==2?9300:14500;
            for(int i=0;i<budget*5 && trees.Count<budget;i++){
                float x=Landscape.Hash(i,1,t.Land.Seed)*2044-1022,z=Landscape.Hash(i,2,t.Land.Seed)*2044-1022;
                float y=t.Land.Height(x,z);
                if(y<1.32f)continue;
                float u=Landscape.Hash(i,3,t.Land.Seed);
                if(t.Land.Noise(x/145,z/145,2)<.39f+.32f*u)continue;
                trees.Add(new Vector4(x,y,z,.84f+u*1.1f));
            }
            forest=new Entity[trees.Count];
        }
        void ClearGround(Town t){
            // The occupancy raster avoids testing every tree against every road or house.
            int side=512;var blocked=new bool[side*side];
            void Block(Point p,float radius){
                int x=(int)((p.X+1024)/4),z=(int)((p.Z+1024)/4),r=CeilToInt(radius/4);
                for(int j=Max(0,z-r);j<=Min(side-1,z+r);j++)
                for(int i=Max(0,x-r);i<=Min(side-1,x+r);i++)blocked[i+j*side]=true;
            }
            foreach(var r in t.Roads)foreach(var p in r.Points)Block(p,r.Half+1);
            foreach(var b in t.Lots)Block(b.P,Max(b.Width,b.Depth)*.58f);
            // Die Wiesen entstehen nebenher, während hier Bäume verschwinden und nachwachsen.
            var seeding=Task.Run(()=>SeedGrass(t,blocked,side));
            Regrow(blocked,side);seeding.Wait();
        }
        void Regrow(bool[] blocked,int side){
            bool Stands(Vector4 p)=>p.y>=1.32f&&!blocked[(int)((p.x+1024)/4)+side*(int)((p.z+1024)/4)];
            if(!Ecs){
                foreach(var p in trees)if(Stands(p))Add("tree1",Matrix4x4.TRS(p,Quaternion.identity,Vector3.one*p.w));
                return;
            }
            var em=World.DefaultGameObjectInjectionWorld.EntityManager;var grow=new List<int>();
            for(int i=0;i<trees.Count;i++){
                bool stands=Stands(trees[i]);
                if(stands&&forest[i]==Entity.Null)grow.Add(i);
                else if(!stands&&forest[i]!=Entity.Null){em.DestroyEntity(forest[i]);forest[i]=Entity.Null;}
            }
            if(grow.Count==0)return;
            treeModels??=new RenderMeshArray(new[]{Library.Surface},new[]{Library["tree0"],Library["tree1"],Library["tree2"]});
            var array=treeModels.Value;
            var prototype=em.CreateEntity();
            var desc=new RenderMeshDescription(ShadowCastingMode.On,true);
            RenderMeshUtility.AddComponents(prototype,em,desc,array,MaterialMeshInfo.FromRenderMeshArrayIndices(0,0));
            using var entities=em.Instantiate(prototype,grow.Count,Allocator.Temp);
            for(int n=0;n<grow.Count;n++){
                int i=grow[n];var p=trees[i];var e=entities[n];
                var type=p.y<1.92f?2:p.y>8||i%4==0?0:1;
                em.SetComponentData(e,MaterialMeshInfo.FromRenderMeshArrayIndices(0,type));
                em.SetComponentData(e,new LocalToWorld{Value=float4x4.TRS(new float3(p.x,p.y,p.z),quaternion.RotateY(p.w*19),new float3(p.w))});
                forest[i]=e;
            }
            em.DestroyEntity(prototype);
        }
        RenderMeshArray? treeModels;
        public static Quaternion Facing(Point p)=>Quaternion.LookRotation(V(p,0));
        void Add(string key,Matrix4x4 matrix,Lot owner=null,Lot twin=null){
            if(!batches.TryGetValue(key,out var b))batches[key]=b=new Batch();
            b.At.Add(matrix);b.Owner.Add(owner);b.Twin.Add(twin);
        }
        List<(Vector3 at,Vector3 facing)> cornerLamps=new List<(Vector3,Vector3)>();
        public void Reset(){last=terrain=roadCount=treesAt=districtsAt=-1;}
        // Fläche mit der Neigung des Geländes, damit sie am Hang weder schwebt noch im Boden verschwindet.
        public static Matrix4x4 OnGround(Town t,Point c,Point front,float w,float d,float lift){
            var f=front.Unit;var l=f.Left;
            float H(Point p)=>Max(t.Land.Height(p),t.Sea);
            float a=H(c+f*(d*.5f)),b=H(c-f*(d*.5f)),e=H(c+l*(w*.5f)),g=H(c-l*(w*.5f)),mid=H(c);
            var forward=new Vector3(f.X*d,a-b,f.Z*d).normalized;var right=new Vector3(-l.X*w,g-e,-l.Z*w).normalized;
            var up=Vector3.Cross(forward,right).normalized;if(up.y<0)up=-up;
            return Matrix4x4.TRS(V(c,Max(mid,(a+b+e+g)*.25f)+lift),Quaternion.LookRotation(forward,up),new Vector3(w,1,d));
        }
        void Parcels(Town t){
            parcels.Clear();
            foreach(var b in t.Lots){
                int zone=b.Key.Length==1?Town.Zones.IndexOf(b.Key[0]):-1;if(zone<0)continue;
                parcels.Add(OnGround(t,b.P,b.Front,b.Width-.6f,b.Depth-.6f,.22f),Ink(ModelLibrary.ColorOf(ZoneColors[zone]),b.Built?.16f:b.Dense?.62f:.40f));
            }
        }
        void Rebuild(Town t){
            if(current!=t){Reset();current=t;}
            Cost.Start();
            bool regrow=terrain!=t.TerrainVersion||treesAt!=t.Footprints||roadCount!=t.RoadVersion;
            if(terrain!=t.TerrainVersion){Sky.Build(t.Land);Cost.Mark("Boden");terrain=t.TerrainVersion;PlantForest(t);Cost.Mark("Wald");}
            last=t.Version;
            if(roadCount!=t.RoadVersion){
                var geometry=new Viaduct();geometry.Build(t,pavedRoads);pavedRoads=geometry;cornerLamps=geometry.CornerLamps;Cost.Mark("Strassen");
                var sums=geometry.FieldSums();
                for(int i=0;i<Fields;i++)if(sums[i]!=streetSums[i]){
                    if(streetMeshes[i])Object.Destroy(streetMeshes[i]);
                    streets[i].sharedMesh=streetMeshes[i]=sums[i]==0?null:geometry.Finish(i);streetSums[i]=sums[i];
                }
                roadCount=t.RoadVersion;Cost.Mark("Strassennetz hochladen");
            }
            batches.Clear();lampGlow.Clear();Houses(t);Parcels(t);Cost.Mark("Haeuser");
            BuildFronts(t);Cost.Mark("Vorplaetze");
            foreach(var r in t.Roads)if(r.Region==RegionalRoad.Main||r.Region==RegionalRoad.Feeder){
                bool main=r.Region==RegionalRoad.Main;
                float loc=main?r.Closest(new Point(-336,-600),out _)-225:69;
                var point=r.At(loc,out var height,out var travel);
                string key=main?(travel.X>0?"schild_ost":"schild_west"):"schild_stadt";
                Add(key,Matrix4x4.TRS(V(point,height),Facing(travel*-1),Vector3.one));
            }
            foreach(var r in t.Roads)if(r.Region!=RegionalRoad.Main&&r.Region!=RegionalRoad.Slip)for(float s=18;s<r.Length-12;s+=34){
                bool cross=false;
                foreach(var mark in t.Graph.Marks[r.Id])if(Abs(mark.s-s)<mark.node.Radius+3)cross=true;
                if(cross||r.Elevated(s))continue;
                var p=r.At(s,out var y,out var dir);
                float sign=((int)(s/34)%2==0?1:-1);
                Lamp(V(p+dir.Left*(sign*(r.Half-.51f)),y+.1f),Facing(dir.Left*(-sign)));
            }
            foreach(var (at,facing) in cornerLamps)Lamp(at,Quaternion.LookRotation(facing));
            foreach(var n in t.Graph.Nodes)if(n.Circle&&n.Island>1.6f)
                Add("tree1",Matrix4x4.TRS(V(n.P,n.H+.3f),Quaternion.Euler(0,n.P.X*7,0),Vector3.one*Min(1.15f,.5f+n.Island*.14f)));
            Cost.Mark("Lampen");
            if(regrow||!Ecs){ClearGround(t);treesAt=t.Footprints;}
            Cost.Mark("Baeume");
            Life.Build(t);Cost.Mark("Leben");
        }
        void Lamp(Vector3 at,Quaternion facing){
            Add("lamp",Matrix4x4.TRS(at,facing,Vector3.one));
            lampGlow.Add(Matrix4x4.TRS(at+facing*new Vector3(0,.12f,1.7f),Quaternion.identity,new Vector3(19,1,19)),new Vector4(1,.72f,.42f,.57f));
        }
        // Zwei gleiche Häuser nebeneinander werden zu einem breiten Gebäude; an den Grundstücken ändert sich nichts.
        void Houses(Town t){
            sites.Clear();
            var rows=new Dictionary<(int,int),List<Lot>>();
            foreach(var l in t.Lots){
                if(!l.Built){sites.Add(l);continue;}
                if(l.Key=="bahnhof")Station(t,l);
                if(l.Key=="C"&&l.Id%3!=0){
                    var turn=Facing(l.Front);
                    var top=Library[l.Model].bounds.max.y;
                    Add(l.Id%2==0?"neonKIOSK":"neonHAFEN",Matrix4x4.TRS(V(l.P,l.Y+top+.85f)+turn*new Vector3(0,0,4.6f),turn,Vector3.one),l);
                }
                if(l.Service!=null||!l.Dense||!Library.Has(l.Model+"w")){House(l);continue;}
                if(!rows.TryGetValue((l.StreetId,l.Side),out var row))rows[(l.StreetId,l.Side)]=row=new List<Lot>();
                row.Add(l);
            }
            foreach(var row in rows.Values){
                row.Sort((a,b)=>a.S.CompareTo(b.S));
                for(int i=0;i<row.Count;i++){
                    var a=row[i];var b=i+1<row.Count?row[i+1]:null;
                    if(b!=null&&a.Key==b.Key&&a.Level==b.Level&&!a.Fire&&!b.Fire&&Abs(b.S-a.S-16)<.6f&&Abs(a.Y-b.Y)<.3f&&a.Front.Dot(b.Front)>.998f){
                        Add(a.Model+"w",Matrix4x4.TRS(V((a.P+b.P)*.5f,Min(a.Y,b.Y)),Facing(a.Front),Vector3.one),a,b);i++;
                    }else House(a);
                }
            }
        }
        void House(Lot l)=>Add(l.Model,Matrix4x4.TRS(V(l.P,l.Y),Facing(l.Front),Vector3.one),l);
        void Draw(Mesh m,Material mat,List<Matrix4x4> matrices,bool shadow=true,Mesh far=null,Batch info=null,Town t=null){
            if(matrices.Count==0)return;
            void Send(RenderParams how,Mesh mesh,Matrix4x4[] at,Vector4[] tint,int count){
                if(info!=null){tintBlock.SetVectorArray(tintId,tint);how.matProps=tintBlock;}
                Graphics.RenderMeshInstanced(how,mesh,0,at,count);
            }
            var rp=new RenderParams(mat){shadowCastingMode=shadow&&Quality!=0?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=shadow,lightProbeUsage=LightProbeUsage.Off};
            int n=0,f=0;
            var bounds=m.bounds;
            float radius=bounds.extents.magnitude+Max(10,bounds.max.y*.8f);
            float threshold=Quality==0?105:Quality==1?175:Quality==2?290:440;
            for(int i=0;i<matrices.Count;i++){
                var model=matrices[i];
                var center=model.MultiplyPoint3x4(bounds.center);
                if(!Crowd.Visible(center,radius))continue;
                var tint=info?.Owner[i]!=null?InfoTint(t,info.Owner[i],info.Twin[i]):Vector4.zero;
                if(far!=null&&Crowd.DistanceSquared(center)>threshold*threshold){
                    farTints[f]=tint;farUpload[f++]=model;
                    if(f==Pack){Send(rp,far,farUpload,farTints,f);f=0;}
                }else{
                    tints[n]=tint;upload[n++]=model;
                    if(n==Pack){Send(rp,m,upload,tints,n);n=0;}
                }
            }
            if(n>0)Send(rp,m,upload,tints,n);
            if(f>0)Send(rp,far,farUpload,farTints,f);
        }
        // Gebäudefarbe in der gewählten Infoansicht. Zwei zusammengefasste Häuser zeigen den Mittelwert.
        static readonly Color neutral=new Color(.62f,.66f,.70f),provider=new Color(.20f,.56f,1f);
        Vector4 InfoTint(Town t,Lot a,Lot twin){
            Color Of(Lot b){
                if(Layer==8)return neutral;
                if(Layer==15){int d=(int)t.DistrictAt(b.P);return d==0?neutral:ModelLibrary.ColorOf(DistrictColors[d]);}
                float s=Score(t,b,Layer);return s<0?provider:Ramp(s);
            }
            var c=Of(a);if(twin!=null)c=Color.Lerp(c,Of(twin),.5f);
            Vector4 v=c.linear;v.w=Crowd.Info;return v;
        }
        public string ModelOf(Lot b)=>b.Model;
        public static Color Ramp(float t){t=Clamp01(t);var red=ModelLibrary.ColorOf("ec5242");var yel=ModelLibrary.ColorOf("fbb455");var grn=ModelLibrary.ColorOf("54be76");return t<.5f?Color.Lerp(red,yel,t*2):Color.Lerp(yel,grn,t*2-1);}
        // Shared by the legend and the map. A negative score denotes a provider.
        public float Score(Town t,Lot b,int layer){
            if(b.Fire)return 0;
            switch(layer){
                case 1:return b.Mood*.01f;
                case 2:return b.Service?.Output[0]>0 && t.Output(b,0)>0?-1:b.Supply[0]?1:0;
                case 3:return b.Service?.Output[1]>0 && t.Output(b,1)>0?-1:b.Supply[1]?1:0;
                case 4:return (b.Service?.Output[2]>0||b.Service?.Output[3]>0)&&Town.Operational(b)?-1:
                    (b.Supply[2]?.5f:0)+(b.Supply[3]?.5f:0);
                case 5:return b.Value*.01f;
                case 6:return Clamp01(1-b.Pollution*.01f);
                case 7:return Clamp01(1-b.Noise*.01f);
                case 8:return TrafficScore(t.Link(b.StreetId));
                case 9:case 10:case 11:case 12:case 13:
                    string cover=layer==9?"schule":layer==10?"klinik":layer==11?"feuer":layer==12?"polizei":"park";
                    if(b.Service?.Cover==cover&&Town.Operational(b))return -1;
                    return t.Coverage(b,cover);
                case 14:return b.WaterDepth>.05f?0:InverseLerp(0,2,b.Y-t.Sea);
                default:return 1;
            }
        }
        static float TrafficScore(Road r)=>Clamp01(1-r.Flow/(r.Half*2.4f));
        void DrawNetwork(Town t){
            network.Clear();bool traffic=Layer==8;
            foreach(var r in t.Roads){
                bool line=Layer==2?r.PowerLine:r.WaterLine;
                var ink=Ink(traffic?Ramp(TrafficScore(r)):!line?ModelLibrary.ColorOf("ec5242"):Layer==2?new Color(1,.80f,.25f):new Color(.25f,.66f,1),traffic?.78f:.92f);
                for(int i=0;i<r.Last;i+=3){
                    int j=Min(i+3,r.Last);
                    var a=V(r.Points[i],r.H[i]);var b=V(r.Points[j],r.H[j]);
                    network.Add(Matrix4x4.TRS((a+b)*.5f+Vector3.up*.29f,Quaternion.LookRotation(b-a),
                        new Vector3(traffic?r.Half*1.5f:1.7f,1,(a-b).magnitude)),ink);
                }
            }
            network.Draw(square,pipe,false,false);
        }
        static readonly Vector4 headlight=new Vector4(1,.88f,.66f,.26f);
        public void Hologram(Mesh mesh,Matrix4x4 matrix,bool good=true){holoMesh=mesh;holoMatrix=matrix;holoGood=good;}
        public void Render(Town t,float hour,float dt){
            if(t!=current||t.Version!=last)Rebuild(t);
            Sky.Update(t,hour,dt);
            bool dark=Sky.Night>.2f,shadows=Quality>0;
            Crowd.BeginView(eye);
            foreach(var batch in movingKit.Values)batch.Clear();blueGlow.Clear();
            Construction(t);Transport(t);
            foreach(var kv in batches)Draw(Library[kv.Key],Library.Surface,kv.Value.At,true,Library.Distant(kv.Key),Layer>0?kv.Value:null,t);
            DrawStreetscape(t);
            if(holoMesh){ghost.One(holoMesh,Library.Surface,holoMatrix,holoGood?ghostGood:ghostBad);holoMesh=null;}
            wagons.Clear();foreach(var list in fleet)list.Clear();
            carGlow.Clear();
            if(Layer==8||Layer==2||Layer==3||Layer==4)DrawNetwork(t);
            if(ShowZones)parcels.Draw(square,plate,false,false);
            if(Layer==15)DrawDistricts(t);
            Drape.Flush(square,plate);
            // Regional traffic continues across the map even before the first
            // street is built. Imported goods and residents use routed trips below.
            foreach(var r in t.Roads)if(r.Region==RegionalRoad.Main&&!r.Flooded){
                for(int lane=0;lane<2;lane++){
                    int count=lane==0?32:21;
                    float speed=(lane==0?21:27)*(t.Weather==3?.64f:t.Weather==2?.82f:1);
                    for(int j=0;j<count;j++){
                        int id=r.Id*1000+lane*100+j;
                        float s=Repeat((j+.82f*Landscape.Hash(id,6,9))*r.Length/count+t.TrafficClock*speed,r.Length);
                        var p=r.At(s,out var y,out var dir)+dir.Left*(lane==0?-1.98f:1.98f);
                        var pos=V(p,y+.045f);
                        if((pos-Look).sqrMagnitude>Max(650*650,Distance*Distance*3))continue;
                        var turn=Facing(dir);
                        bool truck=lane==0&&id%5==1;
                        var batch=truck?fleet[1]:id%3==0?wagons:fleet[0];
                        batch.Add(Matrix4x4.TRS(pos,turn,Vector3.one),truck?company[1]:paints[id%paints.Length]);
                        if(dark)carGlow.Add(Matrix4x4.TRS(pos+turn*new Vector3(0,.12f,8),turn,new Vector3(5.4f,1,17)),headlight);
                    }
                }
            }
            foreach(var v in t.Cars){
                if(v.Kind==6){Life.AddWalker(v,t.TrafficClock,Distance);continue;}
                var position=V(v.P,v.Y+.05f);var turn=Facing(v.Direction);
                MotorLights(t,v,position,turn);
                (v.Kind==0&&v.Id%3==0?wagons:fleet[v.Kind]).Add(Matrix4x4.TRS(position,turn,Vector3.one),v.Kind==0?paints[(int)(Landscape.Hash(v.Id,3,8)*paints.Length)]:company[v.Kind]);
                if(dark)carGlow.Add(Matrix4x4.TRS(position+turn*new Vector3(0,.12f,v.Kind==0?8:11),turn,new Vector3(5.4f,1,17)),headlight);
            }
            for(int k=0;k<6;k++)fleet[k].Draw(Library["car"+k],Library.Surface);
            wagons.Draw(Library["kombi"],Library.Surface);
            foreach(var item in movingKit)if(item.Value.Count>0)item.Value.Draw(Library[item.Key],Library.Surface,shadows);
            blueGlow.Draw(square,pools,false,false);
            Life.DrawWalkers(shadows);
            Life.Update(t,hour,dt,Speed,Sky.Water.transform.position.y,Look,Distance,shadows);
            if(dark){lampGlow.Draw(square,pools,false,false);carGlow.Draw(square,pools,false,false);}
            if(Sky.Fall>.02f)Graphics.RenderMesh(new RenderParams(weather){worldBounds=new Bounds(Look,Vector3.one*5000)},drops,0,Matrix4x4.identity);
            rotors.Clear();
            foreach(var b in t.Lots)if(b.Built&&b.Key=="wind"){
                var p=V(b.P+b.Front*2.3f,b.Y+26.3f);
                rotors.Add(Matrix4x4.TRS(p,Facing(b.Front)*Quaternion.AngleAxis(RotorAngle(t,b),Vector3.forward),Vector3.one),Layer>0?InfoTint(t,b,null):Vector4.zero);
            }
            rotors.Draw(Library["rotor"],Library.Surface,shadows);
        }
        int districtsAt=-1;
        void DrawDistricts(Town t){
            if(districtsAt!=t.DistrictVersion){
                districtsAt=t.DistrictVersion;patches.Clear();
                for(int i=0;i<t.Districts.Length;i++){
                    int kind=t.Districts[i];if(kind==0)continue;
                    var c=Town.BlockCenter(i);if(t.Land.Height(c)<.2f)continue;
                    patches.Add(OnGround(t,c,new Point(0,1),Town.Block-1,Town.Block-1,.4f),Ink(ModelLibrary.ColorOf(DistrictColors[kind]),.34f));
                }
            }
            patches.Draw(square,plate,false,false);
        }
        // Zeichenfläche für Werkzeug-Hinweise (Kreise, Linien, Rahmen, Flächen) – wird jeden Frame neu gefüllt.
        public sealed class DrapePainter{
            readonly GameObject root;readonly Material mat;
            readonly List<LineRenderer> lines=new List<LineRenderer>();
            readonly Crowd plates=new Crowd();readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
            int usedLines;
            public DrapePainter(GameObject parent,Material line){
                root=new GameObject("Drape");root.transform.SetParent(parent.transform,false);mat=line;
            }
            public void Dispose()=>Object.Destroy(root);
            public void Clear(){usedLines=0;foreach(var l in lines)l.enabled=false;plates.Clear();}
            public void Flush(Mesh quad,Material plate){if(plates.Count>0)plates.Draw(quad,plate,false,false);}
            void Paint(LineRenderer line,Color col){block.SetVector(tintId,Ink(col,col.a));line.SetPropertyBlock(block);}
            LineRenderer NextLine(){
                LineRenderer r;
                if(usedLines<lines.Count)r=lines[usedLines];
                else{var go=new GameObject("Linie");go.transform.SetParent(root.transform,false);r=go.AddComponent<LineRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.useWorldSpace=true;lines.Add(r);}
                usedLines++;r.enabled=true;r.loop=false;return r;
            }
            static Vector3 V(Point p,float y)=>new Vector3(p.X,y,p.Z);
            // Über Wasser liegt die Linie auf dem Wasserspiegel, sonst wären Fährlinien und Reichweiten am Ufer unsichtbar.
            static Vector3 Over(Town t,Point p)=>V(p,Max(t.Land.Height(p),t.Sea)+.35f);
            public void Ring(Town t,Point c,float radius,float width,Color col){
                int n=Clamp(CeilToInt(radius*.8f),48,220);
                var r=NextLine();r.loop=true;r.startWidth=r.endWidth=width;r.positionCount=n;
                for(int i=0;i<n;i++){float a=i*2*PI/n;r.SetPosition(i,Over(t,new Point(c.X+Cos(a)*radius,c.Z+Sin(a)*radius)));}
                Paint(r,col);
            }
            public void Segment(Town t,Point a,Point b,float width,Color col){
                int n=Clamp(CeilToInt((b-a).Length/6),16,200);
                var r=NextLine();r.startWidth=r.endWidth=width;r.positionCount=n+1;
                for(int i=0;i<=n;i++)r.SetPosition(i,Over(t,Point.Mix(a,b,(float)i/n)));
                Paint(r,col);
            }
            public void Road(Road road,float from,float to,float width,Color col){
                var r=NextLine();r.startWidth=r.endWidth=width;
                int i0=Clamp((int)(from/road.Step),0,road.Last),i1=Clamp((int)(to/road.Step),0,road.Last);
                r.positionCount=Max(2,i1-i0+1);
                for(int i=0;i<r.positionCount;i++){int k=Min(i0+i,road.Last);r.SetPosition(i,V(road.Points[k],road.H[k]+.3f));}
                Paint(r,col);
            }
            public void Frame(Town t,Point c,Point front,float w,float d,float yOff,Color col){
                var r=NextLine();r.loop=true;r.startWidth=r.endWidth=.55f;r.positionCount=16;
                var f=front.Unit;var left=f.Left;
                var corners=new[]{c+left*(w/2)+f*(d/2),c-left*(w/2)+f*(d/2),c-left*(w/2)-f*(d/2),c+left*(w/2)-f*(d/2)};
                for(int i=0;i<16;i++){var p=Point.Mix(corners[i/4],corners[(i/4+1)%4],i%4*.25f);r.SetPosition(i,V(p,t.Land.Height(p)+yOff));}
                Paint(r,col);
            }
            // Lage und Neigung folgen dem Gelände
            public void Plate(Town t,Point c,Point front,float w,float d,float lift,Color col)=>plates.Add(OnGround(t,c,front,w,d,lift),Ink(col,col.a));
        }
        public void Dispose(){
            ClearForest();Sky.Dispose();Library.Dispose();Drape.Dispose();foreach(var m in streetMeshes)Object.Destroy(m);Object.Destroy(square);Object.Destroy(wake);Object.Destroy(drops);Object.Destroy(Root);
            Object.Destroy(pools);Object.Destroy(weather);Object.Destroy(trail);Object.Destroy(steam);Object.Destroy(fronts);
            foreach(var m in new[]{plate,stroke,pipe})Object.Destroy(m);
        }
    }
}
