using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public readonly struct Advice
    {
        public readonly string Key,Title,English,Action,Help,Tool,Choice;
        public readonly int Count;
        public readonly bool Warning;
        public readonly Point? Place;
        public Advice(string key,string title,string english,string action,string help,string tool,string choice,int count,Point? point,bool warning)
        { Key=key;Title=title;English=english;Action=action;Help=help;Tool=tool;Choice=choice;Count=count;Place=point;Warning=warning; }
    }

    public sealed partial class Town
    {
        // Jeder Hinweis führt entweder zur betroffenen Stelle oder direkt zum passenden Werkzeug.
        public List<Advice> Diagnose()
        {
            var issues=new List<Advice>();
            void Note(string code,string title,string en,string fix,string help,string tool,string key="",int count=0,Point? where=null,bool warning=true){
                issues.Add(new Advice(code,title,en,fix,help,tool,key,count,where,warning));
            }
            void Affected(Func<Lot,bool> test,string code,string title,string en,string fix,string help,string tool,string key=""){
                int count=0;Point? at=null;
                foreach(var b in Lots)if(test(b)){count++;if(!at.HasValue)at=b.P;}
                if(count>0)Note(code,title,en,fix,help,tool,key,count,at);
            }
            if(AtRisk>0||EvacuationOrdered){
                bool shortage=Beds<(EvacuationOrdered?People.Count:AtRisk);
                var home=Homes.FirstOrDefault(b=>b.Fire||b.WaterDepth>.05f);
                Note("safety",shortage?"Schutzplätze fehlen":EvacuationOrdered?"Evakuierung läuft":"Bewohner in Gefahr",
                    shortage?"More shelter beds needed":EvacuationOrdered?"Evacuation in progress":"Residents at risk",
                    Sheltered+" in Sicherheit. Schutz und Evakuierung öffnen.",Sheltered+" sheltered. Manage evacuation.",
                    "safety","",AtRisk,home?.P,shortage||AtRisk>Sheltered);
            }
            Affected(b=>b.Fire,"fire","Brand","Fire","Feuerwache an eine freie Zufahrt bauen.","Place a fire station with road access.","dienste","wache");
            Affected(b=>b.WaterDepth>.12f,"flood","Überflutung","Flooding","Pumpwerk auf trockenem Grund platzieren.","Place a pump on dry land.","wasser","pumpwerk");
            if(Weather!=3&&PeakIn(12)>2.1f)
                Note("surge","Sturmflut erwartet","Surge forecast","Tiefe Lagen mit Deichen schützen.","Protect low ground with dikes.","road","Deich");
            if(!HasAccess){
                if(HasInterchange&&!NeedsEntrance){
                    Note("link","Zufahrt überflutet","Access flooded","Wasserstand und trockene Umleitung prüfen.","Check the tide and a dry detour.","tide");
                    return issues;
                }
                Note("start","Anschluss bauen","Connect a street","Straße am markierten Autobahnzubringer beginnen.","Begin a street at the marked motorway exit.","road","",0,Roads.FirstOrDefault(r=>r.Outside)?.B,false);
                return issues;
            }
            Affected(b=>!b.Linked,"link","Anschluss fehlt","No outside link","Straße mit dem Festland verbinden.","Connect a street to the mainland.","road");
            Affected(b=>b.Linked&&Link(b.StreetId) is Road r&&(!r.PowerLine||!r.WaterLine),
                "grid","Leitungen fehlen","Utilities missing","Markierte Straße anklicken, um Leitungen zu verlegen.","Click the highlighted street to install utilities.","utilities");

            var u=Utilities;
            if(u.Capacity[0]<=u.Need[0]+2)Note("power","Zu wenig Strom","Power shortage","Windrad am Straßennetz bauen.","Build a wind turbine on the grid.","energie","wind");
            if(u.Capacity[1]<=u.Need[1]+2)Note("water","Trinkwasser fehlt","Water shortage","Brunnen an einer Straße bauen.","Place a well on the road network.","wasser","brunnen");
            if(!u.Enough(2)||HasInterchange&&!Sandbox&&u.Capacity[2]<=u.Need[2]+2)Note("sewage","Abwasser klären","Sewage backlog","Klärteich außerhalb der Wohngebiete bauen.","Add a sewage pond away from homes.","wasser","sicker");
            if(!Lots.Exists(b=>b.Home))Note("housing","Wohnraum ausweisen","Zone homes","Neben der Straße ein Wohngebiet malen.","Paint homes along a street.","zone","R",0,null,false);
            if(!u.Enough(3))Note("waste","Müll bleibt liegen","Waste backlog","Eine Deponie bauen oder Müll trennen.","Add a landfill or enable recycling.","wasser","deponie");
            if(Unemployed>Max(10,Employed/8))Note("jobs","Arbeitsplätze fehlen","Jobs needed","Gewerbe oder Industrie ausweisen.","Zone retail or industry.","zone","C",Unemployed);
            if(People.Count>40&&Jobs>Employed*1.6f)Note("labour","Personal gesucht","Workers needed","Wohnraum in der Nähe schaffen.","Build homes near jobs.","zone","R",Jobs-Employed,null,false);
            if(Money<0&&!Sandbox)Note("debt","Stadtkasse im Minus","Overdrawn","Ausgaben anpassen oder Kredit aufnehmen.","Adjust budgets or borrow funds.","money");
            else if(Balance<0&&People.Count>60&&!Sandbox)Note("money","Haushaltsdefizit","Daily deficit","Die größten Kosten im Haushalt prüfen.","Review the biggest expenses.","money");
            if(Delay>.32f&&Cars.Count>35){
                var r=Roads.OrderByDescending(s=>s.Flow).First();
                Note("traffic","Stockender Verkehr","Traffic jam","Netz erweitern oder Buslinie einrichten.","Add an alternate route or bus.","transit","",0,r.At(r.Length*.5f,out _,out _));
            }
            Affected(b=>b.Home&&b.Built&&b.Pollution>35,"dirt","Schlechte Luft","Poor air quality","Industrie und Deponien von Wohngebieten trennen.","Separate housing from industrial areas.","data","4");
            Affected(b=>b.Damage>50,"damage","Schwere Schäden","Severe damage","Gebäude prüfen und die Ursache beheben.","Inspect damage and fix the cause.","inspect");
            if(Lines.Exists(l=>!l.Active))Note("line","Linie unterbrochen","Route interrupted","Halte und Verbindungen prüfen.","Check stops and connections.","transit");
            return issues;
        }
    }
}
