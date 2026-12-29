using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flutwerk.Tests
{
    public sealed class SimulationTests
    {
        Town New(int seed=11,int map=0)=>new Town(Facility.Read(Resources.Load<TextAsset>("Services").text),seed,map);
        Road Line(Town t,float ax,float az,float bx,float bz,Street type=Street.Strasse){
            Point a=new Point(ax,az),b=new Point(bx,bz);return t.Plan(a,(a+b)*.5f,b,type);
        }
        [TestCase(0,11)]
        [TestCase(1,63)]
        [TestCase(2,907)]
        public void EntryRoadIsDry(int map,int seed){
            var t=New(seed,map);t.Start(false,false);
            var road=t.Roads.Single(r=>r.Region==RegionalRoad.Feeder);
            Assert.AreEqual(2,t.Roads.Count(r=>r.Region==RegionalRoad.Main));
            Assert.AreEqual(4,t.Roads.Count(r=>r.Region==RegionalRoad.Slip));
            Assert.IsTrue(road.Outside);
            Assert.AreEqual(0,road.BridgeLength);
            Assert.Greater(road.Ground.Min(),1.15f);
        }
        [Test] public void BridgeKeepsClearanceAndGrade(){
            var t=New();var r=Line(t,-197,0,197,0);
            Assert.IsNull(r.Error);Assert.Greater(r.BridgeLength,105);
            Assert.Greater(r.Cost,r.Length*14);
            for(int i=1;i<=r.Last;i++){
                Assert.LessOrEqual(Math.Abs(r.H[i]-r.H[i-1]),.081f*r.Step);
                if(r.Deck[i])Assert.Greater(r.H[i],6.1f);
            }
            Assert.IsTrue(t.AddRoad(r));double funds=t.Money;
            Assert.IsFalse(t.AddRoad(Line(t,-155,180,0,15)));Assert.AreEqual(funds,t.Money);
        }
        [Test] public void NoLotAccessOnSpans(){
            var t=New();var r=Line(t,-195,0,195,0);
            t.AddRoad(r);t.Proposal(r,r.Length*.5f,1,"R",false,out string error);
            Assert.IsNotNull(error);
        }
        [Test] public void RoutesRespectOneWayAndDemolition(){
            var t=New();var a=Line(t,-360,0,-260,0,Street.Einbahn);
            var b=Line(t,-260,-90,-260,90);
            Assert.IsTrue(t.AddRoad(a));Assert.IsTrue(t.AddRoad(b));
            Assert.IsNotNull(t.Graph.Route(a,15,b,135));
            Assert.IsNull(t.Graph.Route(b,135,a,15));
            Assert.IsNotNull(t.Graph.Route(b,135,a,15,true));
            Assert.IsTrue(t.Remove(new Point(-261,40)));Assert.AreEqual(1,t.Roads.Count);
        }
        [Test] public void NoGrowthWithoutUtilities(){
            var t=New();t.Start(false,false);
            var a=Line(t,-336,-384,-336,-100);Assert.IsTrue(t.AddRoad(a));
            Assert.Greater(t.Zone(new Point(-317,-201),"R",false,46),0);
            for(int i=0;i<60;i++)t.Hour(false);
            Assert.AreEqual(0,t.People.Count);
            foreach(string k in new[]{"wind","brunnen","sicker"}){
                int j=Array.IndexOf(new[]{"wind","brunnen","sicker"},k);
                var b=t.Proposal(a,25+j*39,-1,k,false,out var err);Assert.IsNull(err);t.Insert(b);
            }
            for(int i=0;i<48;i++)t.Hour(false);
            Assert.Greater(t.People.Count,0);
        }
        // Spielstände auf dem Mac: ohne Windows-Schutz, aber mit Prüfsumme
        [Test] public void MacSaveKeepsDataAndRejectsChanges(){
            var run=typeof(Town).Assembly.GetType("Flutwerk.ProfileProtection").GetMethod("Checked",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            byte[] Call(byte[] bytes,bool write)=>(byte[])run.Invoke(null,new object[]{bytes,write});
            var data=new byte[]{31,139,8,0,7,42};var packed=Call(data,true);
            CollectionAssert.AreEqual(data,Call(packed,false));
            packed[packed.Length-1]^=1;
            Assert.IsInstanceOf<System.IO.InvalidDataException>(Assert.Throws<System.Reflection.TargetInvocationException>(()=>Call(packed,false)).InnerException);
        }
        [Test] public void SaveAndContinue(){
            var t=New();t.Start(true,false);
            var copy=Town.Restore(t.Snapshot(),t.Catalog);
            for(int i=0;i<10;i++){copy.Move(.1f);t.Move(.1f);}
            t.Hour();copy.Hour();
            CollectionAssert.AreEqual(t.Snapshot(),copy.Snapshot());
        }
        [Test] public void TerrainIsReproducible(){
            var t=New();var p=new Point(280,160);var before=t.Land.Height(p);
            Assert.IsTrue(t.Terraform(p,52,4));
            var copy=Town.Restore(t.Snapshot(),t.Catalog);Assert.AreEqual(before+4,copy.Land.Height(p),.001);
        }
    }
}
