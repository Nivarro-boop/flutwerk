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

for(int map=0;map<3;map++)foreach(int seed in new[]{1,17,144,1220,8921}){var t=new Town(catalog,seed,map);t.Start(false,false);Check(t.Roads[0].Outside,"Entry");}
