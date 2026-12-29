using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Flutwerk.Viaduct;

namespace Flutwerk
{
    public sealed partial class CityRenderer
    {
        public bool ShowTransit;
        readonly Dictionary<string,Crowd> movingKit=new Dictionary<string,Crowd>();
        readonly List<Lot> sites=new List<Lot>();
        readonly Crowd metroGuide=new Crowd(),blueGlow=new Crowd();
        void Kit(string name,Vector3 position,Quaternion rotation,Vector3 scale){
            if(!movingKit.TryGetValue(name,out var batch))movingKit[name]=batch=new Crowd();
            batch.Add(Matrix4x4.TRS(position,rotation,scale));
        }
        void Construction(Town town){
            foreach(var lot in sites){
                if(lot.Built||lot.Progress<=0)continue;
                var pos=V(lot.P,lot.Y);
                if(!Crowd.Visible(pos,36))continue;
                var rot=Facing(lot.Front);
                Kit("site",pos,rot,Vector3.one);
                int floors=lot.Dense?5:lot.Key=="I"?2:3;
                for(int i=0;i<CeilToInt(floors*lot.Progress);i++)
                    Kit("slab",pos+Vector3.up*(.15f+3.1f*i),rot,new Vector3(1,Clamp(floors*lot.Progress-i,.15f,1),1));
                if(lot.Progress>.07f&&(lot.Dense||lot.Id%3==0)){
                    var crane=pos+rot*new Vector3(-5.65f,.14f,-8.6f);
                    Kit("mast",crane,rot,Vector3.one);
                    Kit("jib",crane+Vector3.up*20,rot*Quaternion.Euler(0,30+Sin(town.TrafficClock*.19f+lot.Id)*42,0),Vector3.one);
                }
            }
        }
        void Station(Town town,Lot station){
            var axis=Facing(station.Front)*Vector3.right;
            bool start=true,end=true;
            foreach(var line in town.Lines){
                if(line.Mode!=TransitMode.Rail||line.Error!="")continue;
                int index=line.Stops.IndexOf(station.Id);
                if(index<0)continue;
                start=index==0;end=index==line.Stops.Count-1;
                var prev=start?Vector3.zero:V(station.P-town.Plot(line.Stops[index-1]).P,0).normalized;
                var next=end?Vector3.zero:V(town.Plot(line.Stops[index+1]).P-station.P,0).normalized;
                axis=(prev+next).normalized;if(axis.sqrMagnitude<.1f)axis=next;
                break;
            }
            var p=V(station.P,station.Y);
            var rot=Quaternion.LookRotation(axis);
            Add("platform",Matrix4x4.TRS(p,rot*Quaternion.Euler(0,90,0),Vector3.one),station);
            // The central platform leaves room for both tracks, including unconnected terminus stubs.
            void Stub(int sign){
                var center=p+Vector3.up*7.3f+axis*(sign*11);
                Add("track",Matrix4x4.TRS(center,rot,new Vector3(1,1,22.02f)),station);
                for(int j=-1;j<=1;j++)Add("ties",Matrix4x4.TRS(center+axis*(j*7.33f),rot,new Vector3(1,1,22/21f)),station);
            }
            if(start)Stub(-1);
            if(end)Stub(1);
        }
        void Track(Vector3 p,Quaternion rotation,float length){
            Kit("track",p,rotation,new Vector3(1,1,length+.02f));
            if(Crowd.DistanceSquared(p)>240*240)return;
            int units=Max(1,RoundToInt(length/7));
            for(int j=0;j<units;j++)
                Kit("ties",p+rotation*Vector3.forward*((j+.5f)/units-.5f)*length,rotation,new Vector3(1,1,length/(units*7)));
        }
        void Transport(Town town){
            metroGuide.Clear();
            foreach(var line in town.Lines){
                if(!line.OnRails||line.Course.Count<2||line.Error!="")continue;
                bool metro=line.Mode==TransitMode.Metro;
                if(metro&&!ShowTransit)continue;
                for(int i=1;i<line.Course.Count;i++){
                    var a=town.Plot(line.Stops[i-1]);var b=town.Plot(line.Stops[i]);
                    Vector3 start=V(a.P,a.Y+7.3f),end=V(b.P,b.Y+7.3f);
                    var rot=Quaternion.LookRotation(end-start);
                    int spans=CeilToInt((end-start).magnitude/(metro?12:21));
                    for(int j=0;j<spans;j++){
                        Vector3 p=Vector3.Lerp(start,end,(j+.5f)/spans);
                        if(!Crowd.Visible(p,36))continue;
                        float length=(end-start).magnitude/spans;
                        if(metro){
                            p.y=Max(town.Sea,town.Land.Height(p.x,p.z))+.7f;
                            metroGuide.Add(Matrix4x4.TRS(p,rot,new Vector3(3.2f,1,length*.78f)),new Vector4(.04f,.84f,.87f,.95f));
                            continue;
                        }
                        Track(p,rot,length);
                        var column=Vector3.Lerp(start,end,(float)j/spans);
                        if(j==0||town.Near(new Point(column.x,column.z),4,out _)!=null)continue;
                        float height=column.y-town.Land.Height(column.x,column.z)+.4f;
                        Kit("pier",column,Quaternion.identity,new Vector3(1,height,1));
                    }
                }
                if(!line.Active)continue;
                for(int j=0;j<line.Fleet;j++){
                    line.TrainPosition(town.TrafficClock,j,out int i,out float f,out int dir,out float side);
                    var a=town.Plot(line.Stops[i]);var b=town.Plot(line.Stops[i+1]);
                    var delta=V(b.P-a.P,b.Y-a.Y);
                    var heading=Quaternion.LookRotation(dir*delta);
                    Vector3 center=V(Point.Mix(a.P,b.P,f),Lerp(a.Y,b.Y,f)+7.33f);
                    // In transit view the underground vehicle is projected onto the route.
                    if(metro)center.y=Max(town.Sea,town.Land.Height(center.x,center.z))+.82f;
                    center+=heading*Vector3.right*(side*1.92f);
                    for(int car=-1;car<=1;car++)
                        Kit(metro?"ubahn":"zug",center+heading*Vector3.forward*(car*13.72f),heading,Vector3.one);
                }
            }
            metroGuide.Draw(square,pipe,false,false);
            foreach(var hub in town.Services)if(hub.Key=="airport"&&Town.Operational(hub)){
                var rot=Facing(hub.Front);
                var apron=V(hub.P,hub.Y+.31f);
                for(int i=-1;i<=1;i+=2)
                    Kit("plane",apron+rot*new Vector3(i*24,0,-.8f),rot,new Vector3(.82f,.82f,.82f));
                // Land, stop, take off. The ends of the flight are beyond the map boundary.
                float t=Repeat(town.TrafficClock+hub.Id+24,114)-57;
                float run=Max(0,Abs(t)-2),distance=run*run*1.13f;
                float height=Max(0,distance-42)*.24f;
                var plane=apron+rot*new Vector3(-Sign(t)*distance,height,-19);
                float slope=SmoothStep(0,t<0?5:-13,Clamp01((distance-31)/32));
                Kit("plane",plane,rot*Quaternion.Euler(0,-90,0)*Quaternion.Euler(slope,0,0),Vector3.one);
            }
        }
        void MotorLights(Town town,Vehicle car,Vector3 p,Quaternion rotation){
            if(car.Kind==4){
                float side=Repeat(town.TrafficClock*3.4f,1)<.5f?-1:1;
                Kit("blitz",p+rotation*new Vector3(.74f*side,3.35f,2.7f),rotation,Vector3.one);
                blueGlow.Add(Matrix4x4.TRS(p+rotation*new Vector3(side*2,.24f,1.9f),rotation,new Vector3(11,1,13)),new Vector4(.06f,.34f,1.3f,.93f));
            }
            if(car.Kind==0&&car.Speed<1.6f&&Crowd.DistanceSquared(p)<180*180){
                for(int j=-1;j<=1;j+=2)Kit("brake",p+rotation*new Vector3(.64f*j,.71f,-2.14f),rotation,Vector3.one);
            }
        }
    }
}
