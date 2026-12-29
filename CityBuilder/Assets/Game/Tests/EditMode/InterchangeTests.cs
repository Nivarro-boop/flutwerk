using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flutwerk.Tests
{
    public sealed class InterchangeTests
    {
        Town New(int map=0,int seed=11){
            var t=new Town(Facility.Read(Resources.Load<TextAsset>("Services").text),seed,map);
            t.Start(false,false);return t;
        }
        Road Plan(Town t,Point a,Point b,Street type=Street.Strasse)=>t.Plan(a,(a+b)*.5f,b,type);
        Road Connect(Town t){
            var r=Plan(t,Town.Gateway,new Point(-336,-100));
            Assert.IsTrue(t.AddRoad(r),t.Status);return r;
        }
        Lot Build(Town t,Road r,int s,string key,int side=-1){
            var l=t.Proposal(r,s,side,key,false,out var error);
            Assert.IsNull(error,key);Assert.IsTrue(t.Insert(l),t.Status);return l;
        }

        [TestCase(0,11)]
        [TestCase(1,63)]
        [TestCase(2,907)]
        [TestCase(3,144)]
        public void BothCarriagewaysConnectViaRampsAndNotThroughTheDeck(int map,int seed){
            var t=New(map,seed);
            Assert.IsTrue(t.Progression);Assert.IsFalse(t.HasAccess);
            Assert.AreEqual(130000,t.Money);
            var fly=t.Roads.Single(r=>r.Region==RegionalRoad.Flyover);
            var spine=Connect(t);
            Assert.IsTrue(t.HasAccess);
            Assert.AreEqual(2,t.Graph.Marks[fly.Id].Count);
            foreach(var m in t.Roads.Where(r=>r.Region==RegionalRoad.Main)){
                var entry=t.Graph.Route(m,4,spine,100);
                var exit=t.Graph.Route(spine,100,m,m.Length-4);
                Assert.IsNotNull(entry);Assert.IsNotNull(exit);
                foreach(var path in new[]{entry,exit}){
                    Assert.AreEqual(1,path.Count(h=>h.Link.Region==RegionalRoad.Slip));
                    Assert.IsTrue(path.All(h=>h.Link.Type!=Street.Einbahn||h.Direction==1));
                }
                var cross=Network.Intersections(m,fly).First();
                m.At(cross.a,out float low,out _);fly.At(cross.b,out float high,out _);
                Assert.Greater(high-low,6);
                Assert.IsFalse(t.Remove(m.At(16,out _,out _)));
                Assert.IsFalse(t.ReverseRoad(m));Assert.IsFalse(t.SetUtilities(m));
            }
            var restored=Town.Restore(t.Snapshot(),t.Catalog);
            Assert.IsTrue(restored.HasAccess);
            CollectionAssert.AreEqual(t.Snapshot(),restored.Snapshot());
        }
        [Test] public void NormalStartRejectsBypassesAndChargesOnlyForSuccess(){
            var t=New();double budget=t.Money;
            Assert.IsFalse(t.AddRoad(Plan(t,new Point(200,-100),new Point(200,100))));
            Assert.IsFalse(t.AddRoad(Plan(t,Town.Gateway,new Point(-336,-100),Street.Radweg)));
            Assert.IsFalse(t.AddRoad(Plan(t,Town.Gateway,new Point(-336,-100),Street.Einbahn)));
            Assert.IsFalse(t.AddRoad(Plan(t,Town.Gateway,new Point(-336,-100),Street.Allee)));
            Assert.AreEqual(budget,t.Money);
            var spine=Connect(t);Assert.AreEqual(budget-spine.Cost,t.Money);
            Assert.IsFalse(t.AddRoad(Plan(t,new Point(-480,-400),new Point(-480,-740))));
            Assert.IsFalse(t.AddRoad(spine));Assert.AreEqual(budget-spine.Cost,t.Money);
            var island=Plan(t,new Point(-264,-320),new Point(-264,-120));Assert.IsTrue(t.AddRoad(island));
            Assert.IsTrue(t.AddRoad(Plan(t,new Point(-336,-220),new Point(-264,-220),Street.Radweg)));
            Assert.IsFalse(t.Graph.Connected(island.Id));
            Assert.AreEqual(0,t.Zone(new Point(-261,-260),"R",false,32));
            t.Proposal(island,24,1,"wind",false,out var error);Assert.IsNotNull(error);
        }
        [Test] public void RecheckCostLevelAndOccupancyAtClick(){
            var t=New();var r=Connect(t);
            var candidate=t.Proposal(r,50,1,"wind",false,out var error);Assert.IsNull(error);
            t.Money=0;
            Assert.IsFalse(t.Insert(candidate));Assert.IsEmpty(t.Lots);Assert.AreEqual(0,t.Money);
            t.Money=100000;
            Build(t,r,50,"wind",1);var cash=t.Money;
            Assert.IsFalse(t.Insert(candidate));Assert.AreEqual(cash,t.Money);
            var locked=t.Proposal(r,130,1,"heizkraft",false,out error);
            Assert.IsNotNull(error);Assert.IsFalse(t.Insert(locked));Assert.AreEqual(cash,t.Money);
            t.Milestone=2;Build(t,r,130,"heizkraft",1);t.Refresh();
            Assert.Greater(t.Utilities.Capacity[0],8200);
        }
        [Test] public void ConnectionAndLocalUtilitiesAreRequiredForGrowth(){
            var t=New();var r=Connect(t);
            Build(t,r,30,"wind");Build(t,r,70,"brunnen");
            var home=Build(t,r,200,"R",1);
            t.Refresh();Assert.AreEqual(Town.GrowthBlock.Sewage,t.Blocked(home));
            for(int i=0;i<20;i++)t.Hour(false);
            Assert.IsFalse(home.Built);
            Build(t,r,110,"sicker");t.Refresh();
            Assert.AreEqual(Town.GrowthBlock.None,t.Blocked(home));
            Assert.IsTrue(t.SetUtilities(r));
            Assert.AreEqual(Town.GrowthBlock.Power,t.Blocked(home));
            Assert.AreEqual(0,t.Utilities.Capacity[0]);
            Assert.IsTrue(t.SetUtilities(r));
            var other=Plan(t,new Point(-336,-120),new Point(-200,-120));
            Assert.IsTrue(t.AddRoad(other),t.Status);
            var second=Build(t,other,72,"R",1);
            Assert.IsTrue(t.SetUtilities(other));Assert.Greater(t.Utilities.Capacity[0],0);
            Assert.AreEqual(Town.GrowthBlock.Power,t.Blocked(second));
            for(int i=0;i<24;i++)t.Hour();
            Assert.Greater(t.People.Count,0);Assert.IsFalse(second.Built);
            Assert.IsTrue(t.Cars.Any(c=>c.Path.Any(h=>h.Link.Region==RegionalRoad.Slip)));
        }
        [Test] public void DemolishingFeederStreetDisconnectsTheNeighbourhood(){
            var t=New();
            var joint=new Point(-336,-300);
            var stub=Plan(t,Town.Gateway,joint);
            var end=new Point(-336,-100);
            Assert.IsTrue(t.AddRoad(stub));var r=Plan(t,joint,end);Assert.IsTrue(t.AddRoad(r));
            Build(t,r,24,"wind");Build(t,r,61,"brunnen");Build(t,r,105,"sicker");
            var house=Build(t,r,155,"R",1);
            Assert.IsTrue(t.Remove(new Point(-336,-346)));t.Refresh();
            Assert.IsFalse(t.HasAccess);Assert.AreEqual(Town.GrowthBlock.Road,t.Blocked(house));
            Assert.IsTrue(t.AddRoad(Plan(t,Town.Gateway,joint)));t.Refresh();
            Assert.IsTrue(t.HasAccess);Assert.AreEqual(Town.GrowthBlock.None,t.Blocked(house));
        }
        [Test] public void OneWayRequiresExitAndKeepsPlotOnReversal(){
            var t=New();var main=Connect(t);
            var p=main.At(50,out _,out _);var q=p+new Point(115,0);
            var side=t.Plan(p,(p+q)*.5f+new Point(0,-12),q,Street.Einbahn);
            Assert.IsTrue(t.AddRoad(side),t.Status);
            Assert.IsFalse(t.Graph.Connected(side.Id));
            t.Proposal(side,64,-1,"wind",false,out string error);Assert.IsNotNull(error);
            var exit=main.At(212,out _,out _);
            Assert.IsTrue(t.AddRoad(Plan(t,q,exit)),t.Status);
            Assert.IsTrue(t.Graph.Connected(side.Id));
            var lot=Build(t,side,60,"wind",-1);
            var center=lot.P;var end=side.At(lot.S,out _,out _);side.SpeedLimit=40;
            t.Money=0;
            Assert.IsTrue(t.ReverseRoad(side),t.Status);
            var reverse=t.Link(side.Id);Assert.AreEqual(40,reverse.SpeedLimit);
            Assert.Less((reverse.At(lot.S,out _,out _)-end).Length,.01f);
            Assert.Less((lot.P-center).Length,.001f);
            Assert.AreEqual(1,lot.Side);Assert.AreEqual(0,t.Money);
            t.Refresh();t.EstimateBudget();
            CollectionAssert.AreEqual(t.Snapshot(),Town.Restore(t.Snapshot(),t.Catalog).Snapshot());
        }
        [Test] public void PreviewCannotGrantRoadOrBuildingBenefits(){
            var t=New();var road=Plan(t,Town.Gateway,new Point(-336,-100));
            road.Cost=0;Assert.IsFalse(t.AddRoad(road));Assert.IsFalse(t.HasAccess);
            road=Plan(t,Town.Gateway,new Point(-336,-100));
            road.SpeedLimit=999;road.Flow=999;road.H[6]=1000;
            Assert.IsTrue(t.AddRoad(road));Assert.AreEqual(0,road.SpeedLimit);Assert.AreEqual(0,road.Flow);
            Assert.Less(road.H[6],50);
            var cash=t.Money;
            var lot=t.Proposal(road,52,1,"R",false,out var error);Assert.IsNull(error);
            lot.Residents=5;Assert.IsFalse(t.Insert(lot));
            lot.Residents=0;lot.P=new Point(float.NaN,0);Assert.IsFalse(t.Insert(lot));
            Assert.AreEqual(cash,t.Money);Assert.IsEmpty(t.Lots);
            Assert.IsFalse(t.Terraform(new Point(230,320),22,float.NaN));
        }
        [Test] public void ClosedRoadInterruptsAccessAndReopeningRestoresIt(){
            var t=New();var r=Connect(t);var b=Build(t,r,120,"wind");
            t.Refresh();Assert.IsTrue(b.Linked);
            r.Flooded=true;t.Graph.RefreshAccess();
            Assert.IsFalse(t.HasAccess);Assert.IsFalse(t.Graph.Connected(r.Id,b.S));
            r.Flooded=false;t.Graph.RefreshAccess();Assert.IsTrue(t.HasAccess);
        }
        [Test] public void ProtectedJunctionsAndInvalidSlotsAreRejected(){
            var t=New();var interchange=t.Graph.Nodes.First(n=>n.Arms>=3);
            t.Graph.SetRule(interchange,JunctionRule.Priority);
            Assert.AreEqual(JunctionRule.Automatic,interchange.Rule);
            var r=Connect(t);var a=Build(t,r,26,"wind");var b=Build(t,r,160,"brunnen");
            Assert.IsTrue(t.Send(a,b,0));
            void Reject()=>Assert.Throws<InvalidDataException>(()=>Town.Restore(t.Snapshot(),t.Catalog));
            float width=a.Width;a.Width=200;Reject();a.Width=width;
            var c=t.Cars.Single();c.S=10000;Reject();c.S=c.Leg.From;
            c.Lane=4;Reject();c.Lane=0;
            t.Refresh();t.EstimateBudget();
            Assert.DoesNotThrow(()=>Town.Restore(t.Snapshot(),t.Catalog));
        }
        [TestCase(0,11)]
        [TestCase(1,63)]
        [TestCase(2,907)]
        [TestCase(3,144)]
        public void SuggestedRoadAndStarterSuppliesAreBuildableOnEveryMap(int map,int seed){
            var t=New(map,seed);
            var r=Plan(t,Town.Gateway,Town.Gateway+new Point(0,248));
            Assert.IsTrue(t.AddRoad(r),t.Status);
            Build(t,r,32,"wind");Build(t,r,75,"brunnen");Build(t,r,130,"sicker");
            Assert.Greater(t.Zone(new Point(-317,-201),"R",false,46),0);
            for(int i=0;i<48;i++)t.Hour(false);
            Assert.Greater(t.People.Count,0);Assert.Greater(t.Money,0);
            Assert.DoesNotThrow(()=>Town.Restore(t.Snapshot(),t.Catalog));
        }
        [Test] public void RejectImpossibleStateBeforeAdoptingTheTown(){
            var t=New();var r=Connect(t);var l=Build(t,r,80,"wind");
            void Reject()=>Assert.Throws<InvalidDataException>(()=>Town.Restore(t.Snapshot(),t.Catalog));
            t.Progression=false;Reject();t.Progression=true;
            t.Roads[0].Outside=false;Reject();t.Roads[0].Outside=true;
            l.Id=r.Id;Reject();l.Id=t.Next-1;
            t.Money=double.NaN;Reject();t.Money=1000;
            Assert.IsTrue(t.TakeCredit(25000));t.Credits[0].Daily=1;Reject();
        }
    }
}
