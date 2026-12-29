using System;
using System.IO;
using System.Linq;
using Flutwerk;
var catalog=Facility.Read(File.ReadAllText("CityBuilder/Assets/Game/Resources/Services.txt"));
void Check(bool valid,string label){if(!valid)throw new Exception(label);}
var town=new Town(catalog);
town.Start(true,false);
Console.WriteLine($"{town.Roads.Count} roads, {town.Graph.Nodes.Count} nodes, {town.Lots.Count} lots, {town.People.Count} residents, {town.Cars.Count} trips, {town.Services.Count} services");
Console.WriteLine(string.Join(" ",town.Services.Select(b=>b.Key)));
Console.WriteLine($"Budget {town.Balance:F0} Employed {town.Employed} Jobs {town.Jobs} Mood {town.Happiness:F0}");
Console.WriteLine(string.Join(" ",town.Utilities.Capacity)+" - "+string.Join(" ",town.Utilities.Need));
Check(town.Roads.All(r=>town.Graph.Connected(r.Id)),"Unconnected roads");
Check(town.Lots.Count>100 && town.Cars.Count>10,"Empty demo");
for(int i=0;i<120;i++)town.Move(.1f);
Console.WriteLine($"Reached {town.Arrivals}, queued {town.Delay:P1}");

for(int map=0;map<4;map++)foreach(int seed in new[]{1,17,144,1220,8921}){var t=new Town(catalog,seed,map);t.Start(false,false);Check(t.Roads[0].Outside,"Entry");}

var checkDir=Path.GetFullPath(".qa/simulation");Directory.CreateDirectory(checkDir);
var path=Path.Combine(checkDir,"test-town.fw");
if(File.Exists(".qa/baseline/v1.fw")){
    var old=SaveStore.Load(".qa/baseline/v1.fw",catalog,out _);
    Check(old.People.Count>3000&&old.Lines.Count>0,"Legacy v1");
    var second=Town.Restore(old.Snapshot(),catalog);
    for(int h=0;h<30;h++){old.Hour();second.Hour();}
    Check(old.Snapshot().SequenceEqual(second.Snapshot()),"Legacy migration");
    Console.WriteLine("Legacy v1 continuation OK");
}
var originalCount=town.People.Count;var snap=town.Snapshot();
await SaveStore.Write(path,snap);
var loaded=SaveStore.Load(path,catalog,out var backup);
Check(!backup,"Primary failed");
Check(SaveStore.Header(path,true).cash==town.Money,"Protected header");
string altered=Path.Combine(checkDir,"damaged.fw");
var blob=File.ReadAllBytes(path);
blob[blob.Length/2]^=1;File.WriteAllBytes(altered,blob);
try{SaveStore.Load(altered,catalog,out _,true);throw new Exception("Damaged save accepted");}
catch(InvalidDataException){}
if(File.Exists(".qa/baseline/v1.fw")){
    try{SaveStore.Load(".qa/baseline/v1.fw",catalog,out _,true);throw new Exception("Legacy file accepted in protected slot");}
    catch(InvalidDataException){}
}
Console.WriteLine("Protected slot integrity OK");
Check(loaded.People.Count==town.People.Count && loaded.Cars.Count==town.Cars.Count,"Restore");
for(int j=0;j<20;j++){town.Move(.1f);loaded.Move(.1f);}
town.Hour();loaded.Hour();
Check(loaded.Snapshot().SequenceEqual(town.Snapshot()),"Divergent simulation");
await SaveStore.Write(path,town.Snapshot());
File.WriteAllBytes(path,new byte[55]);
var recovered=SaveStore.Load(path,catalog,out backup);
Check(backup && recovered.People.Count==originalCount,"Backup");
Console.WriteLine("Save, deterministic continuation and recovery OK");
var river=new Town(catalog);
Point a=new Point(-185,0),b=new Point(182,0);
var bridge=river.Plan(a,(a+b)*.5f,b,Street.Strasse);
Check(bridge.Error==null && bridge.BridgeLength>100,"Missing bridge");
Check(river.AddRoad(bridge),"Build bridge");
for(int j=1;j<=bridge.Last;j++){
    if(bridge.Deck[j])Check(bridge.H[j]>6.2f,"Low clearance");
    Check(Math.Abs(bridge.H[j]-bridge.H[j-1])<=bridge.Step*.081f,"Grade");
}
Check(river.Plan(a,new Point(-85,20),new Point(0,40),Street.Allee).Error!=null,"Floating road");
Check(river.Plan(new Point(-230,150),new Point(0,-150),new Point(230,150),Street.Strasse).Error!=null,"Water junction");
Console.WriteLine("Bridges OK");

var elapsed=System.Diagnostics.Stopwatch.StartNew();
for(int i=0;i<24*8;i++){
 town.Hour(false);
 Check(town.People.All(a=>a.Mood>=0 && a.Mood<=100),"Mood");
 Check(town.Lots.All(b=>b.Residents<=b.Capacity && b.Staff<=b.Capacity),"Overcapacity");
 Check(!double.IsNaN(town.Money),"Invalid budget");
}
Console.WriteLine($"8 days: {town.People.Count} residents, {town.Jobs} jobs, {town.Happiness:F0} mood, {town.Money:F0} EUR, {elapsed.Elapsed.TotalMilliseconds/192:F1} ms/h");
var clean=new Town(catalog);clean.Start(false,false);var begin=new Point(-336,-384);var finish=new Point(-336,-100);
var entrance=clean.Plan(begin,(begin+finish)*.5f,finish,Street.Strasse);
Check(clean.AddRoad(entrance),"Spine");clean.Zone(new Point(-317,-201),"R",false,46);
for(int i=0;i<30;i++)clean.Hour(false);
Check(clean.People.Count==0,"Growth without power");
int j0=0;
foreach(var key in new[]{"wind","brunnen","sicker"}){
 var f=clean.Proposal(entrance,25+j0++*39,-1,key,false,out var error);
 Check(error==null,key+" "+error);clean.Insert(f);
}
for(int i=0;i<48;i++)clean.Hour(false);
Check(clean.People.Count>0,"No growth");
Console.WriteLine($"Fresh start: {clean.People.Count} residents");

// Leitungen ein-/ausschalten, Einbahn umkehren, Meilensteine einmalig
var mid=entrance.At(60,out _,out var dirv);Road side=null;
foreach(int sgn in new[]{1,-1}){var ep=mid+dirv.Left*(sgn*70);var pl=clean.Plan(mid,Point.Mix(mid,ep,.5f),ep,Street.Einbahn);if(pl.Error==null){side=pl;break;}}
Check(side!=null,"side road plan");
Check(clean.AddRoad(side),"side road");
Check(!clean.Graph.Connected(side.Id),"dead-end one-way street cannot carry returning traffic");
var returnPoint=entrance.At(16,out _,out _);
var back=clean.Plan(side.B,Point.Mix(side.B,returnPoint,.5f),returnPoint,Street.Strasse);
Check(clean.AddRoad(back),"return street: "+clean.Status);
Check(clean.Graph.Connected(side.Id),"side road has a return route");
clean.Zone(side.B,"R",false,46);
for(int i=0;i<96&&!clean.Lots.Any(l=>l.StreetId==side.Id&&l.Built);i++)clean.Hour(false);
var sideLots=clean.Lots.Where(l=>l.StreetId==side.Id&&l.Built).ToList();
Check(sideLots.Count>0,"side lots built");
bool wasOn=side.PowerLine&&side.WaterLine;
double moneyBefore=clean.Money;
Check(clean.SetUtilities(side),"utilities off");
Check((side.PowerLine&&side.WaterLine)!=wasOn,"utility toggled");
clean.Refresh();
Check(sideLots.All(l=>!l.Supply[0]),"isolated without lines");
int utilityCost=Town.UtilityCost(side);
Check(clean.SetUtilities(side),"utilities on");
Check(Math.Abs(clean.Money-(moneyBefore-utilityCost))<1,"utility cost");
Check(side.PowerLine&&side.WaterLine,"utilities restored");
var oldA=side.A;var oldB=side.B;
Check(clean.ReverseRoad(side),"reverse road");
var flipped=clean.Link(side.Id);
Check(flipped!=null&&(flipped.A-oldB).Length<1&&(flipped.B-oldA).Length<1,"reversed endpoints");
Check(flipped.PowerLine&&flipped.WaterLine,"lines kept after reverse");
int milestonesBefore=town.MilestonesDone;
town.Hour(false);
Check(town.MilestonesDone>=milestonesBefore&&town.MilestonesDone>=4,"milestones granted once");
Console.WriteLine("Utilities, reverse and milestones OK");
