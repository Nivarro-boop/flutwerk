using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flutwerk.Tests
{
    public sealed class StreetTests
    {
        static Town Demo(){
            var t=new Town(Facility.Read(Resources.Load<TextAsset>("Services").text));
            t.Start(true,false);t.Money=1e9;return t;
        }

        // Nach einem Bauschritt entstehen nur die geänderten Stücke neu. Das Ergebnis muss trotzdem
        // genau so aussehen wie ein kompletter Aufbau, sonst bleiben alte Straßenteile stehen.
        [Test] public void ReusedRoadPiecesMatchAFullBuild(){
            var t=Demo();Viaduct last=null;int built=0,most=0;
            void Compare(string step){
                var quick=new Viaduct();quick.Build(t,last);last=quick;
                var full=new Viaduct();full.Build(t);
                Assert.AreEqual(full.Checksum(),quick.Checksum(),step);
            }
            Compare("Anfang");Assert.AreEqual(last.Pieces,last.Fresh);
            Compare("ohne Änderung");Assert.Zero(last.Fresh);
            var before=t.Snapshot();var fields=last.FieldSums();
            // Von vorhandenen Straßen seitlich abzweigen
            foreach(var road in t.Roads.Where(r=>!r.Outside).ToList())for(float s=25;s<road.Length-25&&built<4;s+=17)for(int side=-1;side<=1;side+=2){
                var a=road.At(s,out _,out var dir);var b=a+dir.Left*(side*48);
                var plan=t.Plan(a,Point.Mix(a,b,.5f),b,Street.Strasse);
                if(plan.Error!=null||!t.AddRoad(plan))continue;
                Compare("Abzweig "+ ++built);most=Mathf.Max(most,last.Fresh);
                if(built==1){
                    var now=last.FieldSums();int changed=Enumerable.Range(0,Viaduct.Fields).Count(i=>now[i]!=fields[i]);
                    Assert.Greater(changed,0);Assert.LessOrEqual(changed,4,"Ein kurzer Abzweig darf nicht die ganze Karte neu hochladen");
                }
                break;
            }
            Assert.AreEqual(4,built);Assert.Less(most,40,"Zu viele Stücke für eine kurze Straße");
            var wide=t.Roads.First(r=>!r.Outside&&r.Type==Street.Strasse&&t.PlanUpgrade(r,Street.Einbahn,out _)?.Error==null);
            Assert.IsTrue(t.Upgrade(wide,Street.Einbahn),t.Status);Compare("Umbau");
            foreach(var rule in new[]{JunctionRule.Roundabout,JunctionRule.Automatic}){
                foreach(var node in t.Graph.Nodes.Where(n=>n.Arms>=3).ToList())t.SetRule(node,rule);
                Compare(rule.ToString());
            }
            var hill=t.Roads.First(r=>!r.Outside&&r.Last>30);
            t.Land.Sculpt(new Brush{At=hill.At(hill.Length*.5f,out _,out var along)+along.Left*(hill.Half+6),Radius=30,Height=3});
            Compare("Gelände neben der Straße");Assert.Greater(last.Fresh,0);
            t=Town.Restore(before,t.Catalog);Compare("Rückgängig");
        }

        // Zwei Autos hielten auf der Kreuzung jeweils das andere für den Vordermann und standen sich gegenseitig fest.
        [TestCase(JunctionRule.Automatic)] [TestCase(JunctionRule.Roundabout)]
        public void NobodyIsTrappedOnAJunction(JunctionRule rule){
            var t=Demo();var nodes=t.Graph.Nodes.Where(n=>n.Arms>=3).ToList();
            foreach(var n in nodes)t.SetRule(n,rule);
            for(int hour=0;hour<7;hour++)t.Hour(false); // Feierabendverkehr, vorher ist zu wenig los
            for(int hour=0;hour<4;hour++){
                t.HourFraction=0;t.Hour(true);
                for(int i=0;i<200;i++){
                    t.HourFraction=(i+1)/200f;t.Move(.1f);if(i%20!=0)continue;
                    foreach(var car in t.Cars)if(car.Kind!=6&&car.Wait>25&&nodes.Any(n=>(n.P-car.P).Length<n.Radius*.8f))
                        Assert.Fail($"Auto {car.Id} steht seit {car.Wait:0} s mitten auf der Kreuzung bei {car.P.X:0}/{car.P.Z:0}");
                }
            }
            Assert.Greater(t.Arrivals,100);
        }
    }
}
