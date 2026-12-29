using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flutwerk.Tests
{
    public sealed class PlanningTests
    {
        static Town Empty(){
            var t=new Town(Facility.Read(Resources.Load<TextAsset>("Services").text));
            t.Start(false,true);return t;
        }
        static Road StreetAt(Town t,Point a,Point b){
            var road=t.Plan(a,Point.Mix(a,b,.5f),b,Street.Strasse);
            Assert.IsTrue(t.AddRoad(road),t.Status);
            return road;
        }
        static Lot Place(Town t,Road r,int s,string key,int side=1){
            var lot=t.Proposal(r,s,side,key,false,out string error);
            Assert.IsNull(error,key);Assert.IsTrue(t.Insert(lot),t.Status);return lot;
        }

        [Test] public void AirportExtremitiesAndSkewTrackCornersAreProtected(){
            var t=Empty();var road=StreetAt(t,Town.Gateway,new Point(-336,200));
            var site=Place(t,road,100,"airport",-1);
            var wind=t.Proposal(road,175,-1,"wind",false,out string error);
            Assert.Greater((site.P-wind.P).Length,71);
            Assert.IsTrue(site.Overlaps(wind));Assert.IsTrue(wind.Overlaps(site));
            Assert.AreEqual("Grundstück belegt",error);
            Assert.IsFalse(t.Insert(wind));
            Assert.AreEqual(1,t.Lots.Count);
            var shortAxis=site.Front;var longAxis=site.Front.Left;
            Assert.IsTrue(site.Crosses(site.P+shortAxis*16+longAxis*90,site.P+shortAxis*61+longAxis*45,4));
            Assert.IsFalse(site.Crosses(site.P+shortAxis*26+longAxis*96,site.P+shortAxis*69+longAxis*53,4));
            Place(t,road,181,"wind",-1);
        }

        [Test] public void ShortRoadCannotBeBilledTwiceInEitherDirection(){
            var t=Empty();var a=Town.Gateway;var b=a+new Point(0,12);
            StreetAt(t,a,b);
            var midpoint=Point.Mix(a,b,.5f);
            Assert.AreEqual("Straßen überlappen",t.Plan(a,midpoint,b,Street.Strasse).Error);
            Assert.AreEqual("Straßen überlappen",t.Plan(b,midpoint,a,Street.Wohnweg).Error);
        }

        [Test] public void RezonePreviewIncludesChangesButDoesNotMutateAnything(){
            var t=Empty();StreetAt(t,Town.Gateway,new Point(-336,-120));
            var at=new Point(-315,-230);
            int first=t.Zone(at,"R",false,39);Assert.Greater(first,1);
            var building=t.Lots.First();building.Level=1;
            var before=t.Snapshot();
            var shown=t.Zoning(at,"C",false,72);
            Assert.AreEqual(first-1,shown.Count(b=>b.Id!=0));
            Assert.Greater(shown.Count,first);
            CollectionAssert.AreEqual(before,t.Snapshot());
            Assert.AreEqual(shown.Count,t.Zone(at,"C",false,72));
            Assert.AreEqual("R",building.Key);
            Assert.IsEmpty(t.Zoning(at,"C",false,72));
        }

        [Test] public void UpgradeUsesQuotedCostAndKeepsLocalRestrictions(){
            var t=Empty();var r=StreetAt(t,Town.Gateway,new Point(-336,-124));
            r.SpeedLimit=30;r.Flow=19;t.SetUtilities(r);
            t.Sandbox=false;t.Progression=true;
            var plan=t.PlanUpgrade(r,Street.Wohnweg,out string error);
            Assert.IsNull(error);double before=t.Money;
            Assert.IsTrue(t.Upgrade(r,Street.Wohnweg),t.Status);
            var result=t.Link(r.Id);
            Assert.AreEqual(plan.Cost,before-t.Money);
            Assert.AreEqual(30,result.SpeedLimit);Assert.AreEqual(19,result.Flow);
            Assert.IsFalse(result.PowerLine);Assert.IsFalse(result.WaterLine);
            Assert.IsFalse(t.Upgrade(r,Street.Strasse));
            var house=Place(t,result,112,"wind");
            t.Refresh();Assert.AreEqual(0,t.Output(house,0));
            Assert.IsTrue(t.Diagnose().Any(a=>a.Tool=="utilities"));
            Assert.IsNotNull(t.PlanUpgrade(result,Street.Strasse,out error));
            Assert.AreEqual("Gebäude im Weg",error);
        }

        [Test] public void DispatchUsesDryDetourAndReturnsToReopenedRoute(){
            var t=Empty();var a=new Point(-336,-280);var b=new Point(-336,-180);
            var start=StreetAt(t,Town.Gateway,a);
            var bridge=StreetAt(t,a,b);var end=StreetAt(t,b,new Point(-336,-72));
            var east=new Point(80,0);
            StreetAt(t,a,a+east);StreetAt(t,a+east,b+east);StreetAt(t,b+east,b);
            var fire=Place(t,start,50,"wache");var home=Place(t,end,36,"R");home.Level=1;
            var d=t.ServiceDistance(fire,home);
            Assert.AreEqual(190,d,.01f);
            bridge.Flooded=true;t.Graph.RefreshAccess();
            Assert.AreEqual(d+160,t.ServiceDistance(fire,home),.01f);
            end.Flooded=true;t.Graph.RefreshAccess();
            Assert.IsTrue(float.IsPositiveInfinity(t.ServiceDistance(fire,home)));
            end.Flooded=bridge.Flooded=false;t.Graph.RefreshAccess();
            Assert.AreEqual(d,t.ServiceDistance(fire,home),.01f);
        }

        [Test] public void PoweredDrainageReopensRoadAndGeneratorInSameUpdate(){
            var t=Empty();
            // Der nördliche Polder steht bei einer Flut rund einen Meter unter Wasser.
            for(int j=0;j<Landscape.Side;j++)for(int i=0;i<Landscape.Side;i++){
                float z=j*Landscape.Cell-Landscape.Half;
                t.Land.Grid[j*Landscape.Side+i]=4-2*Landscape.Smooth(-284,-236,z);
            }
            t.TerrainVersion++;
            var joint=new Point(-336,-288);
            var high=StreetAt(t,Town.Gateway,joint);var low=StreetAt(t,joint,new Point(-336,-172));
            Place(t,high,24,"wind");var pump=Place(t,high,62,"pumpwerk");
            var second=Place(t,low,93,"wind");
            t.Hours=Enumerable.Range(48,5000).First(h=>t.LevelAt(h)>2.6f&&t.LevelAt(h)<3.35f);
            pump.Fire=true;t.Refresh();Assert.IsTrue(low.Flooded);Assert.IsFalse(second.Linked);
            var prior=t.Utilities.Capacity[0];
            pump.Fire=false;t.Refresh();
            Assert.IsFalse(low.Flooded);Assert.IsTrue(second.Linked);
            Assert.AreEqual(0,second.WaterDepth);
            Assert.AreEqual(2*prior,t.Utilities.Capacity[0],.1);
            t.Refresh();Assert.IsTrue(second.Linked);
            pump.Fire=true;t.Refresh();Assert.IsFalse(second.Linked);
        }

        [Test] public void TripsOfDepartedResidentsAreRemovedAndSlotsRemainConsistent(){
            var t=Empty();var r=StreetAt(t,Town.Gateway,new Point(-336,-110));
            Place(t,r,22,"bio",-1);Place(t,r,67,"brunnen",-1);Place(t,r,210,"sicker",-1);
            var home=Place(t,r,80,"R");home.Level=1;
            var job=Place(t,r,160,"C");job.Level=1;
            for(int j=0;j<9;j++)t.People.Add(new Resident{Id=t.Next++,Home=home.Id,Age=25});
            var old=t.People.Select(p=>p.Id).ToArray();
            Assert.IsTrue(t.Send(home,job,6,old[0]));
            Assert.IsTrue(t.Send(home,job,6,old[8]));
            t.Hour(false);
            CollectionAssert.AreEqual(old.Skip(3).ToArray(),t.People.Select(p=>p.Id).ToArray());
            Assert.AreEqual(old[8],t.Cars.Single().Owner);
            var saved=t.Snapshot();CollectionAssert.AreEqual(saved,Town.Restore(saved,t.Catalog).Snapshot());
        }
    }
}
