using System;
using System.Collections.Generic;
using System.Linq;
namespace Flutwerk
{
    public sealed partial class Town
    {
        public void Start(bool demo,bool free){
            Sandbox=true;
            void StreetLine(float x,float z,float u,float v,Street type,bool outside=false){
                var a=new Point(x,z);var b=new Point(u,v);
                var r=Plan(a,Point.Mix(a,b,.5f),b,type);
                r.Outside=outside;
                if(!AddRoad(r))throw new InvalidOperationException(a+" → "+b+" "+r.Error);
            }
            StreetLine(-336,-1012,-336,-384,Street.Schnellstrasse,true);
            if(!demo){Sandbox=free;Refresh();return;}
            StreetLine(-336,-384,-336,352,Street.Allee);
            StreetLine(-470,0,478,0,Street.Allee);
            StreetLine(-430,-240,430,-240,Street.Strasse);
            StreetLine(-430,240,-336,240,Street.Wohnweg);
            StreetLine(-336,240,422,240,Street.Strasse);
            foreach(int x in new[]{-432,-248,-160,160,248,336,424})
                StreetLine(x,-340,x,336,x==248?Street.Allee:Street.Strasse);
            foreach(int z in new[]{-320,-160,-80,80,160,320}){
                StreetLine(-432,z,-160,z,Street.Wohnweg);
                StreetLine(160,z,424,z,Street.Wohnweg);
            }
            void Place(string key,int x,int z){
                for(int radius=0;radius<240;radius+=9)
                for(int i=0;i<20;i++){
                    var b=Preview(new Point(x+radius*MathF.Cos(i*.31416f),z+radius*MathF.Sin(i*.31416f)),key,false,out var error);
                    if(error==null){Insert(b);return;}
                }
            }
            Place("waerme",-404,-273);Place("gas",-378,-294);Place("turm",-304,-296);
            Place("turm",380,-205);Place("filter",384,270);Place("wasserwerk",-139,-191);Place("klaerwerk",-139,-290);Place("recycling",392,-278);
            Place("schule",-216,112);Place("bibliothek",204,104);Place("loeschzug",-281,54);
            Place("revier",276,-46);Place("klinik",-298,-36);Place("sport",288,207);
            Place("park",-200,196);Place("platz",187,-30);Place("pavillon",-184,-48);
            Place("bad",392,192);Place("kita",-384,107);Place("rettung",365,123);
            Place("leuchtturm",132,121);Place("oper",-128,106);Place("markt",284,-116);
            Place("wind",394,-318);Place("wind",354,-318);Place("wind",310,-318);
            foreach(var r in Roads)if(r.Lots)for(float s=8;s<r.Length;s+=16)for(int side=-1;side<=1;side+=2){
                var p=r.At(s,out _,out var dir)+dir.Left*(side*(r.Half+13));
                float rand=Landscape.Hash((int)p.X,(int)p.Z,Land.Seed);
                if(rand<.13f)continue;
                bool core=Math.Abs(p.X)<300 && Math.Abs(p.Z)<157;
                string key=p.Z< -211 && p.X>270?"I":core&&p.X>0 && rand<.45f?"O":rand>.84f?"C":"R";
                bool dense=core && rand<.74f;
                var b=Proposal(r,s,side,key,dense,out var error);
                if(error!=null)continue;
                Insert(b);b.Level=dense?1+(int)(Landscape.Hash(b.Id,14,Land.Seed)*4):1+(int)(rand*3);
                if(dense && b.Key=="O" && b.Id%5==1)b.Level=5;
                if(b.Home){
                    int size=(int)(b.Capacity*(.37f+rand*.35f));
                    for(int i=0;i<size;i++){
                        People.Add(new Resident{Id=Next++,Home=b.Id,Household=Next-i%3,Age=i%4==3?12:19+(Next%48),Education=Next%3});
                        b.Residents++;
                    }
                }
            }
            Hours=28;
            for(int i=0;i<6;i++)Hour(false);
            for(int i=0;i<People.Count;i+=7){var a=People[i];if(a.Work!=0)Commute(a,Plot(a.Home),Plot(a.Work));if(i%91==0)Move(1.7f);}
            if(Homes.Count>0 && Shops.Count>0)CreateLine(Homes[0].Id,Shops[Shops.Count-1].Id);
            Sandbox=free;Money=180000;Status="";Announcements.Clear();Refresh();EstimateBudget();
        }
    }
}
