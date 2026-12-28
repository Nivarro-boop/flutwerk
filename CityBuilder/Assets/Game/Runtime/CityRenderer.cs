using System;
using System.Collections.Generic;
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
    public sealed class CityRenderer : IDisposable
    {
        public readonly EnvironmentView Sky;
        public readonly ModelLibrary Library;
        public readonly GameObject Root=new GameObject("Stadt");
        readonly MeshFilter streets;
        readonly Material overlay;
        readonly Material[] zones=new Material[5];
        readonly Mesh square,wake;
        readonly Material trail;
        Mesh roads;
        int terrain=-1,last=-1,roadCount=-1;
        Town current;
        readonly List<Entity> forest=new List<Entity>();
        readonly Dictionary<string,List<Matrix4x4>> batches=new Dictionary<string,List<Matrix4x4>>();
        readonly List<Matrix4x4>[] heat=new List<Matrix4x4>[5];
        readonly Crowd[] fleet=new Crowd[6];
        readonly Crowd lampGlow=new Crowd(),carGlow=new Crowd();
        readonly Material pools,weather;
        readonly Mesh drops;
        public readonly Life Life;
        public readonly DrapePainter Drape;
        Mesh holoMesh;Matrix4x4 holoMatrix;bool holoGood=true;Material holoMatte;
        readonly Matrix4x4[] upload=new Matrix4x4[1023];
        static readonly Vector4[] paints=System.Array.ConvertAll(new[]{"d9562f","2f8f83","f1ede4","3d6f9e","e0a82e","5b6670","8f9ea1","b9a27f","274653"},h=>Crowd.Tint(h,Crowd.Whole));
        static readonly Vector4[] company=System.Array.ConvertAll(new[]{"ffffff","ffffff","e8a13c","e4572e","ffffff","2e86ab"},h=>Crowd.Tint(h,Crowd.Whole));
        readonly List<Vector4> trees=new List<Vector4>();
        public int Layer;
        public bool ShowZones;
        public static readonly string[] DistrictColors={"9aa39b","529ee7","f7c64b","b08cf0","54be76"};
        public int Quality=2;
        // Vom Spieler gesetzt: Tempo der Stadt und wohin die Kamera schaut
        public int Speed;
        public Vector3 Look;
        public float Distance=300;
        public CityRenderer(Camera camera,byte[] pack){
            Sky=new EnvironmentView(camera);
            Library=new ModelLibrary(pack,Array.Empty<string>());
            streets=Root.AddComponent<MeshFilter>();
            Root.AddComponent<MeshRenderer>().sharedMaterial=Library.Surface;
            overlay=Resources.Load<Material>("Unlit");
            for(int i=0;i<zones.Length;i++){
                zones[i]=new Material(overlay){enableInstancing=true};
                SetColor(zones[i],new[]{"54be76","529ee7","fbb455","ae80e5","ec5242"}[i]);
                heat[i]=new List<Matrix4x4>();
            }
            square=new Mesh{name="Grundfläche",vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)},
                uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)},triangles=new[]{0,1,2,0,2,3}};
            square.RecalculateNormals();
            for(int i=0;i<fleet.Length;i++)fleet[i]=new Crowd();
            var effects=Resources.Load<Material>("Effects");
            pools=new Material(effects){enableInstancing=true};pools.SetFloat("_Mode",1);
            weather=new Material(effects){enableInstancing=false};weather.SetFloat("_Mode",2);
            wake=new Mesh{name="Kielwasser",vertices=new[]{new Vector3(-.5f,0,0),new Vector3(-.5f,0,1),new Vector3(.5f,0,1),new Vector3(.5f,0,0)},uv=square.uv,triangles=square.triangles};
            trail=new Material(effects){enableInstancing=true};trail.SetFloat("_Mode",0);
            Life=new Life(Library,trail,wake);drops=Drops(7000);
            Drape=new DrapePainter(Root,overlay);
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
        public static void SetColor(Material m,string hex){
            m.SetColor("_UnlitColor",ModelLibrary.ColorOf(hex)*1.3f);
            m.SetFloat("_UnlitExposureWeight",0);
        }
        void ClearForest(){
            var world=World.DefaultGameObjectInjectionWorld;
            if(world!=null&&world.IsCreated&&forest.Count>0){
                using var all=new NativeArray<Entity>(forest.ToArray(),Allocator.Temp);
                world.EntityManager.DestroyEntity(all);
            }
            forest.Clear();
        }
        void GenerateForest(Town t){
            ClearForest();trees.Clear();
            // The occupancy raster avoids testing every tree against every road or house.
            int side=512;var blocked=new bool[side*side];
            void Block(Point p,float radius){
                int x=(int)((p.X+1024)/4),z=(int)((p.Z+1024)/4),r=CeilToInt(radius/4);
                for(int j=Max(0,z-r);j<=Min(side-1,z+r);j++)
                for(int i=Max(0,x-r);i<=Min(side-1,x+r);i++)blocked[i+j*side]=true;
            }
            foreach(var r in t.Roads)foreach(var p in r.Points)Block(p,r.Half+1);
            foreach(var b in t.Lots)Block(b.P,Max(b.Width,b.Depth)*.58f);
            int budget=Quality==0?2600:Quality==1?5200:Quality==2?9300:14500;
            for(int i=0;i<budget*5 && trees.Count<budget;i++){
                float x=Landscape.Hash(i,1,t.Land.Seed)*2044-1022,z=Landscape.Hash(i,2,t.Land.Seed)*2044-1022;
                float y=t.Land.Height(x,z);
                if(y<1.32f || blocked[(int)((x+1024)/4)+side*(int)((z+1024)/4)])continue;
                float u=Landscape.Hash(i,3,t.Land.Seed);
                if(t.Land.Noise(x/145,z/145,2)<.39f+.32f*u)continue;
                trees.Add(new Vector4(x,y,z,.84f+u*1.1f));
            }
            var world=World.DefaultGameObjectInjectionWorld;
            if(world==null||!world.IsCreated||world.GetExistingSystemManaged<EntitiesGraphicsSystem>()==null){
                foreach(var p in trees)Add("tree1",Matrix4x4.TRS(p,Quaternion.identity,Vector3.one*p.w));
                return;
            }
            var em=world.EntityManager;
            var array=new RenderMeshArray(new[]{Library.Surface},new[]{Library["tree0"],Library["tree1"],Library["tree2"]});
            var prototype=em.CreateEntity();
            var desc=new RenderMeshDescription(ShadowCastingMode.On,true);
            RenderMeshUtility.AddComponents(prototype,em,desc,array,MaterialMeshInfo.FromRenderMeshArrayIndices(0,0));
            using var entities=em.Instantiate(prototype,trees.Count,Allocator.Temp);
            for(int i=0;i<trees.Count;i++){
                var p=trees[i];var e=entities[i];
                var type=p.y<1.92f?2:p.y>8||i%4==0?0:1;
                em.SetComponentData(e,MaterialMeshInfo.FromRenderMeshArrayIndices(0,type));
                em.SetComponentData(e,new LocalToWorld{Value=float4x4.TRS(new float3(p.x,p.y,p.z),quaternion.RotateY(p.w*19),new float3(p.w))});
                forest.Add(e);
            }
            em.DestroyEntity(prototype);
        }
        public static Quaternion Facing(Point p)=>Quaternion.LookRotation(V(p,0));
        void Add(string key,Matrix4x4 matrix){
            if(!batches.TryGetValue(key,out var list))batches[key]=list=new List<Matrix4x4>();
            list.Add(matrix);
        }
        public void Reset(){last=terrain=roadCount=-1;}
        void Rebuild(Town t){
            if(current!=t){Reset();current=t;}
            if(terrain!=t.TerrainVersion){Sky.Build(t.Land);terrain=t.TerrainVersion;}
            last=t.Version;
            if(roadCount!=t.Roads.Count || last!=0){
                if(roads)Object.Destroy(roads);
                var geometry=new Viaduct();
                foreach(var r in t.Roads)geometry.Add(t,r);
                geometry.Crossings(t.Graph);
                roads=geometry.Finish();streets.sharedMesh=roads;roadCount=t.Roads.Count;
            }
            batches.Clear();lampGlow.Clear();Houses(t);
            foreach(var r in t.Roads)for(float s=18;s<r.Length-12;s+=34){
                bool cross=false;
                foreach(var mark in t.Graph.Marks[r.Id])if(Abs(mark.s-s)<mark.node.Radius+3)cross=true;
                if(cross||r.Elevated(s))continue;
                var p=r.At(s,out var y,out var dir);
                float sign=((int)(s/34)%2==0?1:-1);
                Add("lamp",Matrix4x4.TRS(V(p+dir.Left*(sign*(r.Half-.51f)),y+.1f),Facing(dir.Left*(-sign)),Vector3.one));
                lampGlow.Add(Matrix4x4.TRS(V(p+dir.Left*(sign*(r.Half-2.2f)),y+.2f),Quaternion.identity,new Vector3(19,1,19)),new Vector4(1,.66f,.32f,.42f));
            }
            GenerateForest(t);Life.Build(t);
        }
        // Zwei gleiche Häuser nebeneinander werden zu einem breiten Gebäude; an den Grundstücken ändert sich nichts.
        void Houses(Town t){
            var rows=new Dictionary<(int,int),List<Lot>>();
            foreach(var l in t.Lots){
                if(!l.Built)continue;
                if(l.Service!=null||!l.Dense||!Library.Has(l.Model+"w")){House(l);continue;}
                if(!rows.TryGetValue((l.StreetId,l.Side),out var row))rows[(l.StreetId,l.Side)]=row=new List<Lot>();
                row.Add(l);
            }
            foreach(var row in rows.Values){
                row.Sort((a,b)=>a.S.CompareTo(b.S));
                for(int i=0;i<row.Count;i++){
                    var a=row[i];var b=i+1<row.Count?row[i+1]:null;
                    if(b!=null&&a.Key==b.Key&&a.Level==b.Level&&!a.Fire&&!b.Fire&&Abs(b.S-a.S-16)<.6f&&Abs(a.Y-b.Y)<.3f&&a.Front.Dot(b.Front)>.998f){
                        Add(a.Model+"w",Matrix4x4.TRS(V((a.P+b.P)*.5f,Min(a.Y,b.Y)),Facing(a.Front),Vector3.one));i++;
                    }else House(a);
                }
            }
        }
        void House(Lot l)=>Add(l.Model,Matrix4x4.TRS(V(l.P,l.Y),Facing(l.Front),Vector3.one));
        void Draw(Mesh m,Material mat,List<Matrix4x4> matrices,bool shadow=true){
            var rp=new RenderParams(mat){shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=shadow,lightProbeUsage=LightProbeUsage.Off};
            for(int i=0;i<matrices.Count;i+=1023){
                int n=Min(1023,matrices.Count-i);matrices.CopyTo(i,upload,0,n);
                Graphics.RenderMeshInstanced(rp,m,0,upload,n);
            }
        }
        public string ModelOf(Lot b)=>b.Model;
        public static Color Ramp(float t){t=Clamp01(t);var red=ModelLibrary.ColorOf("ec5242");var yel=ModelLibrary.ColorOf("fbb455");var grn=ModelLibrary.ColorOf("54be76");return t<.5f?Color.Lerp(red,yel,t*2):Color.Lerp(yel,grn,t*2-1);}
        public float Score(Town t,Lot b,int layer){
            if(b.Fire)return 0;
            switch(layer){
                case 1:return b.Mood;
                case 2:return b.Supply[0]&&b.Supply[1]?100:0;
                case 3:return b.Value;
                case 4:return 100-b.Pollution;
                case 5:return 100-t.Link(b.StreetId).Flow*7;
                case 6:return t.Coverage(b,"schule")*100;
                case 7:return t.Coverage(b,"klinik")*100;
                default:return b.Y*23;
            }
        }
        public void Hologram(Mesh mesh,Matrix4x4 matrix,bool good=true){holoMesh=mesh;holoMatrix=matrix;holoGood=good;}
        public void Render(Town t,float hour,float dt){
            if(t!=current||t.Version!=last)Rebuild(t);
            Sky.Update(t,hour,dt);
            bool dark=Sky.Night>.2f,shadows=Quality>0;
            for(int i=0;i<zones.Length;i++)zones[i].SetColor("_UnlitColor",ModelLibrary.ColorOf(new[]{"54be76","529ee7","fbb455","ae80e5","ec5242"}[i]).linear*Lerp(6,11500,Clamp01(t.Sun*3)));
            foreach(var kv in batches)Draw(Library[kv.Key],Library.Surface,kv.Value);
            if(holoMesh){holoMatte??=new Material(overlay);SetColor(holoMatte,holoGood?"54d7e8":"ec5242");Graphics.RenderMesh(new RenderParams(holoMatte),holoMesh,0,holoMatrix);holoMesh=null;}
            foreach(var list in fleet)list.Clear();
            foreach(var list in heat)list.Clear();
            carGlow.Clear();
            foreach(var v in t.Cars){
                if(v.Kind==6){Life.AddWalker(v,t.TrafficClock,Distance);continue;}
                var position=V(v.P,v.Y+.05f);var turn=Facing(v.Direction);
                fleet[v.Kind].Add(Matrix4x4.TRS(position,turn,Vector3.one),v.Kind==0?paints[(int)(Landscape.Hash(v.Id,3,8)*paints.Length)]:company[v.Kind]);
                if(dark)carGlow.Add(Matrix4x4.TRS(position+turn*new Vector3(0,.12f,v.Kind==0?7.5f:10.5f),turn,new Vector3(6.5f,1,13)),new Vector4(1,.90f,.72f,.5f));
            }
            for(int k=0;k<6;k++)fleet[k].Draw(Library["car"+k],Library.Surface);
            Life.DrawWalkers(shadows);
            Life.Update(t,hour,dt,Speed,Sky.Water.transform.position.y,Look,Distance,shadows);
            if(dark){lampGlow.Draw(square,pools,false,false);carGlow.Draw(square,pools,false,false);}
            if(Sky.Fall>.02f)Graphics.RenderMesh(new RenderParams(weather){worldBounds=new Bounds(Look,Vector3.one*5000)},drops,0,Matrix4x4.identity);
            foreach(var b in t.Lots){
                if(b.Key=="wind"){
                    var p=V(b.P+b.Front*2.3f,b.Y+26.3f);
                    Graphics.RenderMesh(new RenderParams(Library.Surface),Library["rotor"],0,Matrix4x4.TRS(p,Facing(b.Front)*Quaternion.AngleAxis(t.TrafficClock*t.Wind*76+b.Id,Vector3.forward),Vector3.one));
                }
                if(b.Built&&Layer==0&&!b.Fire)continue;
                if(!b.Built&&Layer==0&&!ShowZones)continue;
                int color=Max(0,Town.Zones.IndexOf(b.Key));
                if(b.Built){
                    float score=Layer==1?b.Mood:Layer==2?(b.Supply[0]&&b.Supply[1]?100:0):Layer==3?b.Value:Layer==4?100-b.Pollution:Layer==5?100-t.Link(b.StreetId).Flow*7:Layer==6?t.Coverage(b,"schule")*100:Layer==7?t.Coverage(b,"klinik")*100:b.Y*23;
                    color=b.Fire||score<35?4:score<65?2:0;
                }
                float h=b.Built?Library[b.Model].bounds.max.y+.45f:.16f;
                heat[color].Add(Matrix4x4.TRS(V(b.P,b.Y+h),Facing(b.Front),new Vector3(b.Width,1,b.Depth)));
            }
            for(int i=0;i<5;i++)Draw(square,zones[i],heat[i],false);
        }
        // Zeichenfläche für Werkzeug-Hinweise (Kreise, Linien, Rahmen, Flächen) – wird jeden Frame neu gefüllt.
        public sealed class DrapePainter{
            readonly GameObject root;readonly Material mat;readonly Mesh quad;
            readonly List<LineRenderer> lines=new List<LineRenderer>();readonly List<MeshRenderer> plates=new List<MeshRenderer>();
            int usedLines,usedPlates;
            public DrapePainter(GameObject parent,Material baseMat){
                root=new GameObject("Drape");root.transform.SetParent(parent.transform,false);
                mat=new Material(baseMat);
                quad=new Mesh{name="DrapeQuad",vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)},uv=new[]{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero},triangles=new[]{0,1,2,0,2,3}};
                quad.RecalculateBounds();
            }
            public void Dispose(){Object.Destroy(root);Object.Destroy(mat);Object.Destroy(quad);}
            public void Clear(){usedLines=0;usedPlates=0;foreach(var l in lines)l.gameObject.SetActive(false);foreach(var p in plates)p.gameObject.SetActive(false);}
            static void Paint(GameObject go,Color col){var pb=new MaterialPropertyBlock();pb.SetColor("_UnlitColor",col);go.GetComponent<Renderer>().SetPropertyBlock(pb);}
            LineRenderer NextLine(){
                LineRenderer r;
                if(usedLines<lines.Count)r=lines[usedLines];
                else{var go=new GameObject("Linie");go.transform.SetParent(root.transform,false);r=go.AddComponent<LineRenderer>();r.material=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.useWorldSpace=true;lines.Add(r);}
                usedLines++;r.gameObject.SetActive(true);r.loop=false;return r;
            }
            static Vector3 V(Point p,float y)=>new Vector3(p.X,y,p.Z);
            public void Ring(Town t,Point c,float radius,float width,Color col){
                var r=NextLine();r.loop=true;r.startWidth=r.endWidth=width;r.positionCount=49;
                for(int i=0;i<49;i++){float a=i/48f*2*PI;var p=new Point(c.X+Cos(a)*radius,c.Z+Sin(a)*radius);r.SetPosition(i,V(p,t.Land.Height(p)+.35f));}
                Paint(r.gameObject,col);
            }
            public void Segment(Town t,Point a,Point b,float width,Color col){
                var r=NextLine();r.startWidth=r.endWidth=width;r.positionCount=17;
                for(int i=0;i<17;i++){var p=Point.Mix(a,b,i/16f);r.SetPosition(i,V(p,t.Land.Height(p)+.35f));}
                Paint(r.gameObject,col);
            }
            public void Road(Road road,float from,float to,float width,Color col){
                var r=NextLine();r.startWidth=r.endWidth=width;
                int i0=Clamp((int)(from/road.Step),0,road.Last),i1=Clamp((int)(to/road.Step),0,road.Last);
                r.positionCount=Max(2,i1-i0+1);
                for(int i=i0;i<=i1;i++)r.SetPosition(i-i0,V(road.Points[i],road.H[i]+.3f));
                Paint(r.gameObject,col);
            }
            public void Frame(Town t,Point c,Point front,float w,float d,float yOff,Color col){
                var r=NextLine();r.loop=true;r.startWidth=r.endWidth=.35f;r.positionCount=5;
                var f=front.Unit;var left=new Point(-f.Z,f.X);
                var corners=new[]{c+left*(w/2)+front*(d/2),c-left*(w/2)+front*(d/2),c-left*(w/2)-front*(d/2),c+left*(w/2)-front*(d/2),c+left*(w/2)+front*(d/2)};
                for(int i=0;i<5;i++)r.SetPosition(i,V(corners[i],t.Land.Height(corners[i])+yOff));
                Paint(r.gameObject,col);
            }
            public void Plate(Town t,Point c,Point front,float w,float d,float y,Color col){
                MeshRenderer mr;
                if(usedPlates<plates.Count)mr=plates[usedPlates];
                else{var go=new GameObject("Flaeche");go.transform.SetParent(root.transform,false);var mf=go.AddComponent<MeshFilter>();mf.sharedMesh=quad;mr=go.AddComponent<MeshRenderer>();mr.material=mat;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;plates.Add(mr);}
                usedPlates++;mr.gameObject.SetActive(true);
                float yaw=Atan2(front.X,front.Z)*Rad2Deg;
                mr.transform.SetPositionAndRotation(V(c,y),Quaternion.Euler(0,yaw,0));
                mr.transform.localScale=new Vector3(w,1,d);
                Paint(mr.gameObject,col);
            }
        }
        public void Dispose(){
            ClearForest();Sky.Dispose();Library.Dispose();Drape.Dispose();Object.Destroy(roads);Object.Destroy(square);Object.Destroy(wake);Object.Destroy(drops);Object.Destroy(Root);
            Object.Destroy(pools);Object.Destroy(weather);Object.Destroy(trail);
            foreach(var m in zones)Object.Destroy(m);
        }
    }
}
