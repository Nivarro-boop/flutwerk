using System;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    // Flut breitet sich nur von offenen Gewässern über niedrige Nachbarzellen aus.
    // Dammkronen blockieren die Ausbreitung. Ein Pumpwerk entwässert lokal, es ist kein Damm.
    public sealed class FloodMap
    {
        const int N=Landscape.Side, Cell=Landscape.Cell, Half=Landscape.Half;
        readonly int[] queue=new int[N*N];
        readonly byte[] wet=new byte[N*N];
        readonly float[] height=new float[N*N];
        int terrain=-1,streets=-1;
        float last=float.NaN;
        public int Revision{get;private set;}
        public bool Wet(int i)=>wet[i]!=0;
        public bool Wet(Point p)=>Wet(CellAt(p.X)+N*CellAt(p.Z));
        static int CellAt(float x)=>Clamp((int)Round((x+Half)/Cell),0,N-1);

        public void Update(Town t,float level)
        {
            if(terrain!=t.TerrainVersion||streets!=t.RoadVersion){
                terrain=t.TerrainVersion; streets=t.RoadVersion; last=float.NaN;
                Array.Copy(t.Land.Grid,height,height.Length);
                foreach(var road in t.Roads)if(road.Type==Street.Deich){
                    foreach(var p in road.Points){
                        int x=CellAt(p.X),z=CellAt(p.Z);
                        for(int j=Max(0,z-1);j<=Min(N-1,z+1);j++)
                        for(int i=Max(0,x-1);i<=Min(N-1,x+1);i++){
                            int q=i+j*N;
                            height[q]=Max(height[q],Road.DikeCrest);
                        }
                    }
                }
            }
            if(last==level)return;
            last=level; Revision++;
            Array.Clear(wet,0,wet.Length);
            int next=0;
            void Spread(int k){
                if(wet[k]==0&&height[k]<level){wet[k]=1;queue[next++]=k;}
            }
            for(int i=0;i<N;i++){Spread(i);Spread(i+(N-1)*N);Spread(i*N);Spread(i*N+N-1);}
            // Auch Seen mit eigenem Tiefwasser führen Wasser. Keine Quellen in flachen Senken.
            for(int j=4;j<N;j+=8)for(int i=4;i<N;i+=8)
                if(height[j*N+i]<-2.5f)Spread(j*N+i);
            for(int head=0;head<next;head++){
                int k=queue[head],x=k%N;
                if(x>0)Spread(k-1);
                if(x<N-1)Spread(k+1);
                if(k>=N)Spread(k-N);
                if(k<N*(N-1))Spread(k+N);
            }
        }
        public bool Drain(Town t,Lot pump,float radius)
        {
            bool changed=false;
            int x=CellAt(pump.P.X),z=CellAt(pump.P.Z),r=(int)Ceiling(radius/Cell);
            for(int j=Max(0,z-r);j<=Min(N-1,z+r);j++)
            for(int i=Max(0,x-r);i<=Min(N-1,x+r);i++){
                int q=j*N+i;
                if(wet[q]!=0&&t.Land.Grid[q]>.1f&&last-t.Land.Grid[q]<=1.6f&&
                   new Point(i*Cell-Half-pump.P.X,j*Cell-Half-pump.P.Z).Squared<=radius*radius){
                    wet[q]=0;changed=true;
                }
            }
            return changed;
        }
        public void Invalidate(){last=float.NaN;}
    }

    public sealed partial class Town
    {
        public readonly FloodMap Flood=new FloodMap();
        public int WeatherAt(int hour)
        {
            int interval=CampaignId=="deich"?5:0;
            if(interval>0&&hour>=0&&hour%(24*interval)>=24*(interval-1)+8&&hour%(24*interval)<24*(interval-1)+17)return 3;
            float roll=Landscape.Hash(hour/9,7,Land.Seed);
            if(roll>=.95f&&interval==0&&hour>=48)return 3;
            return roll<.48f?0:roll<.73f?1:hour/(24*30)%4==3?4:2;
        }
        public bool BarrierActive=>Lots.Exists(l=>l.Key=="sperrwerk"&&l.Built&&!l.Fire&&l.Damage<85&&Graph.Connected(l.StreetId,l.S));
        public float LevelAt(float hour)
        {
            int h=(int)Floor(hour);
            float tide=MathF.Sin(hour*MathF.PI/6.21f)*1.02f;
            if(WeatherAt(h)!=3)return tide;
            int k=CampaignId=="deich"?(h%24)-8:h%9;
            float progress=Clamp((k+(hour-h))/9,0,1);
            return tide+(BarrierActive?.90f:3.60f)*MathF.Sin(progress*MathF.PI);
        }
        public float PeakIn(int hours)
        {
            float peak=Sea;
            for(int j=1;j<=hours;j++)peak=Max(peak,LevelAt(Hours+j));
            return peak;
        }
        public void Climate()
        {
            Sun=Max(0,MathF.Sin((Hours%24-6)*MathF.PI/12));
            Weather=WeatherAt(Hours);
            Wind=Clamp(.63f+.24f*MathF.Sin(Hours*.34f)+(Weather==3?.3f:0),.18f,1);
            Temperature=(Season==0?10:Season==1?21:Season==2?9:-4)+Sun*7-Weather*1.35f;
            Sea=LevelAt(Hours);
        }
        public bool UnderWater(Point p,float y)=>Sea>y&&Flood.Wet(p);
    }
}
