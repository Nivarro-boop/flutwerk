using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    // Geometry is built once on topology changes. Positive offsets follow the local road normal.
    public sealed class Viaduct
    {
        [StructLayout(LayoutKind.Sequential)] struct Vertex{public Vector3 At,Normal;public Color32 Paint;}
        static readonly VertexAttributeDescriptor[] layout={
            new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4)};
        const MeshUpdateFlags quiet=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices|MeshUpdateFlags.DontNotifyMeshUsers;
        static int[] pattern=System.Array.Empty<int>();
        readonly List<Vertex> vertices=new List<Vertex>();
        readonly Dictionary<string,Color32> colors=new Dictionary<string,Color32>();
        // Ein fertiges Stück Straße, Brücke oder Kreuzung. Der nächste Aufbau übernimmt es, solange sich daran nichts geändert hat.
        sealed class Piece{public ulong Sum;public int Field;public Vertex[] Vertices;public Vector3 Low,High;public (Vector3 at,Vector3 facing)[] Lamps;}
        readonly Dictionary<ulong,Piece> stock=new Dictionary<ulong,Piece>();
        Piece[] parts=System.Array.Empty<Piece>();
        public int Pieces=>parts.Length;
        public int Fresh{get;private set;} // so viele Stücke mussten beim letzten Aufbau neu entstehen
        const int Section=24; // Schritte zu höchstens 6 m
        const int Tile=32,Tiles=(Landscape.Side-1)/Tile+1; // Geländekacheln von 128 m
        // Die Karte ist in Felder geteilt, jedes hat ein eigenes Netz. Nach dem Bauen geht nur das geänderte Feld an die Grafikkarte.
        const int Rows=4;
        public const int Fields=Rows*Rows;
        static int Field(Point p){
            const float size=2f*Landscape.Half/Rows;
            return Clamp((int)((p.X+Landscape.Half)/size),0,Rows-1)+Rows*Clamp((int)((p.Z+Landscape.Half)/size),0,Rows-1);
        }
        // Prüfsumme über alles, was in ein Stück einfließt: gleiche Summe, gleiche Geometrie.
        struct Sum{
            public ulong Value;
            public Sum(ulong start){Value=start;}
            public void Add(ulong next){Value=(Value^next)*0x9E3779B97F4A7C15UL;Value^=Value>>32;}
            static ulong Bits(float v)=>(uint)System.BitConverter.SingleToInt32Bits(v);
            public void Add(float a,float b)=>Add(Bits(a)<<32|Bits(b));
        }
        const string Steel="60737a",Cement="aaa99e",Paint="e3e1cf",Paving="a4a297",Asphalt="40454a",Lawn="7d9a55";
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,string color){
            if(!colors.TryGetValue(color,out var u))colors[color]=u=Ink(color);
            // Jede Fläche hat eigene Ecken, ihre Normale steht damit schon hier fest.
            var normal=Vector3.Cross(b-a,c-a)+Vector3.Cross(c-a,d-a);float size=normal.magnitude;
            normal=size>1e-7f?normal/size:Vector3.up;
            vertices.Add(new Vertex{At=a,Normal=normal,Paint=u});vertices.Add(new Vertex{At=b,Normal=normal,Paint=u});
            vertices.Add(new Vertex{At=c,Normal=normal,Paint=u});vertices.Add(new Vertex{At=d,Normal=normal,Paint=u});
        }
        // Wie ModelLibrary.Paint, aber ohne Unity-Aufrufe, denn die Straßen entstehen auf mehreren Kernen.
        static Color32 Ink(string color){
            int skin=color[0]=='*'?2:color==Asphalt||color=="646664"||color=="9f5646"?7:color==Paving?9:color==Lawn?15:0;
            int hex=System.Convert.ToInt32(color.TrimStart('*'),16);
            byte Part(int shift){
                float c=((hex>>shift)&255)/255f;c=c<=.04045f?c/12.92f:Pow((c+.055f)/1.055f,2.4f);
                return (byte)RoundToInt(Sqrt(c)*255);
            }
            return new Color32(Part(16),Part(8),Part(0),(byte)(skin*16));
        }
        Piece Take(){
            var piece=new Piece{Vertices=vertices.ToArray(),Lamps=CornerLamps.ToArray(),Low=Vector3.positiveInfinity,High=Vector3.negativeInfinity};
            foreach(var v in vertices){piece.Low=Vector3.Min(piece.Low,v.At);piece.High=Vector3.Max(piece.High,v.At);}
            vertices.Clear();CornerLamps.Clear();return piece;
        }
        public Viaduct(){arms=new Dictionary<Junction,List<Arm>>();breaks=new Dictionary<(int,int,int,int),float>();}
        Viaduct(Viaduct plan){arms=plan.arms;breaks=plan.breaks;}
        // Das ganze Straßennetz in kleinen Stücken. Was sich seit dem letzten Aufbau nicht geändert hat, wird übernommen,
        // der Rest entsteht auf mehreren Kernen.
        public void Build(Town city,Viaduct last=null){
            Survey(city.Graph);
            var jobs=new List<(ulong sum,Junction node,Road road,int first,int end)>();
            var sums=new Dictionary<int,ulong>();var soil=Trace(city.Land);
            foreach(var r in city.Roads)sums[r.Id]=Trace(r);
            foreach(var node in city.Graph.Nodes)if(node.Crossing)jobs.Add((Trace(node,sums),node,null,0,0));
            foreach(var r in city.Roads){
                for(int i=0;i<r.Last;i+=Section){int end=Min(i+Section,r.Last);jobs.Add((Trace(city,r,i,end,sums[r.Id],soil),null,r,i,end));}
                // Brücken stehen als eigene Stücke hinter der Fahrbahn: end=-1 heißt, first ist die Nummer der Brücke.
                for(int i=0;i<r.Spans.Count;i++){var sum=new Sum(sums[r.Id]);sum.Add((ulong)i<<32);Ground(ref sum,r,r.Spans[i].first,r.Spans[i].last,soil);jobs.Add((sum.Value,null,r,i,-1));}
            }
            parts=new Piece[jobs.Count];var open=new List<int>();
            for(int i=0;i<parts.Length;i++)if(last==null||!last.stock.TryGetValue(jobs[i].sum,out parts[i]))open.Add(i);
            Fresh=open.Count;
            Parallel.For(0,open.Count,()=>new Viaduct(this),(k,_,pen)=>{
                var (sum,node,r,first,end)=jobs[open[k]];
                if(node!=null)pen.Crossing(node);
                else if(end<0)pen.Bridge(city,r,r.Spans[first].first,r.Spans[first].last);
                else pen.Lay(city,r,city.Graph.Marks[r.Id],first,end);
                var piece=pen.Take();piece.Sum=sum;piece.Field=Field(node!=null?node.P:r.Points[end<0?r.Spans[first].first:first]);
                parts[open[k]]=piece;return pen;
            },_=>{});
            foreach(var piece in parts){stock[piece.Sum]=piece;CornerLamps.AddRange(piece.Lamps);}
        }
        static ulong[] Trace(Landscape land){
            var sums=new ulong[Tiles*Tiles];var grid=land.Grid;
            Parallel.For(0,Tiles,z=>{
                for(int x=0;x<Tiles;x++){
                    var sum=new Sum(1);int wide=Min(Tile,Landscape.Side-x*Tile);
                    for(int j=z*Tile;j<Min(z*Tile+Tile,Landscape.Side);j++)for(int i=0,k=x*Tile+j*Landscape.Side;i<wide;i+=2)
                        sum.Add(grid[k+i],i+1<wide?grid[k+i+1]:0);
                    sums[x+z*Tiles]=sum.Value;
                }
            });
            return sums;
        }
        // Gelände unter und neben einem Straßenstück, so weit seine Böschung reichen kann. Ein Spatenstich weiter weg ändert nichts.
        static void Ground(ref Sum sum,Road r,int first,int end,ulong[] soil){
            float x0=float.MaxValue,x1=float.MinValue,z0=x0,z1=x1,top=x1;
            for(int i=first;i<=end;i++){var p=r.Points[i];x0=Min(x0,p.X);x1=Max(x1,p.X);z0=Min(z0,p.Z);z1=Max(z1,p.Z);top=Max(top,r.H[i]);}
            float wide=r.Half+Max(.5f,top-Landscape.Deepest)*(r.Type==Street.Deich?1.72f:.7f);
            static int At(float v,int more)=>Clamp((FloorToInt((v+Landscape.Half)/Landscape.Cell)+more)/Tile,0,Tiles-1);
            for(int z=At(z0-wide,0);z<=At(z1+wide,1);z++)for(int x=At(x0-wide,0);x<=At(x1+wide,1);x++)sum.Add(soil[x+z*Tiles]);
        }
        static ulong Trace(Road r){
            var sum=new Sum(2);sum.Add((ulong)r.Type|(ulong)r.Region<<8|(r.Outside?1UL:0)<<16|(ulong)r.Last<<24);sum.Add(r.Step,0);
            for(int i=0;i<=r.Last;i++){var p=r.Points[i];sum.Add(p.X,p.Z);sum.Add(r.H[i],r.Deck[i]?1:0);}
            foreach(var (first,end) in r.Spans)sum.Add((ulong)first<<32|(uint)end);
            return sum.Value;
        }
        ulong Trace(Junction node,Dictionary<int,ulong> roads){
            var sum=new Sum(3);sum.Add(node.P.X,node.P.Z);sum.Add(node.H,node.Radius);
            if(!arms.TryGetValue(node,out var list))return sum.Value;
            sum.Add(node.Island,node.Signals?1:0);sum.Add(node.Circle?1:0,list.Count);
            foreach(var a in list){
                sum.Add(roads[a.Road.Id]);sum.Add(a.S,a.Sign);sum.Add(a.Left,a.Right);
                sum.Add(a.Room<node.Radius+5.2f?1:0,a.Room>node.Radius+24?1:0);
            }
            return sum.Value;
        }
        ulong Trace(Town city,Road r,int first,int end,ulong road,ulong[] soil){
            var sum=new Sum(road);sum.Add((ulong)first<<32|(uint)end);
            bool slope=false;for(int i=first;i<end;i++)slope|=!(r.Deck[i]&&r.Deck[i+1]);
            if(slope)Ground(ref sum,r,first,end,soil);
            var marks=city.Graph.Marks[r.Id];float a=first*r.Step,b=end*r.Step;
            for(int k=0;k<marks.Count;k++){
                var (s,node)=marks[k];float reach=node.Radius*2.6f+40; // Weiter wirkt keine Kreuzung auf Gehwege, Linien und Leitplanken.
                if(s+reach<a||s-reach>b)continue;
                sum.Add(s,node.Radius);sum.Add(node.Arms,node.Crossing?1:0);
                for(int sign=-1;sign<=1;sign+=2)sum.Add(Break(r,marks,k,sign,-1),Break(r,marks,k,sign,1));
            }
            return sum.Value;
        }
        float Break(Road r,List<(float s,Junction node)> marks,int k,int sign,int side)=>breaks.TryGetValue((r.Id,k,sign,side),out var gap)?gap:marks[k].node.Radius;
        // Prüfsumme eines Kartenfelds: ändert sich genau dann, wenn dort etwas Neues steht.
        public ulong[] FieldSums(){
            var sums=new Sum[Fields];foreach(var p in parts)sums[p.Field].Add(p.Sum);
            return System.Array.ConvertAll(sums,s=>s.Value);
        }
        // Prüfsumme der fertigen Geometrie, damit die Tests einen schnellen mit einem vollständigen Aufbau vergleichen können
        public ulong Checksum(){
            var sum=new Sum(4);
            foreach(var p in parts){
                foreach(var v in p.Vertices){sum.Add(v.At.x,v.At.y);sum.Add(v.At.z,v.Normal.x);sum.Add(v.Normal.y,v.Normal.z);sum.Add((ulong)v.Paint.r|(ulong)v.Paint.g<<8|(ulong)v.Paint.b<<16|(ulong)v.Paint.a<<24);}
                foreach(var (at,facing) in p.Lamps){sum.Add(at.x,at.y);sum.Add(at.z,facing.x);sum.Add(facing.y,facing.z);}
            }
            return sum.Value;
        }
        public Mesh Finish(int field)=>Weld(System.Array.FindAll(parts,p=>p.Field==field));
        public Mesh Finish()=>Weld(new[]{Take()});
        static Mesh Weld(Piece[] pieces){
            var mesh=new Mesh{name="Straßenbau"};
            int total=0;foreach(var p in pieces)total+=p.Vertices.Length;
            if(total==0)return mesh;
            // Jede Fläche besteht aus denselben zwei Dreiecken, die Reihenfolge wird nur einmal angelegt.
            int count=total/4*6;
            if(pattern.Length<count){
                pattern=new int[count+count/4/6*6];
                for(int k=0,i=0;k<pattern.Length;i+=4){pattern[k++]=i;pattern[k++]=i+1;pattern[k++]=i+2;pattern[k++]=i;pattern[k++]=i+2;pattern[k++]=i+3;}
            }
            mesh.SetVertexBufferParams(total,layout);
            var a=Vector3.positiveInfinity;var b=Vector3.negativeInfinity;int at=0;
            foreach(var p in pieces)if(p.Vertices.Length>0){
                mesh.SetVertexBufferData(p.Vertices,0,at,p.Vertices.Length,0,quiet);at+=p.Vertices.Length;
                a=Vector3.Min(a,p.Low);b=Vector3.Max(b,p.High);
            }
            var bounds=new Bounds();bounds.SetMinMax(a,b);
            mesh.SetIndexBufferParams(count,IndexFormat.UInt32);mesh.SetIndexBufferData(pattern,0,0,count,quiet);
            mesh.subMeshCount=1;mesh.SetSubMesh(0,new SubMeshDescriptor(0,count){bounds=bounds,vertexCount=total},quiet);
            mesh.bounds=bounds;mesh.UploadMeshData(true);return mesh;
        }
        public static Vector3 V(Point p,float y)=>new Vector3(p.X,y,p.Z);
        static Vector3 At(Road road,float s,float side,float height){
            var p=road.At(s,out var y,out var dir);
            return V(p+dir.Left*side,height+y);
        }
        void Strip(Road r,float a,float b,float x,float width,float height,string color){
            float w=width*.5f;
            Face(At(r,a,x-w,height),At(r,a,x+w,height),At(r,b,x+w,height),At(r,b,x-w,height),color);
        }
        void Beam(Road r,float a,float b,float x,float width,float bottom,float height,string color,float rise=0,bool cap=true){
            float w=width*.5f;
            var up=Vector3.up*height;
            var p=At(r,a,x-w,bottom);var q=At(r,a,x+w,bottom);
            var u=At(r,b,x+w,bottom+rise);var v=At(r,b,x-w,bottom+rise);
            Face(p+up,q+up,u+up,v+up,color);Face(p,v,u,q,color);
            Face(p,p+up,v+up,v,color);Face(q,u,u+up,q+up,color);
            if(cap){Face(p,q,q+up,p+up,color);Face(v,v+up,u+up,u,color);}
        }
        // A crash barrier has an open underside and delineators. Stop the
        // barrier before a slip lane branches off so the gore stays clear.
        void Barrier(Road r,int index,float a,float b,float x){
            Beam(r,a,b,x,.14f,.57f,.24f,"929c9d",0,false);
            Beam(r,a,b,x,.18f,.76f,.06f,"bec6c4",0,false);
            Beam(r,a,a+.13f,x,.12f,0,.7f,"707b7e");
            if(index%5!=0)return;
            Beam(r,a,a+.18f,x,.12f,.8f,.34f,"e3dfce");
            Beam(r,a-.01f,a+.19f,x,.13f,.93f,.14f,"32373b");
            Beam(r,a-.02f,a+.2f,x,.14f,.96f,.065f,"*ffe6ae");
        }
        void DirectionArrow(Road r,float s,float side,int sign=1){
            float a=s-2.7f*sign,b=s+sign;
            Strip(r,Min(a,b),Max(a,b),side,.23f,.044f,Paint);
            var tip=At(r,s+2.6f*sign,side,.044f);
            Face(At(r,s+.42f*sign,side-.82f*sign,.044f),At(r,s+.42f*sign,side+.82f*sign,.044f),tip,tip,Paint);
        }
        static float Walk(Road r)=>r.Walk;
        static bool Motorway(Road r)=>r.Region==RegionalRoad.Main||r.Region==RegionalRoad.Slip;

        // ── Kreuzungen ───────────────────────────────────────────────────
        // Ein Arm führt von der Kreuzung weg. Left und Right sagen, wie weit vor der Mitte sein Gehweg beginnt.
        sealed class Arm{public Road Road;public int Mark,Sign;public float S,Angle,Left,Right,Room;}
        readonly Dictionary<Junction,List<Arm>> arms;
        readonly Dictionary<(int road,int mark,int sign,int side),float> breaks;
        public readonly List<(Vector3 at,Vector3 facing)> CornerLamps=new List<(Vector3,Vector3)>();
        // Einmal vor den Straßen aufrufen: legt fest, wo Gehwege unterbrochen und Ecken gebaut werden.
        void Survey(Network network){
            foreach(var node in network.Nodes){
                if(!node.Crossing)continue;
                var list=new List<Arm>();bool regional=false;
                foreach(int id in node.Streets){
                    var r=network.Link(id);regional|=Motorway(r);
                    var marks=network.Marks[id];int k=marks.FindIndex(m=>m.node==node);if(k<0)continue;
                    float s=marks[k].s;
                    for(int sign=-1;sign<=1;sign+=2){
                        float room=sign<0?k>0?s-marks[k-1].s:s:k+1<marks.Count?marks[k+1].s-s:r.Length-s;
                        if(room<1.5f)continue;
                        r.At(s+sign*Min(node.Radius*.7f,room*.5f),out _,out var dir);dir=dir*sign;
                        list.Add(new Arm{Road=r,Mark=k,Sign=sign,S=s,Angle=Atan2(dir.Z,dir.X),Room=room});
                    }
                }
                list.Sort((x,y)=>x.Angle.CompareTo(y.Angle));
                if(!regional&&list.Count>1){
                    arms[node]=list;
                    for(int i=0;i<list.Count;i++)Corner(node,list[i],list[(i+1)%list.Count]);
                }
                foreach(var a in list){
                    if(regional||list.Count<2)a.Left=a.Right=node.Radius;
                    breaks[(a.Road.Id,a.Mark,a.Sign,a.Sign)]=a.Left;breaks[(a.Road.Id,a.Mark,a.Sign,-a.Sign)]=a.Right;
                }
            }
        }
        // Abstand, in dem sich die Außenkanten zweier benachbarter Arme treffen. b folgt gegen den Uhrzeigersinn auf a.
        static void Corner(Junction node,Arm a,Arm b){
            float turn=Repeat(b.Angle-a.Angle,2*PI),ha=a.Road.Half,hb=b.Road.Half,left,right;
            if(Abs(turn-PI)<.3f){
                left=right=a.Road==b.Road?0:Abs(ha-hb)<.5f?1.2f:5;
            }else if(turn>PI)left=right=.4f;
            else{
                float sin=Sin(turn),cos=Cos(turn);const float round=1.3f;
                left=(hb+ha*cos)/sin+round;right=(ha+hb*cos)/sin+round;
            }
            float most=node.Radius*2.6f;
            a.Left=Clamp(left,0,Min(most,a.Room*.5f));b.Right=Clamp(right,0,Min(most,b.Room*.5f));
        }
        static bool Free(List<(float s,Junction node)> marks,System.Func<int,int,float> gap,ref float a,ref float b){
            if(marks!=null)for(int k=0;k<marks.Count;k++){
                if(!marks[k].node.Crossing)continue;
                float lo=marks[k].s-gap(k,-1),hi=marks[k].s+gap(k,1);
                if(b<=lo||a>=hi)continue;
                if(a>=lo&&b<=hi)return false;
                if(a<lo)b=lo;else a=hi;
            }
            return b-a>.04f;
        }
        static float Along(Vector3 v,Vector3 w)=>v.x*w.z-v.z*w.x;
        // Mittelinsel mit Bordstein, Pflasterring und gewölbter Grünfläche
        void Roundabout(Junction node){
            const int n=32;float r=node.Island;var c=V(node.P,node.H);
            Vector3 Rim(float radius,float height,int i){float w=i*2*PI/n;return c+new Vector3(Cos(w)*radius,height,Sin(w)*radius);}
            void Band(float outer,float high,float inner,float low,string color){
                for(int i=0;i<n;i++)Face(Rim(outer,high,i),Rim(inner,low,i),Rim(inner,low,i+1),Rim(outer,high,i+1),color);
            }
            for(int i=0;i<n;i++)Face(Rim(r,-.25f,i),Rim(r,.2f,i),Rim(r,.2f,i+1),Rim(r,-.25f,i+1),"d5d0c4");
            Band(r+.52f,.085f,r+.37f,.085f,Paint);
            Band(r,.2f,r-.2f,.2f,"d5d0c4");
            float green=r>1.7f?r*.74f:r-.2f;
            if(green<r-.2f)Band(r-.2f,.19f,green,.24f,Paving);
            Band(green,.24f,green*.5f,.24f+green*.07f,Lawn);Band(green*.5f,.24f+green*.07f,0,.24f+green*.09f,Lawn);
        }
        void Crossing(Junction node){
            var center=V(node.P,node.H+.05f);
            if(!arms.TryGetValue(node,out var list)){
                Vector3 Edge(int i)=>center+new Vector3(Sin(i*PI/12),0,Cos(i*PI/12))*(node.Radius+.28f);
                for(int i=0;i<24;i++)Face(center,Edge(i),Edge(i+1),center,Asphalt);
                return;
            }
            bool paved=false;foreach(var a in list)paved|=a.Road.Type!=Street.Radweg;
            string ground=paved?Asphalt:"9f5646";
            Vector3 Point(Arm a,bool left,float inset){
                int side=left?a.Sign:-a.Sign;float d=left?a.Left:a.Right;
                return At(a.Road,a.S+a.Sign*d,side*(a.Road.Half-inset),0);
            }
            Vector3 Heading(Arm a,bool left){a.Road.At(a.S+a.Sign*(left?a.Left:a.Right),out _,out var dir);return V(dir*a.Sign,0);}
            Vector3 Meet(Vector3 p,Vector3 u,Vector3 q,Vector3 v){
                float den=Along(u,v);var mid=(p+q)*.5f;if(Abs(den)<.27f)return mid;
                float t=Along(q-p,v)/den;if(Abs(t)>42)return mid;
                var c=p+u*t;c.y=mid.y;return c;
            }
            static Vector3 Bend(Vector3 a,Vector3 c,Vector3 b,float t)=>Vector3.Lerp(Vector3.Lerp(a,c,t),Vector3.Lerp(c,b,t),t);
            for(int i=0;i<list.Count;i++){
                var a=list[i];var b=list[(i+1)%list.Count];
                // Öffnung des Arms
                var mouthRight=Point(a,false,Walk(a.Road));var mouthLeft=Point(a,true,Walk(a.Road));
                var up=Vector3.up*.02f;
                Face(center,mouthLeft+up,mouthRight+up,center,ground);
                var ca=mouthLeft;var cb=Point(b,false,Walk(b.Road));var oa=Point(a,true,0);var ob=Point(b,false,0);
                if((ca-cb).sqrMagnitude<.01f&&(oa-ob).sqrMagnitude<.01f)continue;
                var da=Heading(a,true);var db=Heading(b,false);
                var cc=Meet(ca,da,cb,db);var oc=Meet(oa,da,ob,db);
                int steps=(ca-cb).magnitude>3?10:6;
                var top=Vector3.up*.14f;
                for(int k=0;k<steps;k++){
                    float s=(float)k/steps,t=(k+1f)/steps;
                    var p=Bend(ca,cc,cb,s);var q=Bend(ca,cc,cb,t);var u=Bend(oa,oc,ob,s);var v=Bend(oa,oc,ob,t);
                    Face(center,q+up,p+up,center,ground);
                    Face(p+top,q+top,v+top,u+top,Paving);
                    Face(p-top,q-top,q+top,p+top,Paving);
                    var low=Vector3.up*1.4f;Face(v-low,u-low,u+top,v+top,"817966");
                    var np=(u-p).normalized*.13f;var nq=(v-q).normalized*.13f;var stone=Vector3.up*.155f;
                    Face(p+stone,q+stone,q+nq+stone,p+np+stone,"d5d0c4");
                    // An Nahtstellen läuft die Randlinie durch die Kurve weiter.
                    if(list.Count==2&&a.Road.Half>=5&&b.Road.Half>=5){
                        var ink=Vector3.up*.075f;Face(p-np*2.4f+ink,q-nq*2.4f+ink,q-nq*1.4f+ink,p-np*1.4f+ink,Paint);
                    }
                }
                if(list.Count>2&&paved&&i%2==0){
                    var spot=Vector3.Lerp(Bend(ca,cc,cb,.5f),Bend(oa,oc,ob,.5f),.55f)+Vector3.up*.1f;
                    CornerLamps.Add((spot,Vector3.ProjectOnPlane(center-spot,Vector3.up).normalized));
                }
            }
            if(list.Count<3)return;
            if(node.Circle)Roundabout(node);
            foreach(var a in list){
                var r=a.Road;if(r.Type==Street.Radweg||r.Type==Street.Schnellstrasse||r.Half<5&&!node.Signals)continue;
                float curb=r.Half-Walk(r),reach=node.Radius;
                if(a.Room<reach+5.2f||Max(a.Left,a.Right)>reach+3)continue;
                if(!r.Outside&&r.Type!=Street.Deich){
                    float from=a.S+a.Sign*(reach+.75f),to=a.S+a.Sign*(reach+3.35f);
                    for(float x=-curb+.55f;x<curb-.2f;x+=1.02f)Strip(r,Min(from,to),Max(from,to),x,.5f,.038f,Paint);
                }
                // Haltelinie für alle an der Ampel, sonst nur für die einmündende Straße
                bool through=list.Exists(o=>o!=a&&o.Road==r);
                if(r.Type==Street.Einbahn&&a.Sign>0||!node.Signals&&!node.Circle&&through)continue;
                float stop=a.S+a.Sign*(reach+4.1f),width=r.Type==Street.Einbahn?2*curb-.5f:curb-.48f;
                // Im Kreisverkehr hat der Kreis Vorfahrt: unterbrochene Wartelinie
                if(node.Circle)for(float x=r.Type==Street.Einbahn?-curb+.6f:.5f;x<curb-.35f;x+=.95f)Strip(r,stop-.24f,stop+.24f,a.Sign*x,.55f,.042f,Paint);
                else Strip(r,stop-.18f,stop+.18f,r.Type==Street.Einbahn?0:a.Sign*curb*.5f,width,.042f,Paint);
                if(r.Half>=10&&a.Room>reach+24)for(int lane=0;lane<2;lane++)
                    DirectionArrow(r,a.S+a.Sign*(reach+11),a.Sign*r.LaneCentre(lane),-a.Sign);
            }
        }

        public void Add(Town city,Road r,bool plan=false){
            Lay(city,r,plan?null:city.Graph.Marks[r.Id],0,r.Last);
            foreach(var span in r.Spans)Bridge(city,r,span.first,span.last);
        }
        // Fahrbahn, Gehwege, Linien und Böschung zwischen zwei Stützstellen
        void Lay(Town city,Road r,List<(float s,Junction node)> marks,int first,int end){
            float w=r.Half;
            bool main=r.Region==RegionalRoad.Main, slip=r.Region==RegionalRoad.Slip;
            bool motorway=main||slip;
            float walk=Walk(r);
            float curb=w-walk;
            string asphalt=r.Type==Street.Radweg?"9f5646":r.Type==Street.Wohnweg?"646664":Asphalt;
            bool separated=r.Type==Street.Schnellstrasse || r.Type==Street.Boulevard;
            for(int i=first;i<end;i++){
                float a=i*r.Step,b=(i+1)*r.Step,mid=(a+b)*.5f;
                bool deck=r.Deck[i]&&r.Deck[i+1];
                float junction=999;
                if(marks!=null)foreach(var m in marks)if(m.node.Crossing)junction=Min(junction,Abs(mid-m.s)-m.node.Radius);
                Strip(r,a,b,0,w*2,0,asphalt);
                if(motorway){
                    // Two lanes per carriageway, one on the ramps, no sidewalks.
                    if(main&&i%3==0)Strip(r,a,b,0,.15f,.031f,Paint);
                    for(int side=-1;side<=1;side+=2){
                        bool fork=main&&side<0;
                        if(!fork||junction>29){
                            Strip(r,a,b,side*(w-(main?.68f:1.75f)),.16f,.028f,Paint);
                            if(!deck&&junction>(main?31:24))Barrier(r,i,a,b,side*(w-.24f));
                        }else if(i%2==0)Strip(r,a,b,side*(w-.68f),.19f,.03f,Paint);
                        if(main||junction>36)for(int lane=0;lane<(main?2:1);lane++){
                            float x=(main?1.95f*(lane==0?-1:1):0)+side*.76f;
                            Strip(r,a,b,x,.36f,.012f,"3a3f44");
                        }
                    }
                    if(slip&&(i==13||i==r.Last-15))DirectionArrow(r,mid,0);
                    if(main&&i%38==11&&junction>24){DirectionArrow(r,mid,1.96f);DirectionArrow(r,mid,-1.96f);}
                }else{
                    // Gehwege reichen bis an die gerundete Ecke, Linien nur bis zur Haltelinie.
                    for(int side=-1;side<=1;side+=2){
                        float c=a,d=b;int at=side;
                        if(!Free(marks,(k,sign)=>Break(r,marks,k,sign,at),ref c,ref d))continue;
                        Beam(r,c,d,side*(w-walk/2),walk,-.1f,.24f,Paving,0,false);
                        Strip(r,c,d,side*(curb+.065f),.13f,.155f,"d5d0c4");
                    }
                    float from=a,to=b;
                    if(Free(marks,(k,sign)=>marks[k].node.Radius+(marks[k].node.Arms>=3&&r.Type!=Street.Radweg?4.3f:0),ref from,ref to)){
                        bool solid=junction<16&&junction>-1&&marks!=null&&NearCrossing(marks,mid);
                        if(w>=5 && r.Type!=Street.Einbahn){
                            if(separated)Beam(r,from,to,0,.7f,0,.27f,Cement);
                            else if(solid||i%3==0)Strip(r,from,to,0,.15f,.022f,Paint);
                        }
                        for(int side=-1;side<=1;side+=2){
                            if(w>=5)Strip(r,from,to,side*(curb-.25f),.13f,.027f,Paint);
                            if(w>=10 && (solid||i%3==0))Strip(r,from,to,side*curb*.5f,.14f,.023f,Paint);
                            if(w>=13 && (solid||i%3==0))Strip(r,from,to,side*curb*.77f,.125f,.023f,Paint);
                        }
                        if(r.Type==Street.Einbahn&&i%13==6&&junction>9)DirectionArrow(r,mid,0);
                    }
                }
                if(deck)continue;
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 Base(float s){
                        var top=At(r,s,w*sign,0);
                        float ground=city.Land.Height(top.x,top.z);
                        float outwards=Max(.5f,top.y-ground)*(r.Type==Street.Deich?1.72f:.7f);
                        var p=At(r,s,(w+outwards)*sign,0);
                        p.y=city.Land.Height(p.x,p.z)-.25f;return p;
                    }
                    var aa=At(r,a,w*sign,0);var bb=At(r,b,w*sign,0);
                    var la=Base(a);var lb=Base(b);
                    string rock=r.Type==Street.Deich?"7e9858":"817966";
                    if(sign>0)Face(aa,la,lb,bb,rock);else Face(aa,bb,lb,la,rock);
                }
            }
        }
        static bool NearCrossing(List<(float s,Junction node)> marks,float at){
            foreach(var m in marks)if(m.node.Arms>=3&&Abs(at-m.s)<m.node.Radius+16)return true;
            return false;
        }
        // Fit a paved apron to the curb at the road end and the level plot at the other.
        public void Frontage(Road r,Lot lot){
            float half=(lot.Width+.45f)*.5f; // Grundstücke halten 45 cm Abstand, das Pflaster schließt die Lücke.
            Vector3 PlotEdge(float x)=>V(lot.P+lot.Front*(lot.Depth*.5f-.55f)+lot.Front.Left*(x*lot.Side),lot.Y+.17f);
            Vector3 Curb(float x)=>At(r,lot.S+x,(r.Half-.03f)*lot.Side,.14f);
            int steps=CeilToInt(lot.Width/4);
            for(int i=0;i<steps;i++){
                float a=Lerp(-half,half,(float)i/steps),b=Lerp(-half,half,(i+1f)/steps);
                if(lot.Side>0)Face(Curb(a),PlotEdge(a),PlotEdge(b),Curb(b),Paving);
                else Face(Curb(a),Curb(b),PlotEdge(b),PlotEdge(a),Paving);
            }
        }
        // Vorplätze aller Häuser: auf mehreren Kernen gerechnet, in fester Reihenfolge zusammengesetzt
        public static Mesh Frontages(List<Lot> lots,Dictionary<int,Road> roads)=>Weld(Fronts(lots,roads));
        static Piece[] Fronts(List<Lot> lots,Dictionary<int,Road> roads){
            const int pack=48;var pieces=new Piece[(lots.Count+pack-1)/pack];
            Parallel.For(0,pieces.Length,n=>{
                var pen=new Viaduct();
                for(int i=n*pack;i<Min(lots.Count,(n+1)*pack);i++)pen.Frontage(roads[lots[i].StreetId],lots[i]);
                pieces[n]=pen.Take();
            });
            return pieces;
        }
        void Bridge(Town city,Road r,int first,int last){
            float w=r.Half,start=first*r.Step,end=last*r.Step,len=end-start;
            for(int i=first;i<last;i++){
                float a=i*r.Step,b=(i+1)*r.Step;
                Beam(r,a,b,0,w*2,-.63f,.61f,Cement,0,false);
                for(int side=-1;side<=1;side+=2){
                    float x=side*(w-.2f);
                    Beam(r,a,b,side*w*.58f,w*.37f,-1.47f,.88f,Steel,0,false);
                    Beam(r,a,b,x,.35f,0,.45f,Cement,0,false);
                    Beam(r,a,b,x,.11f,1.22f,.13f,Steel,0,false);
                    Beam(r,a,b,x,.07f,.84f,.07f,Steel,0,false);
                    Beam(r,a-.07f,a+.07f,x,.13f,.45f,.82f,Steel);
                }
            }
            foreach(float s in new[]{start,end}){
                Beam(r,s-1.6f,s+1.6f,0,w*2,-9,8.85f,"968e82");
                Strip(r,s-.12f,s+.12f,0,w*2,.03f,Steel);
            }
            bool arch=len>=86 && w>=5;
            int bays=r.Region==RegionalRoad.Flyover?1:Max(1,CeilToInt(len/(arch?156:38)));
            float bay=len/bays;
            for(int i=1;i<bays;i++){
                float s=start+bay*i;
                Beam(r,s-1.4f,s+1.4f,0,w*1.72f,-2.36f,.93f,Cement);
                for(int side=-1;side<=1;side+=2){
                    float x=w*.48f*side;
                    var p=At(r,s,x,0);
                    float baseY=Min(-3,city.Land.Height(p.x,p.z)-p.y-1);
                    Beam(r,s-1.1f,s+1.1f,x,1.62f,baseY,-baseY-2.28f,Cement);
                    Beam(r,s-1.7f,s+1.7f,x,2.7f,baseY,1.45f,"7a827f");
                }
            }
            if(!arch)return;
            for(int j=0;j<bays;j++){
                float a=start+j*bay;
                float Arc(float u)=>4*u*(1-u)*Min(26,bay*.173f);
                for(int i=0;i<40;i++){
                    float u=i/40f,v=(i+1)/40f,h=Arc(u),s=a+u*bay;
                    for(int side=-1;side<=1;side+=2){
                        float x=side*(w-.34f);
                        Beam(r,s,a+v*bay,x,.86f,h,.94f,"387882",Arc(v)-h,false);
                        if(i%2==0&&h>1)Beam(r,s-.063f,s+.063f,x,.13f,.54f,h-.5f,"c7d4d0");
                        if(i%4==0)Beam(r,s-.125f,s+.125f,x,.26f,h+.94f,.19f,"*ffe6be");
                    }
                    if(i%5==0&&h>6.5f)Beam(r,s-.26f,s+.26f,0,2*w-.54f,h,.55f,Steel);
                }
            }
        }
    }
}
