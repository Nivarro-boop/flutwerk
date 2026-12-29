using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Flutwerk
{
    public sealed partial class Player
    {
        const int MapPixels=352;
        Texture2D cityMap;
        Color32[] mapGround,mapInk;
        (Landscape land,int terrain,int roads,int plots,int version,int districts) mapVersion;

        // Put a label inside the painted area even if its centre falls in a bend of the river.
        IEnumerable<(int block,List<int> area)> Quarters(){
            var visited=new HashSet<int>();
            for(int i=0;i<City.Districts.Length;i++){
                if(City.Districts[i]==0||visited.Contains(i))continue;
                var area=City.QuarterCells(i);visited.UnionWith(area);
                var mean=new Point(0,0);
                foreach(int cell in area)mean+=Town.BlockCenter(cell);
                mean/=area.Count;
                int centre=i;float best=float.MaxValue;
                foreach(int cell in area){
                    float distance=(Town.BlockCenter(cell)-mean).Squared;
                    if(distance<best){best=distance;centre=cell;}
                }
                yield return (centre,area);
            }
        }

        Town labelTown;
        int labelVersion;
        readonly List<(Label label,Vector3 position)> placeNames=new();
        readonly List<Rect> usedRects=new();
        void DistrictLabels(){
            bool show=view.Layer==15||panel=="life"&&cityTab==1;
            if(show&&(labelTown!=City||labelVersion!=City.DistrictVersion)){
                labelTown=City;labelVersion=City.DistrictVersion;
                foreach(var item in placeNames)item.label.RemoveFromHierarchy();
                placeNames.Clear();
                foreach(var (block,_) in Quarters()){
                    var point=Town.BlockCenter(block);
                    string name=City.QuarterAt(point);if(name=="")continue;
                    var label=Text(markers,name,"placeName");label.enableRichText=false;
                    label.pickingMode=PickingMode.Ignore;
                    label.style.borderLeftColor=ModelLibrary.ColorOf(CityRenderer.DistrictColors[City.Districts[block]]);
                    placeNames.Add((label,Viaduct.V(point,City.Land.Height(point)+12)));
                }
            }
            usedRects.Clear();
            foreach(var item in placeNames){
                var label=item.label;
                if(!show){Show(label,false);continue;}
                var at=eye.WorldToViewportPoint(item.position);
                float w=float.IsNaN(label.layout.width)||label.layout.width<1?110:label.layout.width;
                var rect=new Rect(at.x*ui.layout.width-w*.5f,(1-at.y)*ui.layout.height-15,w+8,36);
                bool on=at.z>0&&rect.yMin>70&&rect.yMax<ui.Q("bottom").layout.y&&rect.xMin>6&&rect.xMax<ui.layout.width-6;
                if(on)foreach(var used in usedRects)if(rect.Overlaps(used)){on=false;break;}
                Show(label,on);
                if(on){label.style.translate=new Translate(rect.x,rect.y);usedRects.Add(rect);}
            }
        }

        // Textur und Welt haben Norden oben (+Z). UI Toolkit zählt Y von oben.
        void RefreshMap(){
            var version=(City.Land,City.TerrainVersion,City.RoadVersion,City.Footprints,City.Version,City.DistrictVersion);
            if(cityMap&&version==mapVersion)return;
            const int n=MapPixels;
            const float stride=2048f/n;
            if(!cityMap){
                cityMap=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                mapGround=new Color32[n*n];mapInk=new Color32[n*n];
            }
            if(City.Land!=mapVersion.land||City.TerrainVersion!=mapVersion.terrain){
                Color water=ModelLibrary.ColorOf("144862"),shore=ModelLibrary.ColorOf("297b90");
                Color green=ModelLibrary.ColorOf("41685b"),hill=ModelLibrary.ColorOf("a5aa80");
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    float u=(x+.5f)*stride-1024,v=(y+.5f)*stride-1024;
                    float h=City.Land.Height(u,v);
                    var c=h<.7f?Color.Lerp(water,shore,InverseLerp(-7,1,h)):
                        Color.Lerp(green,hill,InverseLerp(4,70,h))*Clamp(1+(City.Land.Height(u-stride,v+stride)-h)*.075f,.62f,1.25f);
                    c.a=1;mapGround[x+y*n]=c;
                }
            }
            mapGround.CopyTo(mapInk,0);
            int Pixel(float p)=>Clamp((int)((p+1024)/stride),0,n-1);
            var colours=System.Array.ConvertAll(CityRenderer.DistrictColors,ModelLibrary.ColorOf);
            for(int k=0;k<City.Districts.Length;k++){
                if(City.Districts[k]==0)continue;
                var at=Town.BlockCenter(k);var tint=colours[City.Districts[k]];
                for(int y=Pixel(at.Z-16);y<=Pixel(at.Z+15);y++)
                    for(int x=Pixel(at.X-16);x<=Pixel(at.X+15);x++)mapInk[x+y*n]=Color.Lerp(mapGround[x+y*n],tint,.29f);
            }
            var zones=System.Array.ConvertAll(zoneColors,ModelLibrary.ColorOf);
            var service=ModelLibrary.ColorOf("f4b4a3");
            foreach(var lot in City.Lots){
                int x=Pixel(lot.P.X),y=Pixel(lot.P.Z);
                int zone=Town.ZoneOf(lot.Key);
                var colour=zone<0?service:zones[zone];
                int r=Clamp(RoundToInt(lot.Width/stride*.4f),1,4);
                for(int j=Max(0,y-r);j<=Min(n-1,y+r);j++)
                    for(int i=Max(0,x-r);i<=Min(n-1,x+r);i++)mapInk[i+j*n]=colour;
            }
            Color32 asphalt=ModelLibrary.ColorOf("d4e5e9"),highway=ModelLibrary.ColorOf("ffbe54");
            foreach(var road in City.Roads){
                for(int i=1;i<road.Points.Length;i++){
                    var a=road.Points[i-1];var b=road.Points[i];
                    int steps=Max(1,CeilToInt(Max(Abs(a.X-b.X),Abs(a.Z-b.Z))/stride));
                    for(int j=0;j<=steps;j++){
                        var p=Point.Mix(a,b,(float)j/steps);
                        mapInk[Pixel(p.X)+Pixel(p.Z)*n]=road.Outside?highway:asphalt;
                    }
                }
            }
            foreach(var line in City.Lines){
                if(!line.OnRails||line.Error!="")continue;
                Color32 route=ModelLibrary.ColorOf(line.Mode==TransitMode.Rail?"fa654c":"23e3e3");
                for(int k=1;k<line.Course.Count;k++){
                    var a=line.Course[k-1];var b=line.Course[k];
                    int steps=Max(1,CeilToInt((a-b).Length/stride*2));
                    for(int j=0;j<=steps;j++){
                        var at=Point.Mix(a,b,(float)j/steps);
                        mapInk[Pixel(at.X)+Pixel(at.Z)*n]=route;
                    }
                }
                foreach(var stop in line.Course){
                    int x=Pixel(stop.X),y=Pixel(stop.Z);
                    for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)
                        if(i*i+j*j<=5&&x+i>=0&&x+i<n&&y+j>=0&&y+j<n)
                            mapInk[x+i+(y+j)*n]=i*i+j*j<2?(Color32)Color.white:route;
                }
            }
            cityMap.SetPixels32(mapInk);cityMap.Apply(false,false);
            mapVersion=version;
        }

        void JumpToMap(Vector2 normalized){
            ClearPlan();
            Focus(new Point(2048*Clamp01(normalized.x)-1024,1024-2048*Clamp01(normalized.y)),Clamp(destRange,150,470));
        }

        void DrawCityMap(){
            RefreshMap();
            var map=Box(body,"overview");
            map.style.backgroundImage=cityMap;
            Text(map,"N","north");
            var arrow=Box(map,"bearing",false);
            arrow.generateVisualContent+=context=>{
                var pen=context.painter2D;
                pen.BeginPath();pen.MoveTo(new Vector2(10,1));pen.LineTo(new Vector2(18,18));
                pen.LineTo(new Vector2(10,14));pen.LineTo(new Vector2(2,18));pen.ClosePath();
                pen.fillColor=Color.white;pen.Fill();pen.lineWidth=2;pen.strokeColor=ModelLibrary.ColorOf("09253c");pen.Stroke();
            };
            void Locate(){
                arrow.style.left=Length.Percent(50+focus.x/20.48f);
                arrow.style.top=Length.Percent(50-focus.z/20.48f);
                arrow.style.rotate=new Rotate(new Angle(azimuth,AngleUnit.Degree));
            }
            Locate();
            map.schedule.Execute(Locate).Every(40);
            map.schedule.Execute(()=>{RefreshMap();map.MarkDirtyRepaint();}).Every(500);
            map.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||map.contentRect.width<=0)return;
                var pos=e.localPosition;
                JumpToMap(new Vector2(pos.x/map.contentRect.width,pos.y/map.contentRect.height));
                e.StopPropagation();
            });
            Text(body,L("Klicke auf die Karte, um dorthin zu springen. Der Pfeil zeigt deine Blickrichtung.",
                "Click the map to jump there. The arrow shows your viewing direction."),"note");
            var legend=Box(body,"row wrap");
            for(int i=0;i<6;i++){
                var item=Box(legend,"mapKey row");
                Box(item,"swatch").style.backgroundColor=ModelLibrary.ColorOf(i==4?"f4b4a3":i==5?"ffbe54":zoneColors[i]);
                Text(item,i==4?L("Einrichtungen","Services"):i==5?"A 7":BuildingName(Town.Zones[i].ToString()),"small");
            }
            foreach(var mode in new[]{TransitMode.Rail,TransitMode.Metro}){
                if(!City.Lines.Exists(l=>l.Mode==mode))continue;
                var item=Box(legend,"mapKey row");
                Box(item,"swatch").style.backgroundColor=ModelLibrary.ColorOf(mode==TransitMode.Rail?"fa654c":"23e3e3");
                Text(item,mode==TransitMode.Rail?L("Bahn","Rail"):L("U-Bahn","Metro"),"small");
            }
            foreach(var (block,_) in Quarters()){
                var at=Town.BlockCenter(block);string name=City.QuarterAt(at);
                if(name!="")Btn(body,name,()=>Focus(at,235),"","","district");
            }
            Btn(body,L("Stadt zentrieren","Centre city"),()=>{ClearPlan();FrameCity();},"primary","","view");
        }
    }
}
