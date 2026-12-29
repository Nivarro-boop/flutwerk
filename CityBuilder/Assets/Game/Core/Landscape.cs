using System;
using System.Collections.Generic;
using static System.Math;

namespace Flutwerk
{
    [Serializable]
    public struct Point
    {
        public float X,Z;
        public Point(float x,float z){ X=x; Z=z; }
        public float Length => MathF.Sqrt(X*X+Z*Z);
        public float Squared => X*X+Z*Z;
        public Point Unit => this / Max(.0001f, Length);
        public Point Left => new Point(-Z,X);
        public static Point operator +(Point a,Point b)=>new Point(a.X+b.X,a.Z+b.Z);
        public static Point operator -(Point a,Point b)=>new Point(a.X-b.X,a.Z-b.Z);
        public static Point operator *(Point a,float k)=>new Point(a.X*k,a.Z*k);
        public static Point operator /(Point a,float k)=>new Point(a.X/k,a.Z/k);
        public float Dot(Point b)=>X*b.X+Z*b.Z;
        public float Cross(Point b)=>X*b.Z-Z*b.X;
        public static Point Mix(Point a,Point b,float t)=>a+(b-a)*t;
        public override string ToString()=> $"({X:0}, {Z:0})";
    }

    [Serializable]
    public struct Brush
    {
        public Point At;
        public float Radius,Height;
    }

    public sealed class Landscape
    {
        public const int Half=1024, Cell=4, Side=2*Half/Cell+1;
        public const float Deepest=-16; // tiefer lässt sich nicht graben
        public readonly int Seed, Map;
        public readonly float[] Grid = new float[Side*Side];
        public readonly List<Brush> Changes=new List<Brush>();
        public Landscape(int seed,int map)
        {
            Seed=seed;Map=map;
            System.Threading.Tasks.Parallel.For(0,Side,j=>{
                float z=j*Cell-Half;
                float river=River(z);
                for(int i=0;i<Side;i++)Grid[i+j*Side]=Ground(i*Cell-Half,z,river);
            });
        }
        public static float Hash(int x,int z,int seed)
        {
            unchecked{
                uint a=(uint)(x*374761393+z*668265263+seed*179424673);
                a=(a^(a>>13))*1274126177u;
                return ((a^(a>>16))&0xffffff)/16777216f;
            }
        }
        public static float Smooth(float a,float b,float t){
            t=Clamp((t-a)/(b-a),0,1);
            return t*t*(3-2*t);
        }
        public float Noise(float x,float z,int k=0){
            int i=(int)Floor(x),j=(int)Floor(z);
            float u=Smooth(0,1,x-i),v=Smooth(0,1,z-j);
            return (Hash(i,j,Seed+k)*(1-u)+Hash(i+1,j,Seed+k)*u)*(1-v)
                  +(Hash(i,j+1,Seed+k)*(1-u)+Hash(i+1,j+1,Seed+k)*u)*v;
        }
        public float River(float z)=> MathF.Sin(z*.005f+Seed*.57f)*24+MathF.Sin(z*.011f)*10+
            (Noise(z/330,2)-.5f)*190*Smooth(280,860,Abs(z));
        float Ground(float x,float z,float river){
            float d=Abs(x-river);
            float width=Map==1?86:Map==2?40:55;
            width+=10*(Noise(z/160,6)-.5f)+Smooth(200,720,z)*105;
            float shore=d-width;
            if(Map==1)shore=Min(shore,Abs(x+676+MathF.Sin(z/163)*71)-35);
            if(Map==2)shore=Min(shore,MathF.Sqrt((x-586)*(x-586)+(z-518)*(z-518))-173);
            // Die Bucht zieht sich weit ins östliche Flachland. Der westliche Startkorridor bleibt frei.
            if(Map==3){
                float inlet=MathF.Sqrt((x-215)*(x-215)*.52f+(z-275)*(z-275))-242;
                shore=Min(shore,inlet+42*(Noise(x/165,z/184,17)-.5f));
                shore=Min(shore,Abs(x-225-MathF.Sin(z/190)*64)-122*Smooth(-40,320,z)+Max(0,160-z));
            }
            shore=Min(shore,768-z+(Noise(x/240,17)-.5f)*270);
            float hills=Smooth(445,1000,Max(Abs(x),-z));
            if(z<0)hills*=Smooth(16,138,Abs(x+336));
            float noise=Noise(x/210,z/210,11)*.62f+Noise(x/86,z/86,4)*.26f+Noise(x/31,z/31,5)*.12f;
            var h=2.15f+noise*2.35f+hills*(noise*noise*144+Noise(x/365,z/288,7)*41);
            return -7+Smooth(-36,29,shore)*(7+h);
        }
        public float Height(Point p)=>Height(p.X,p.Z);
        public float Height(float x,float z){
            float a=Clamp((x+Half)/Cell,0,Side-1.001f), b=Clamp((z+Half)/Cell,0,Side-1.001f);
            int i=(int)a,j=(int)b,k=i+j*Side;
            float u=a-i,v=b-j;
            return u+v<=1?Grid[k]+u*(Grid[k+1]-Grid[k])+v*(Grid[k+Side]-Grid[k]):
                Grid[k+Side+1]+(1-u)*(Grid[k+Side]-Grid[k+Side+1])+(1-v)*(Grid[k+1]-Grid[k+Side+1]);
        }
        public void Sculpt(Brush brush){
            Changes.Add(brush);
            int x=(int)((brush.At.X+Half)/Cell),z=(int)((brush.At.Z+Half)/Cell),r=(int)Ceiling(brush.Radius/Cell)+1;
            float center=Height(brush.At);
            for(int j=Max(0,z-r);j<=Min(Side-1,z+r);j++)
            for(int i=Max(0,x-r);i<=Min(Side-1,x+r);i++){
                float d=(new Point(i*Cell-Half,j*Cell-Half)-brush.At).Length;
                float weight=1-Smooth(0,brush.Radius,d);
                int k=i+j*Side;
                Grid[k]=Clamp(Grid[k]+weight*(brush.Height==0?center-Grid[k]:brush.Height),Deepest,160);
            }
        }
    }
}
