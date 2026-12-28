using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Flutwerk.Tests
{
    public sealed class PortTests
    {
        Dictionary<string,Facility> Catalog()=>Facility.Read(Resources.Load<TextAsset>("Services").text);
        Town Empty(bool sandbox=true){var t=new Town(Catalog());t.Start(false,sandbox);return t;}
        Town Demo(){var t=new Town(Catalog());t.Start(true,false);return t;}
        Road Add(Town t,int x,int z,int x2,int z2,Street type=Street.Strasse){
            var a=new Point(x,z);var b=new Point(x2,z2);var r=t.Plan(a,(a+b)*.5f,b,type);
            Assert.IsTrue(t.AddRoad(r),r.Error);return r;
        }
        Lot Place(Town t,Road r,float s,int side,string key){
            var l=t.Proposal(r,s,side,key,false,out var error);Assert.IsNull(error,key+" "+s);t.Insert(l);return l;
        }
        [Test] public void FloodStopsAtClosedDikeAndReturnsThroughGap(){
            var t=new Town(Catalog()){Sandbox=true};
            // Das künstliche Vorland hat Zugang zum Kartenrand, die Mitte ist kein See.
            Array.Fill(t.Land.Grid,1.8f);t.TerrainVersion++;
            var p=new Point(4,4);
            t.Flood.Update(t,3.8f);Assert.IsTrue(t.Flood.Wet(p));
            Add(t,-100,-100,100,-100,Street.Deich);Add(t,100,-100,100,100,Street.Deich);
            Add(t,100,100,-100,100,Street.Deich);Add(t,-100,100,-100,-100,Street.Deich);
            t.Flood.Update(t,3.8f);
            Assert.IsFalse(t.Flood.Wet(p));Assert.IsTrue(t.Flood.Wet(new Point(120,4)));
            t.Flood.Update(t,4.6f);Assert.IsTrue(t.Flood.Wet(p),"Crest overtopped");
            Assert.IsTrue(t.Remove(new Point(100,0)));
            t.Flood.Update(t,3.8f);Assert.IsTrue(t.Flood.Wet(p));
        }
        [Test] public void IndependentNetworksCannotBorrowWaterOrPower(){
            var t=Empty();var r=Add(t,-336,-384,-336,-120);var loose=Add(t,290,40,290,240);
            Place(t,loose,60,-1,"wind");Place(t,r,80,-1,"brunnen");t.Refresh();
            Assert.AreEqual(0,t.Utilities.Capacity[0]);Assert.AreEqual(0,t.Utilities.Capacity[1]);
            Assert.IsTrue(t.Diagnose().Exists(a=>a.Key=="power"));
            Place(t,r,30,1,"wind");t.Refresh();
            Assert.Greater(t.Utilities.Capacity[1],0,"No delayed power");
            t.Funding[1]=50;t.Refresh();Assert.AreEqual(180,t.Utilities.Capacity[1],.01);
            t.Remove(t.Lots.Single(b=>b.Key=="wind"&&b.StreetId==r.Id).P);t.Refresh();
            Assert.AreEqual(0,t.Utilities.Capacity[1]);
        }
        [Test] public void PaintingAQuarterAlsoAppliesToFutureHouses(){
            var t=Empty();var r=Add(t,-336,-384,-336,-50);
            var p=new Point(-318,-240);
            Assert.IsTrue(t.PaintDistrict(p,80,District.OldTown));
            t.Proposal(r,144,-1,"R",true,out var err);Assert.IsNotNull(err);
            Assert.Greater(t.Zone(p,"R",false,32),0);Assert.IsTrue(t.Lots.All(b=>b.District=="Altstadt"));
            int count=t.Lots.Count;t.Zone(p,"I",false,32);Assert.AreEqual(count,t.Lots.Count);
            Assert.IsTrue(t.Lots.All(b=>b.Key=="I"));t.Zone(p,"",false,32);Assert.IsEmpty(t.Lots);
            var copy=Town.Restore(t.Snapshot(),t.Catalog);Assert.AreEqual(District.OldTown,copy.DistrictAt(p));
        }
        [Test] public void NoTrafficWipeWhenBuildingAndNoMissedSignalOnSameStreet(){
            var t=Empty();var r=Add(t,-336,-384,-336,-50);
            var a=Place(t,r,32,1,"wind");var b=Place(t,r,284,-1,"wind");
            Assert.IsTrue(t.Send(a,b,0));t.Move(2);var car=t.Cars.Single();float s=car.S;
            Add(t,-410,-204,-240,-204);Assert.AreSame(car,t.Cars.Single());Assert.AreEqual(s,car.S,.01);
            Assert.AreEqual(2,car.Path.Count);var intersection=car.Leg.End;Assert.IsTrue(intersection.Signals);
            t.Graph.SetRule(intersection,JunctionRule.Priority);Assert.IsFalse(intersection.Signals);
            var copy=Town.Restore(t.Snapshot(),t.Catalog);
            Assert.AreEqual(JunctionRule.Priority,copy.Cars.Single().Leg.End.Rule);
            copy.Move(60);Assert.AreEqual(1,copy.Arrivals);
        }
        [Test] public void BrokenRouteDoesNotKeepCollectingFares(){
            var t=Empty();var a=Add(t,-336,-384,-336,-200);var c=Add(t,-336,-40,-336,160);
            var bridge=Add(t,-336,-200,-336,-40);
            var start=Place(t,a,44,1,"wind");var end=Place(t,c,80,-1,"wind");
            Assert.IsTrue(t.CreateLine(start.Id,end.Id),t.Status);
            var line=t.Lines.Single();Assert.IsTrue(line.Active);
            Assert.IsTrue(t.Remove(bridge.At(60,out _,out _)));t.Refresh();Assert.IsFalse(line.Active);
            Assert.IsFalse(t.CreateLine(end.Id,start.Id));
            Add(t,-336,-200,-336,-40);t.Refresh();Assert.IsTrue(line.Active);
            t.Remove(start.P);Assert.IsEmpty(t.Lines);
        }
        [Test] public void TramStopsAndFaresSurviveSave(){
            var t=Empty();var r=Add(t,-336,-384,-336,-60,Street.Allee);
            int[] stops={Place(t,r,43,1,"wind").Id,Place(t,r,150,1,"wind").Id,Place(t,r,264,-1,"wind").Id};
            Assert.IsTrue(t.CreateLine(TransitMode.Tram,stops));var line=t.Lines.Single();line.Fare=4;line.Fleet=3;line.Passengers=80;
            t.Hours=23;t.Hour();Assert.AreEqual(80,t.LastRiders);Assert.AreEqual(0,line.Passengers);
            var restored=Town.Restore(t.Snapshot(),t.Catalog);var l=restored.Lines.Single();
            Assert.AreEqual(TransitMode.Tram,l.Mode);Assert.AreEqual(4,l.Fare);Assert.AreEqual(3,l.Fleet);
            CollectionAssert.AreEqual(stops,l.Stops);Assert.IsTrue(l.Active);Assert.AreEqual(80,l.Yesterday);
            Assert.IsTrue(restored.Cars.Exists(v=>v.Kind==3));
            t.Remove(t.Plot(stops[1]).P);Assert.IsEmpty(t.Lines);Assert.IsFalse(t.Cars.Exists(v=>v.Line==line.Id));
        }
        [Test] public void FerryFollowsDeepChannel(){
            var t=Empty();
            var west=Add(t,-130,-200,-130,200);var east=Add(t,130,-200,130,200);
            var a=Place(t,west,200,-1,"anleger");var b=Place(t,east,200,1,"anleger");
            Assert.IsTrue(t.CreateLine(TransitMode.Ferry,new[]{a.Id,b.Id}),t.Status);
            var l=t.Lines.Single();Assert.Greater(l.Length,35);Assert.IsTrue(l.Active);
            for(int i=0;i<200;i++){
                var p=l.Sailing(i*.6f,0,out var dir);
                Assert.Less(t.Land.Height(p),-2.5f);Assert.AreEqual(1,dir.Length,.001f);
            }
            Assert.IsFalse(t.CreateLine(TransitMode.Ferry,new[]{a.Id,b.Id}));
        }
        [Test] public void ScenariosSetFundsAndHaveRealEndConditions(){
            foreach(var mission in Campaign.All){
                var t=mission.Create(Catalog(),mission.Name);Assert.AreEqual(mission.Funds,t.Money);
                Assert.AreEqual(mission.Map,t.Land.Map);Assert.IsTrue(t.Progression);
                var a=new Point(-336,-384);var b=new Point(-336,-110);
                Assert.IsNotNull(t.Plan(a,(a+b)*.5f,b,Street.Allee).Error);
                t.Hours=mission.Days*24+9;t.Hour(false);Assert.AreEqual(Outcome.Expired,t.Result);
                var restore=Town.Restore(t.Snapshot(),t.Catalog);Assert.AreEqual(mission.Id,restore.CampaignId);Assert.AreEqual(t.Result,restore.Result);
            }
            var demo=Demo();demo.CampaignId="anfang";demo.Hour(false);Assert.AreEqual(Outcome.Won,demo.Result);
        }
        [Test] public void BudgetDoesNotCreateMoneyOrRepeatRewardsAfterLoading(){
            var t=Demo();t.EstimateBudget();double start=t.Money;
            Assert.IsTrue(t.TakeCredit(25000));Assert.AreEqual(start+25000,t.Money);
            Assert.IsFalse(t.TakeCredit(13));var debt=t.Loan;
            t.Hours=20;t.Hour(false);Assert.Less(t.Loan,debt);
            Assert.IsTrue(t.Finished(0));t.Policies[(int)Policy.Recycling]=true;t.Funding[2]=130;
            t.Refresh();t.EstimateBudget();
            var copy=Town.Restore(t.Snapshot(),t.Catalog);Assert.IsTrue(copy.Finished(0));
            Assert.IsTrue(copy.Active(Policy.Recycling));Assert.AreEqual(130,copy.Funding[2]);
            double old=copy.Money;int done=copy.Completed,stage=copy.Milestone;
            copy.Hour(false);
            if(done==copy.Completed&&stage==copy.Milestone)Assert.AreEqual(old+copy.Balance/24,copy.Money,.0001);
            Assert.IsTrue(copy.Repay(copy.Credits[0]));Assert.AreEqual(0,copy.Loan);
            Assert.AreEqual(copy.Income-copy.Expenses,copy.Balance,.0001);
        }
        [Test] public void PoliciesHaveMeasurableEffects(){
            var t=Demo();
            float waste=t.Utilities.Need[3];t.Policies[(int)Policy.Recycling]=true;t.Refresh();
            Assert.AreEqual(waste*.7f,t.Utilities.Need[3],.1);
            var free=Empty();var r=Add(free,-336,-384,-336,-120);
            Place(free,r,34,-1,"wind");Place(free,r,80,-1,"brunnen");
            var lot=Place(free,r,140,1,"R");var before=lot.Y;
            free.Policies[(int)Policy.Stilts]=true;for(int j=0;j<20;j++)free.Hour(false);
            Assert.IsTrue(lot.Built);Assert.AreEqual(before+1.6f,lot.Y,.001);
        }
    }
}
