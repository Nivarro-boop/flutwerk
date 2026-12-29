using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Flutwerk.Viaduct;
using Random=System.Random;

namespace Flutwerk
{
    // Fußgänger, Möwen und Boote. Reine Darstellung: Die Simulation weiß davon nichts und wird nicht verändert.
    public sealed class Life
    {
        const int Peds=900,Birds=9,Cell=6,Grid=(2*Landscape.Half+Cell-1)/Cell;
        static readonly int[] fleetSize={14,10,5};
        static readonly Vector4[] shirts=Colors("c8452f","2f7f8f","e8e2d4","33485f","d9a03a","6f8f5a","8a5a7a","5b6670","b9785a","274653","d8c4b0","7a2f35");
        static readonly Vector4[] brollies=Colors("24323a","c8452f","2f7f8f","d9a03a","5a4a78","30363a");
        static readonly Vector4[] hulls=Colors("ffffff","f3ead6","dfeaf0","f0d3c2","cfe0d8");
        static readonly Vector4[] teams=Colors("d13a28","f4f1e8");
        static Vector4[] Colors(params string[] hex)=>Array.ConvertAll(hex,h=>Crowd.Tint(h,Crowd.Part));

        // Aufenthaltsorte auf Plätzen in Gebäudekoordinaten (x, z)
        sealed class Place{
            public int N;public float Y=.28f;public bool Run,Free,Loop;public Func<float,float,Vector2> At;
        }
        static Place Ring(int n,float r,float y=.3f)=>new Place{N=n,Y=y,Loop=true,At=(t,u)=>new Vector2(Sin(t*2*PI),Cos(t*2*PI))*(r+u)};
        static Place Field(int n,float x,float z,float w,float d,float y,bool run=false)=>new Place{N=n,Y=y,Run=run,Free=true,At=(t,u)=>new Vector2(x+(t-.5f)*w,z+u*d)};
        static Place Way(int n,Func<float,Vector2> f,float w,float y=.28f)=>new Place{N=n,Y=y,At=(t,u)=>f(t)+new Vector2(u*w,u*w*.4f)};
        static readonly Dictionary<string,Place[]> places=new Dictionary<string,Place[]>{
            ["bahnhof"]=new[]{Way(18,t=>new Vector2(32*t-16,10),1,.21f)},
            ["metro"]=new[]{Way(10,t=>new Vector2(t*16-8,5.4f),1,.22f)},
            ["stadion"]=new[]{Field(20,0,0,32,17,.47f,true),Way(18,t=>new Vector2(t*41-20,28),1,.25f)},
            ["airport"]=new[]{Way(24,t=>new Vector2(56*t-28,31),1.2f,.25f)},
            ["markt"]=new[]{Ring(16,6.6f,.24f)},["platz"]=new[]{Ring(7,5.7f)},["sport"]=new[]{Field(12,0,1.6f,30,15,.3f,true)},
            ["schule"]=new[]{Field(9,-10.6f,6.4f,13,6,.28f,true)},["bad"]=new[]{Field(8,-4,10.6f,26,4,.22f)},
            ["park"]=new[]{Way(14,t=>{float v=.03f+t*.94f;return new Vector2(8.4f+Sin(v*7)*2,23-v*46);},1.4f),
                Way(8,t=>new Vector2(-22+t*44,-10.6f+Sin((t*44+1)/46*6)*1.6f),1.2f)},
            ["uni"]=new[]{Way(12,t=>new Vector2(0,22-t*23),2)},["spiel"]=new[]{Way(6,t=>new Vector2(-14+t*28,9),1.2f)},
            ["klinik"]=new[]{Way(6,t=>new Vector2(-20+t*34,13.4f),1.4f,.22f)},["bibliothek"]=new[]{Way(5,t=>new Vector2(-12+t*24,10.8f),1.2f,.22f)}};

        // Gehwegabschnitt zwischen zwei Kreuzungen
        sealed class Walkway{public Road Road;public float A,B,Weight;public Junction Start,End;public Vector3 Middle;}
        sealed class Spot{public Lot Lot;public Place Place;public int Count;}
        sealed class Ped{
            public int Kind,Tone,Side=1,Dir=1;public Walkway Way;public Spot Spot;public Vector3 P,Goal;
            public float T,S,Off,Yaw,Speed,Phase,Size,Hold;public bool Free,Leave;
        }
        sealed class Boat{public int Kind,Tone;public float X,Z,Yaw,Want,V,Think,Size,Roll,Stuck;}
        sealed class Flock{public float X,Z,Y=20,R=16;public bool Ok;public int Boat=-1;}

        readonly Random random=new Random(77);
        readonly byte[] nav=new byte[Grid*Grid],deep=new byte[Grid*Grid]; // 0 gesperrt, 1 frei, 2 unter Brücken: nur flache Boote
        Landscape sounded;int soundedAt=-1; // für welchen Geländestand die Wassertiefe gilt
        readonly List<Walkway> ways=new List<Walkway>(),pool=new List<Walkway>();
        readonly Dictionary<Junction,List<Walkway>> corners=new Dictionary<Junction,List<Walkway>>();
        readonly HashSet<Walkway> valid=new HashSet<Walkway>();
        readonly List<Spot> spots=new List<Spot>();
        readonly List<Ped> peds=new List<Ped>();
        readonly List<Boat> boats=new List<Boat>();
        readonly List<Flock> flocks=new List<Flock>();
        readonly Crowd[] people={new Crowd(),new Crowd(),new Crowd(),new Crowd()};
        readonly Crowd[] fleet={new Crowd(),new Crowd(),new Crowd()};
        readonly Crowd umbrellas=new Crowd(),gulls=new Crowd(),wakes=new Crowd();
        readonly ModelLibrary library;
        readonly Material effects;
        readonly Mesh quad;
        Town city;
        float clock,scan,poolSum,rain,calm=1,day=1,level;
        int want;
        public int People=>peds.Count;
        public int Boats=>boats.Count;
        public int Gulls=>gulls.Count;
        public Life(ModelLibrary models,Material effect,Mesh plane){library=models;effects=effect;quad=plane;}
        float Rnd()=>(float)random.NextDouble();
        static float Hash(int n)=>Landscape.Hash(n,5,3);

        public void Reset(){peds.Clear();boats.Clear();flocks.Clear();rain=0;calm=1;}

        // ── Karte: Gehwege, Plätze und befahrbares Wasser neu lesen ──────
        public void Build(Town t){
            if(city!=t){Reset();city=t;}
            scan=0;
            var land=t.Land;
            if(sounded!=land||soundedAt!=t.TerrainVersion){
                sounded=land;soundedAt=t.TerrainVersion;
                System.Threading.Tasks.Parallel.For(0,Grid,j=>{for(int i=0;i<Grid;i++)
                deep[i+j*Grid]=(byte)(i<4||j<4||i>Grid-5||j>Grid-5||land.Height((i+.5f)*Cell-Landscape.Half,(j+.5f)*Cell-Landscape.Half)>-2.4f?0:1);});
            }
            Buffer.BlockCopy(deep,0,nav,0,nav.Length);
            void Mark(Point p,float r,byte value){
                int a=Max(0,FloorToInt((p.X-r+Landscape.Half)/Cell)),b=Min(Grid-1,FloorToInt((p.X+r+Landscape.Half)/Cell));
                int c=Max(0,FloorToInt((p.Z-r+Landscape.Half)/Cell)),d=Min(Grid-1,FloorToInt((p.Z+r+Landscape.Half)/Cell));
                for(int j=c;j<=d;j++)for(int i=a;i<=b;i++)if(nav[i+j*Grid]!=0)nav[i+j*Grid]=value;
            }
            foreach(var r in t.Roads){
                for(int i=0;i<=r.Last;i++)Mark(r.Points[i],r.Half+5,(byte)(r.Deck[i]?2:0));
            }
            foreach(var r in t.Roads)foreach(var span in r.Spans){
                // Pfeiler stehen wie in Viaduct.Bridge
                float start=span.first*r.Step,len=(span.last-span.first)*r.Step;
                int bays=Max(1,CeilToInt(len/(len>=86&&r.Half>=5?156:38)));
                for(int i=1;i<bays;i++){
                    var p=r.At(start+len/bays*i,out _,out var dir);
                    for(float o=-r.Half-3;o<=r.Half+3;o+=3)Mark(p+dir.Left*o,3.2f,0);
                }
            }
            foreach(var b in t.Lots)Mark(b.P,Max(b.Width,b.Depth)*.5f+(b.Key=="hafen"?26:8),0);

            var weight=new Dictionary<int,List<Lot>>();spots.Clear();
            foreach(var b in t.Lots){
                if(!b.Built)continue;
                if(!weight.TryGetValue(b.StreetId,out var list))weight[b.StreetId]=list=new List<Lot>();
                list.Add(b);
                if(places.TryGetValue(b.Key,out var all))foreach(var p in all)spots.Add(new Spot{Lot=b,Place=p});
            }
            ways.Clear();corners.Clear();valid.Clear();
            foreach(var r in t.Roads){
                if(r.Outside||r.Type==Street.Schnellstrasse||r.Type==Street.Radweg)continue;
                var marks=t.Graph.Marks[r.Id];
                for(int i=1;i<marks.Count;i++){
                    var a=marks[i-1];var b=marks[i];
                    float from=a.s+(a.node.Crossing?a.node.Radius+.6f:1.5f),to=b.s-(b.node.Crossing?b.node.Radius+.6f:1.5f);
                    if(to-from<3)continue;
                    var w=new Walkway{Road=r,A=from,B=to,Start=a.node,End=b.node};
                    var m=r.At((from+to)*.5f,out var y,out _);w.Middle=V(m,y);
                    if(weight.TryGetValue(r.Id,out var list))foreach(var l in list)if(l.S>=a.s&&l.S<=b.s)
                        w.Weight+=1+Sqrt(Max(0,l.Residents+l.Staff))*.42f+(l.Key=="C"?2:0);
                    ways.Add(w);valid.Add(w);
                    foreach(var node in new[]{a.node,b.node}){
                        if(!corners.TryGetValue(node,out var c))corners[node]=c=new List<Walkway>();
                        c.Add(w);
                    }
                }
            }
            // Wer schon unterwegs ist, bleibt auf seiner Straße; sonst verschwindet er sanft.
            foreach(var p in peds){
                if(p.Spot!=null){var old=p.Spot;p.Spot=spots.Find(s=>s.Lot==old.Lot&&s.Place==old.Place);if(p.Spot==null)p.Leave=true;}
                else{var old=p.Way;p.Way=ways.Find(w=>w.Road==old.Road&&p.S>=w.A-1&&p.S<=w.B+1);if(p.Way==null)p.Leave=true;}
            }
        }
        bool Free(float x,float z,bool low){
            int i=FloorToInt((x+Landscape.Half)/Cell),j=FloorToInt((z+Landscape.Half)/Cell);
            if(i<0||j<0||i>=Grid||j>=Grid)return false;
            byte v=nav[i+j*Grid];return v==1||low&&v==2&&level<1.35f;
        }

        public void Update(Town t,float hour,float dt,int speed,float water,Vector3 look,float distance,bool shadows){
            clock+=dt;level=water;
            float sp=speed<=0?0:speed==1?1:speed==2?1.5f:2.2f,k=Min(1,dt*.8f);
            int wet=t.Weather==2?1:t.Weather==3?2:0;
            rain+=((wet>0?1:0)-rain)*k;calm+=((wet==2?0:1)-calm)*k;day+=((hour>5.5f&&hour<20.5f?1:0)-day)*k;
            scan-=dt;bool survey=scan<=0;
            if(survey){scan=.8f;Survey(hour,wet,look,distance);}
            Walk(dt,sp,distance);Sail(dt,sp,survey);Fly(dt,look,distance);
            for(int i=0;i<4;i++)people[i].Draw(library["mensch"+i],library.Surface,shadows&&distance<420);
            umbrellas.Draw(library["schirm"],library.Surface,shadows&&distance<420);
            for(int i=0;i<3;i++)fleet[i].Draw(library["boot"+i],library.Surface,shadows);
            gulls.Draw(library["moewe"],library.Surface,false);
            wakes.Draw(quad,effects,false,false);
        }

        // ── Fußgänger ────────────────────────────────────────────────────
        void Survey(float h,int wet,Vector3 look,float distance){
            float r=Clamp(distance*1.15f,130,340);pool.Clear();poolSum=0;
            float time=h<5?.06f:h<8?.06f+(h-5)/3*.94f:h<19?1:h<23?1-(h-19)/4*.72f:.28f-(h-23)*.22f;
            float f=time*(wet==0?1:wet==1?.5f:.06f);
            bool near=distance<620;
            if(near)foreach(var w in ways){
                if(w.Weight<=0||Flat(w.Middle,look)>r+(w.B-w.A)*.5f)continue;
                pool.Add(w);poolSum+=Reach(w);
            }
            want=Min(Peds-160,RoundToInt(poolSum*f));int n=0;
            foreach(var s in spots)s.Count=0;
            foreach(var p in peds){
                if(Flat(p.P,look)>r*1.5f+60||p.P.y+.2f<level||!near)p.Leave=true;
                if(p.Leave)continue;
                if(p.Spot!=null){if(++p.Spot.Count>CeilToInt(p.Spot.Place.N*f)){p.Leave=true;p.Spot.Count--;}}
                else if(!valid.Contains(p.Way)||++n>want)p.Leave=true;
            }
            for(;n<want&&peds.Count<Peds&&pool.Count>0;n++)SpawnWalk();
            if(near)foreach(var s in spots){
                if(Flat(V(s.Lot.P,0),look)>r)continue;
                for(int c=s.Count;c<FloorToInt(s.Place.N*f+.3f)&&peds.Count<Peds;c++)SpawnPlace(s);
            }
        }
        static float Reach(Walkway w)=>Min(w.Weight*1.5f,(w.B-w.A)*.28f);
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
        Ped Person()=>new Ped{Kind=random.Next(4),Tone=random.Next(10000),Speed=1.05f+Rnd()*.55f,Phase=Rnd()*6,Side=Rnd()<.5f?1:-1,Dir=Rnd()<.5f?1:-1};
        static Vector3 Kerb(Road r,int side,float s,float off,out Point dir){
            float walk=r.Half>=6?1.8f:1.04f;
            var p=r.At(s,out var y,out dir);
            return V(p+dir.Left*(side*(r.Half-walk*.5f+off*walk*.28f)),y+.15f);
        }
        void SpawnWalk(){
            float x=Rnd()*poolSum;var way=pool[0];
            foreach(var w in pool){x-=Reach(w);if(x<=0){way=w;break;}}
            var p=Person();p.Way=way;p.Off=Rnd()*2-1;p.S=Lerp(way.A,way.B,Rnd());
            p.P=Kerb(way.Road,p.Side,p.S,p.Off,out var d);p.Yaw=Atan2(d.X*p.Dir,d.Z*p.Dir);peds.Add(p);
        }
        void SpawnPlace(Spot s){
            var p=Person();p.Spot=s;p.T=Rnd();p.Off=Rnd()-.5f;s.Count++;
            if(s.Place.Run)p.Speed=2.6f+Rnd()*1.4f;
            Aim(p);p.P=p.Goal;Aim(p);p.Yaw=Atan2(p.Goal.x-p.P.x,p.Goal.z-p.P.z);peds.Add(p);
        }
        void Aim(Ped p){
            var q=p.Spot.Place;var b=p.Spot.Lot;
            if(q.Free){p.T=Rnd();p.Off=Rnd()-.5f;}
            else{
                p.T+=p.Dir*(q.Loop?.045f:.05f);
                if(q.Loop)p.T=Repeat(p.T,1);
                else if(p.T>1||p.T<0){p.T=Clamp01(p.T);p.Dir*=-1;p.Off=Rnd()-.5f;}
            }
            // Die Modelle sind für Unity in x gespiegelt, darum auch die Plätze.
            var at=q.At(p.T,p.Off);
            p.Goal=V(b.P,b.Y+q.Y)+CityRenderer.Facing(b.Front)*new Vector3(-at.x,0,at.y);p.Free=true;
            if(!q.Run&&Rnd()<.12f)p.Hold=1+Rnd()*4;
        }
        // Am Ende eines Gehwegs: meist um die Ecke, manchmal über die Straße.
        void Turn(Ped p){
            var node=p.Dir>0?p.Way.End:p.Way.Start;
            Walkway best=null;int side=1,dir=1;float s=0,near=float.MaxValue;bool wander=Rnd()>.68f;
            foreach(var w in corners[node])for(int at=0;at<2;at++){
                if((at==0?w.Start:w.End)!=node)continue;
                float end=at==0?w.A:w.B;
                for(int k=-1;k<=1;k+=2){
                    if(w==p.Way&&k==p.Side)continue;
                    float d=(Kerb(w.Road,k,end,p.Off,out _)-p.P).magnitude*(wander?.4f+Rnd()*2:1);
                    if(d<near){near=d;best=w;side=k;s=end;dir=at==0?1:-1;}
                }
            }
            if(best==null){p.Dir*=-1;return;}
            p.Way=best;p.Side=side;p.S=s;p.Dir=dir;p.Goal=Kerb(best.Road,side,s,p.Off,out _);p.Free=true;
        }
        static void Face(ref float yaw,float to,float dt)=>yaw+=Atan2(Sin(to-yaw),Cos(to-yaw))*Min(1,dt*9);
        void Walk(float dt,float sp,float distance){
            foreach(var c in people)c.Clear();umbrellas.Clear();
            float big=1.12f+Clamp(distance-120,0,400)*.0015f;bool wet=rain>.35f;int keep=0;
            for(int n=0;n<peds.Count;n++){
                var p=peds[n];
                p.Size=Clamp01(p.Size+dt*(p.Leave?-2.2f:2));
                if(p.Leave&&p.Size<=0)continue;
                peds[keep++]=p;
                bool run=p.Spot!=null&&p.Spot.Place.Run,go=false;
                float step=p.Speed*dt*sp*(wet&&!run?1.25f:1);
                if(!p.Leave&&step>0){
                    if(p.Hold>0)p.Hold-=dt*sp;
                    else{
                        go=true;
                        if(p.Free){
                            var d=p.Goal-p.P;float far=new Vector2(d.x,d.z).magnitude;
                            if(far<=step+.05f){p.P=p.Goal;p.Free=false;if(p.Spot!=null)Aim(p);}
                            else{p.P+=d*(step/far);Face(ref p.Yaw,Atan2(d.x,d.z),dt);}
                        }else if(p.Way!=null){
                            if(p.Spot==null&&p.S>p.Way.A+3&&p.S<p.Way.B-3&&Rnd()<dt*sp*.022f){
                                p.Hold=.45f+Rnd()*2.2f;
                                p.Off=Clamp(p.Off+(Rnd()-.5f)*.38f,-1,1);
                            }
                            p.S+=p.Dir*step;
                            if(p.S>p.Way.B||p.S<p.Way.A){p.S=Clamp(p.S,p.Way.A,p.Way.B);Turn(p);}
                            else{p.P=Kerb(p.Way.Road,p.Side,p.S,p.Off,out var d);Face(ref p.Yaw,Atan2(d.X*p.Dir,d.Z*p.Dir),dt);}
                        }
                        p.Phase+=step*(run?3.1f:4.3f)/big;
                    }
                }
                if(p.P.y+.2f<level)continue;
                var m=Matrix4x4.TRS(p.P,Quaternion.Euler(0,p.Yaw*Rad2Deg,0),Vector3.one*(big*p.Size*(.94f+Hash(p.Tone)*.12f)));
                var tint=run&&(p.Spot.Lot.Key=="sport"||p.Spot.Lot.Key=="stadion")?teams[p.Tone%2]:shirts[p.Tone%shirts.Length];tint.w=Crowd.Walk;
                people[p.Kind].Add(m,tint,new Vector4(p.Phase,go?run?1.35f:.85f:0));
                if(wet&&!run&&Hash(p.Tone+9)<.72f)umbrellas.Add(m,brollies[p.Tone%brollies.Length]);
            }
            peds.RemoveRange(keep,peds.Count-keep);
        }
        // Fußwege aus der Simulation (Weg zur Arbeit, Einkauf) bekommen dieselben Figuren.
        public void AddWalker(Vehicle v,float time,float distance){
            float big=1.12f+Clamp(distance-120,0,400)*.0015f;
            var tint=shirts[v.Id%shirts.Length];tint.w=Crowd.Walk;
            extra.Add((v.Id%4,Matrix4x4.TRS(V(v.P,v.Y+.15f),CityRenderer.Facing(v.Direction),Vector3.one*big),tint,new Vector4(time*5.8f+v.Id,v.Speed>.2f?.85f:0)));
        }
        readonly List<(int kind,Matrix4x4 m,Vector4 tint,Vector4 move)> extra=new List<(int,Matrix4x4,Vector4,Vector4)>();
        public void DrawWalkers(bool shadows){
            foreach(var c in walkers)c.Clear();
            foreach(var e in extra)walkers[e.kind].Add(e.m,e.tint,e.move);
            extra.Clear();
            for(int i=0;i<4;i++)walkers[i].Draw(library["mensch"+i],library.Surface,shadows);
        }
        readonly Crowd[] walkers={new Crowd(),new Crowd(),new Crowd(),new Crowd()};

        // ── Boote ────────────────────────────────────────────────────────
        Boat Launch(int kind){
            for(int i=0;i<40;i++){
                float x=(Rnd()-.5f)*1900,z=(Rnd()-.5f)*1900;
                bool ok=Free(x,z,false);
                for(int a=0;a<8&&ok;a++)ok=Free(x+Cos(a*.785f)*18,z+Sin(a*.785f)*18,false);
                if(!ok)continue;
                float yaw=Rnd()*6.28f;return new Boat{Kind=kind,Tone=random.Next(10000),X=x,Z=z,Yaw=yaw,Want=yaw};
            }
            return null;
        }
        // Freie Strecke in Fahrtrichtung, höchstens 84 m; andere Boote zählen als Hindernis.
        float Clear(Boat b,float yaw){
            float dx=Sin(yaw),dz=Cos(yaw),d=6;bool low=b.Kind==1;
            for(;d<84;d+=6)if(!Free(b.X+dx*d,b.Z+dz*d,low)||!Free(b.X+dx*d+dz*5,b.Z+dz*d-dx*5,low)||!Free(b.X+dx*d-dz*5,b.Z+dz*d+dx*5,low))break;
            foreach(var o in boats){
                if(o==b)continue;
                float rx=o.X-b.X,rz=o.Z-b.Z,f=rx*dx+rz*dz;
                if(f>0&&f<60&&Abs(rx*dz-rz*dx)<13)d=Min(d,Max(0,f-13));
            }
            return d;
        }
        static readonly float[] turns={0,.3f,-.3f,.65f,-.65f,1.1f,-1.1f,1.7f,-1.7f,2.4f,-2.4f,3.14f};
        static readonly float[] top={3.6f,7.2f,3.4f},length={4.2f,3.2f,6.5f},beam={2.6f,3.6f,4.6f},trail={3.4f,3.6f,5};
        void Sail(float dt,float sp,bool survey){
            foreach(var c in fleet)c.Clear();wakes.Clear();
            if(survey)for(int kind=0;kind<3;kind++){
                int have=0;foreach(var b in boats)if(b.Kind==kind)have++;
                for(int i=0;i<4&&have<fleetSize[kind];i++,have++){var b=Launch(kind);if(b!=null)boats.Add(b);}
            }
            for(int n=boats.Count-1;n>=0;n--){
                var b=boats[n];
                // Bei Sturm sind alle im Hafen, nachts nur noch die Kutter unterwegs.
                bool open=calm>.5f&&(b.Kind==2||day>.4f);
                b.Size=Clamp01(b.Size+dt*(open&&b.Stuck<6?.9f:-.9f));
                if(b.Size<=0){if(b.Stuck>=6)boats.RemoveAt(n);continue;}
                if(sp>0){
                    b.Think-=dt*sp;
                    if(b.Think<=0){
                        b.Think=.45f+Rnd()*.3f;if(Rnd()<.05f)b.Want+=(Rnd()-.5f)*.9f;
                        float best=float.MinValue,yaw=b.Want;
                        foreach(float o in turns){float c=Clear(b,b.Want+o)-Abs(o)*9;if(c>best){best=c;yaw=b.Want+o;}if(c>70)break;}
                        b.Want=yaw;
                    }
                    float d=Atan2(Sin(b.Want-b.Yaw),Cos(b.Want-b.Yaw)),free=Clear(b,b.Yaw),rate=Clamp(d,-1,1)*(b.Kind==1?.9f:.55f);
                    b.Yaw+=rate*dt*sp;b.Roll+=(rate*(b.Kind==1?.22f:-.1f)-b.Roll)*Min(1,dt*2);
                    b.V+=(top[b.Kind]*Clamp((free-4)/34,.06f,1)*(1-Min(.6f,Abs(d)*.4f))-b.V)*Min(1,dt*sp*.7f);
                    float x=b.X+Sin(b.Yaw)*b.V*dt*sp,z=b.Z+Cos(b.Yaw)*b.V*dt*sp;
                    if(Free(x,z,b.Kind==1)){b.X=x;b.Z=z;b.Stuck=Max(0,b.Stuck-dt);}else{b.V=0;b.Stuck+=dt*sp;}
                }
                float h=Hash(b.Tone)*6,heel=b.Kind==0?-.13f*Sin(b.Yaw-.8f):0,scale=b.Size*(b.Kind==0?1.25f:1.2f),pitch=b.Kind==1?-b.V*.012f:0;
                var at=new Vector3(b.X,level+.04f+Sin(clock*1.1f+h)*.07f-(1-b.Size)*1.5f,b.Z);
                fleet[b.Kind].Add(Matrix4x4.TRS(at,Quaternion.Euler((pitch+Sin(clock*.9f+h)*.018f)*Rad2Deg,b.Yaw*Rad2Deg,(heel+b.Roll+Sin(clock*.8f+h*2)*.03f)*Rad2Deg),Vector3.one*scale),hulls[b.Tone%hulls.Length]);
                float l=length[b.Kind],strength=b.Size*Clamp01(b.V/top[b.Kind]);
                var nose=new Vector3(b.X+Sin(b.Yaw)*l*.75f,level+.16f,b.Z+Cos(b.Yaw)*l*.75f);
                wakes.Add(Matrix4x4.TRS(nose,Quaternion.Euler(0,b.Yaw*Rad2Deg,0),new Vector3(2*beam[b.Kind]*(.7f+b.V*.16f),1,-(5+b.V*trail[b.Kind]+l*1.5f))),new Vector4(1,1,1,strength));
            }
        }

        // ── Möwen ────────────────────────────────────────────────────────
        void Fly(float dt,Vector3 look,float distance){
            gulls.Clear();
            float show=Landscape.Smooth(.2f,.8f,day)*Landscape.Smooth(.3f,.9f,calm);
            while(flocks.Count<6)flocks.Add(new Flock{Boat=flocks.Count<2?flocks.Count:-1});
            for(int k=0;k<flocks.Count;k++){
                var f=flocks[k];Boat cut=null;int skip=f.Boat;
                if(f.Boat>=0)foreach(var b in boats)if(b.Kind==2&&b.Size>.5f&&skip--==0){cut=b;break;}
                if(cut!=null){
                    if(!f.Ok){f.X=cut.X;f.Z=cut.Z;f.Ok=true;}
                    float q=Min(1,dt*.8f);f.X+=(cut.X-f.X)*q;f.Z+=(cut.Z-f.Z)*q;f.Y=10;f.R=9;
                }else if(!f.Ok||new Vector2(f.X-look.x,f.Z-look.z).magnitude>620){
                    f.Ok=false;
                    for(int i=0;i<4&&!f.Ok;i++){
                        float a=Rnd()*6.28f,r=40+Rnd()*380,x=look.x+Cos(a)*r,z=look.z+Sin(a)*r;
                        if(Free(x,z,true)){f.X=x;f.Z=z;f.Ok=true;f.Y=24+Rnd()*16;f.R=15+Rnd()*26;}
                    }
                }
                if(!f.Ok||show<.02f)continue;
                for(int i=0;i<Birds;i++){
                    int id=k*Birds+i;float h=Hash(id*7+3),g=Hash(id*13+1),dir=k%2==1?1:-1;
                    float a=clock*(.2f+h*.14f)*(cut!=null?1.7f:1)*dir+g*6.28f,r=f.R*(.55f+h*.8f)+Sin(clock*.23f+g*9)*4,drift=cut!=null?0:Sin(clock*.11f+k)*12;
                    var p=new Vector3(f.X+Cos(a)*r+drift,level+f.Y+(g-.5f)*(cut!=null?4.5f:9)+Sin(clock*.5f+h*9)*1.6f,f.Z+Sin(a)*r);
                    float yaw=Atan2(-Sin(a)*dir,Cos(a)*dir),glide=Landscape.Smooth(-.2f,.5f,Sin(clock*.6f+g*17)),size=show*(1.7f+Clamp(distance-150,0,400)*.0022f);
                    gulls.Add(Matrix4x4.TRS(p,Quaternion.Euler(0,yaw*Rad2Deg,-dir*.42f*(1-glide*.4f)*Rad2Deg),Vector3.one*size),new Vector4(1,1,1,Crowd.Fly),new Vector4(clock*(6.5f+h*2)+g*9,.1f+glide*.75f));
                }
            }
        }
    }
}
