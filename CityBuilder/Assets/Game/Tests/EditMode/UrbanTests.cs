using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flutwerk.Tests
{
    public sealed class UrbanTests
    {
        Dictionary<string,Facility> Catalog()=>Facility.Read(Resources.Load<TextAsset>("Services").text);

        [Test] public void WestkaiStartsSuppliedAndSavesItsEconomyAndTransit(){
            var catalog=Catalog();
            var town=Town.Westkai(catalog);
            Assert.IsTrue(town.Sandbox);
            Assert.Greater(town.People.Count,250);
            Assert.IsTrue(town.Utilities.Enough(1)&&town.Utilities.Enough(2));
            Assert.AreEqual(2,town.Lines.Count(l=>l.OnRails&&l.Active));
            Assert.IsTrue(town.Lines.Any(l=>l.Mode==TransitMode.Metro));
            Assert.IsTrue(town.Lines.Any(l=>l.Mode==TransitMode.Rail));
            Assert.Greater(town.Visitors,0);
            Assert.GreaterOrEqual(town.VisitorRevenue,3*town.Visitors);
            Assert.Greater(town.PriceHistory.Count,0);
            Assert.AreEqual(town.NetHistory.Count,town.PriceHistory.Count);
            var saved=town.Snapshot();var other=Town.Restore(saved,catalog);
            CollectionAssert.AreEqual(saved,other.Snapshot());
            for(int j=0;j<4;j++){
                town.Hour();other.Hour();
                town.Move(2);other.Move(2);
            }
            CollectionAssert.AreEqual(town.Snapshot(),other.Snapshot());
        }

        [Test] public void DistrictNamesStayLocalAndCanBeCleared(){
            var catalog=Catalog();
            var t=new Town(catalog);t.Start(false,true);
            var west=new Point(-432,48);var east=new Point(432,48);
            t.PaintDistrict(west,46,District.Garden);t.PaintDistrict(east,46,District.Garden);
            int k=Town.BlockAt(west);
            Assert.IsTrue(t.RenameQuarter(k,"  Lindenhöfe  "));
            Assert.AreEqual("Lindenhöfe",t.QuarterAt(west+new Point(32,0)));
            Assert.AreEqual("",t.QuarterAt(east));
            Assert.IsFalse(t.RenameQuarter(k,"<color>"));
            Assert.IsFalse(t.RenameQuarter(k,new string('X',33)));
            t.PaintDistrict(west+new Point(64,0),12,District.Garden);
            Assert.AreEqual("Lindenhöfe",t.QuarterAt(west+new Point(64,0)));
            var restored=Town.Restore(t.Snapshot(),catalog);
            Assert.AreEqual("Lindenhöfe",restored.QuarterAt(west));
            Assert.IsTrue(restored.RenameQuarter(k,""));
            Assert.AreEqual(0,restored.QuarterNames.Count);
        }

        [Test] public void EvacuationUsesOperationalBedsAndReturnsFamiliesHome(){
            var catalog=Catalog();var town=Town.Westkai(catalog);
            var home=town.Homes.First(q=>q.Residents>0);
            int price=town.PricePerMetre(home);
            var initial=town.People.Select(p=>p.Home).ToArray();
            Assert.Greater(price,0);
            home.Fire=true;town.RefreshRefuges(false);
            Assert.Less(town.PricePerMetre(home),price);
            Assert.AreEqual(home.Residents,home.Evacuated);
            Assert.IsTrue(town.Diagnose().Any(a=>a.Tool=="safety"));
            town.AutoEvacuate=false;town.RefreshRefuges(false);
            Assert.AreEqual(0,town.Sheltered);
            town.OrderEvacuation(true);
            Assert.AreEqual(town.People.Count,town.Sheltered);
            Assert.AreEqual(town.Sheltered,town.Services.Sum(q=>q.Evacuated));
            Assert.AreEqual(town.Sheltered,town.Homes.Sum(h=>h.Evacuated));
            var other=Town.Restore(town.Snapshot(),catalog);
            Assert.IsTrue(other.EvacuationOrdered);
            Assert.IsFalse(other.AutoEvacuate);
            Assert.AreEqual(town.Sheltered,other.Sheltered);
            foreach(var q in town.Services.Where(q=>Town.ShelterBeds(q.Key)>75))q.Fire=true;
            town.RefreshRefuges(false);
            Assert.LessOrEqual(town.Sheltered,75);
            Assert.AreEqual(home.Residents,home.Evacuated);
            town.Hours+=12;town.RefreshRefuges(false);
            Assert.IsFalse(town.EvacuationOrdered);
            Assert.AreEqual(0,town.Sheltered);
            CollectionAssert.AreEqual(initial,town.People.Select(p=>p.Home));
        }

        [Test] public void RailUsesDedicatedStationsAndSmoothlyReversesAtTheTerminus(){
            var town=Town.Westkai(Catalog(),false);
            var line=town.Lines.Single(l=>l.Mode==TransitMode.Rail);
            Assert.IsFalse(town.ValidStop(TransitMode.Metro,town.Plot(line.Start)));
            Assert.IsFalse(town.CreateLine(TransitMode.Rail,line.Stops.AsEnumerable().Reverse()));
            Assert.Greater(town.LinePrice(line.Mode,line.Stops),Town.RouteCost(line.Mode));
            Assert.AreEqual(2,line.Course.Count);
            Assert.AreEqual(0,line.Outbound.Count);
            line.TrainPosition(0,0,out _,out float start,out int direction,out _);
            line.TrainPosition(0,1,out _,out float end,out int reverse,out _);
            Assert.AreEqual(0,start);
            Assert.AreEqual(1,end);
            Assert.AreEqual(-direction,reverse);
            float halfway=line.Length/23f+2+line.Interval;
            line.TrainPosition(halfway-.01f,0,out _,out float before,out int d1,out float s1);
            line.TrainPosition(halfway+.01f,0,out _,out float after,out int d2,out float s2);
            Assert.AreEqual(before,after,.001f);
            Assert.AreEqual(d1*s1,d2*s2,.001f);
            town.DeleteLine(line);Assert.IsTrue(town.CreateLine(TransitMode.Rail,line.Stops));
        }

        [Test] public void SignalTimesSurviveSaveAndChangingRule(){
            var catalog=Catalog();var t=Town.Westkai(catalog);
            var node=t.Graph.Nodes.First(n=>n.Arms>=3&&n.P.Z>-300);
            t.SetRule(node,JunctionRule.Signals);t.Graph.SetTiming(node,23,6);
            float phase=29-Math.Abs(node.P.X+node.P.Z)*.023f;
            Assert.IsTrue(node.Green(new Point(1,0),phase+21));
            Assert.IsFalse(node.Green(new Point(1,0),phase+24));
            Assert.IsTrue(node.Green(new Point(0,1),phase+24));
            var other=Town.Restore(t.Snapshot(),catalog);
            var spot=other.Graph.Nodes.First(n=>(n.P-node.P).Squared<.001f);
            Assert.AreEqual(23,spot.EastGreen);Assert.AreEqual(6,spot.NorthGreen);
            other.SetRule(spot,JunctionRule.Roundabout);
            Assert.IsTrue(spot.Circle);Assert.IsFalse(spot.Signals);
            other.SetRule(spot,JunctionRule.Signals);Assert.AreEqual(23,spot.EastGreen);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OvertakingReservesBothLanesAndChecksTheBlindSpot(bool blocked){
            var t=Town.Westkai(Catalog(),false);
            var road=t.Roads.First(q=>!q.Outside&&q.Type==Street.Allee);
            Vehicle Add(int id,int kind,int lane,int s,int speed){
                var v=new Vehicle{Id=id,Kind=kind,Lane=lane,S=s,Speed=speed,
                    Path=new List<Hop>{new Hop(road,0,road.Length,null)}};
                t.Cars.Add(v);return v;
            }
            var car=Add(501,0,0,90,10);Add(502,1,0,106,5);
            if(blocked)Add(503,0,1,88,11);
            t.Move(.06f);
            Assert.AreEqual(blocked?0:1,car.Lane);
            if(blocked){Assert.AreEqual(0,car.LaneTime);return;}
            float x=car.P.X;
            Assert.Greater(car.LaneTime,1);
            t.Move(.78f);
            Assert.That(Math.Abs(car.P.X-x),Is.InRange(1f,3f));
            t.Move(1.2f);
            Assert.AreEqual(0,car.LaneTime);
            Assert.Greater(Math.Abs(car.P.X-x),3);
            Assert.Greater(car.LaneCooldown,0);
        }
    }
}
