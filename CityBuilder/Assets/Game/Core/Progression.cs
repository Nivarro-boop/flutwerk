using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public enum Measure { Population, Jobs, Parks, Profit, Dikes, Riders, Education, Exports, Surges, Mood, Landmarks, Clean }
    public enum Outcome { Playing, Won, Expired, Insolvent, Continuing }

    public readonly struct Objective
    {
        public readonly Measure Measure;
        public readonly int Goal, Reward;
        public readonly string Name, English;
        public Objective(Measure measure, int goal, int reward=0, string name="", string english="")
        { Measure=measure; Goal=goal; Reward=reward; Name=name; English=english; }
    }

    public sealed class Campaign
    {
        public readonly string Id, Name, English, Description, Summary;
        public readonly int Seed, Map, Funds, Days, StormInterval;
        public readonly Objective[] Goals;
        Campaign(string id,string name,string english,string description,string summary,
                 int seed,int map,int funds,int days,int interval,params Objective[] goals)
        {
            Id=id; Name=name; English=english; Description=description; Summary=summary;
            Seed=seed; Map=map; Funds=funds; Days=days; StormInterval=interval; Goals=goals;
        }
        public static readonly Campaign[] All={
            new Campaign("anfang","Land in Sicht","Land in sight",
                "Gründe eine Siedlung am Westufer und halte die ersten Familien in der Stadt.",
                "Settle the west bank and keep the first families happy.",
                11,0,70000,40,0,new Objective(Measure.Population,600),new Objective(Measure.Mood,60)),
            new Campaign("deich","Hinter dem Deich","Behind the dike",
                "Alle fünf Tage trifft eine Sturmflut die Bucht. Schütze die Wohnviertel mit Deichen und Pumpwerken.",
                "A storm surge hits the bay every five days. Keep homes safe with dikes and pumps.",
                23,3,90000,60,5,new Objective(Measure.Surges,5),new Objective(Measure.Population,1500)),
            new Campaign("inseln","Vier Ufer","Four shores",
                "Verbinde die Inseln. Baue einen Nahverkehr auf, den die Pendler täglich nutzen.",
                "Connect the islands and build a transit system for daily commuters.",
                37,1,120000,70,0,new Objective(Measure.Riders,800),new Objective(Measure.Population,3000)),
            new Campaign("export","Das große Geschäft","Trading places",
                "Bringe Waren auf den Weltmarkt und halte die Luft in den Wohnvierteln sauber.",
                "Bring goods to the world market and protect residential air quality.",
                52,0,100000,80,0,new Objective(Measure.Exports,1500),new Objective(Measure.Clean,80)),
            new Campaign("mond","Stadt des Mondes","City of the moon",
                "Forme die Skyline einer Metropole und errichte drei Wahrzeichen im Delta.",
                "Shape the skyline of a metropolis with three landmarks in the delta.",
                68,0,150000,200,0,new Objective(Measure.Population,25000),new Objective(Measure.Landmarks,3))
        };
        public Town Create(Dictionary<string,Facility> catalog,string name)
        {
            var city=new Town(catalog,Seed,Map){Name=name,CampaignId=Id,Progression=true,Money=Funds};
            city.Start(false,false);
            return city;
        }
    }

    public sealed partial class Town
    {
        public static readonly (string de,string en,int residents,int reward)[] Stages={
            ("Lagerplatz","Outpost",0,0),("Uferdorf","Village",120,6000),
            ("Marktflecken","Market town",450,12000),("Kleinstadt","Town",1100,20000),
            ("Hafenstadt","Harbour town",2400,32000),("Kreisstadt","County seat",4500,50000),
            ("Großstadt","City",8000,80000),("Deltastadt","Delta city",14000,120000),
            ("Metropole","Metropolis",24000,180000),("Gezeitenmetropole","Tidal metropolis",40000,300000)
        };
        public static readonly (string de,string en,int pop,int reward)[] Milestones={
            ("Erste Siedler","First settlers",250,3000),("Aufschwung","Upswing",750,8000),
            ("Wachstum","Growth",1500,15000),("Aufstrebende Stadt","Rising town",3000,30000),
            ("Stolz der Region","Pride of the region",6000,55000),("Metropolenluft","Metropolis air",10000,100000),
            ("Glanzlichter","High points",18000,160000),("Tidenmetropole","Tidal metropolis",30000,260000),
            ("Legende des Deltas","Delta legend",50000,500000)
        };
        public static readonly Objective[] Contracts={
            new Objective(Measure.Population,40,3000,"Die ersten Lichter","First lights"),
            new Objective(Measure.Jobs,60,4000,"Arbeit für alle","Work for all"),
            new Objective(Measure.Parks,3,3500,"Grüne Flecken","Green spaces"),
            new Objective(Measure.Profit,500,6000,"Schwarze Zahlen","In the black"),
            new Objective(Measure.Dikes,400,9000,"Trockene Füße","Dry feet"),
            new Objective(Measure.Riders,150,12000,"Umsteigen, bitte","All aboard"),
            new Objective(Measure.Education,45,16000,"Kluge Köpfe","Bright minds"),
            new Objective(Measure.Exports,250,18000,"Volle Container","Full containers"),
            new Objective(Measure.Surges,2,20000,"Sturmerprobt","Weathered the storm"),
            new Objective(Measure.Mood,75,25000,"Gute Stimmung","Good spirits"),
            new Objective(Measure.Landmarks,1,50000,"Weithin sichtbar","On the horizon"),
            new Objective(Measure.Landmarks,5,300000,"Fünf auf einen Streich","Five of a kind")
        };
        static readonly int[] streetUnlock={0,0,2,3,1,0,4,0};
        public bool Progression;
        public string CampaignId="";
        public Campaign Mission=>Campaign.All.FirstOrDefault(c=>c.Id==CampaignId);
        public Outcome Result;
        public int Completed, Surges, DebtDays, DailyExports, ExportsToday;
        public int MilestonesDone;
        public readonly List<int> CashHistory=new List<int>(), MoodHistory=new List<int>();
        public readonly Queue<(string de,string en)> Announcements=new Queue<(string,string)>();
        public int Day=>Hours/24+1;
        public bool Unlocked(int stage)=>!Progression||Sandbox||Milestone>=stage;
        public static int StageFor(Street type)=>streetUnlock[(int)type];
        public static int StageFor(string zone,bool dense)=>dense?(zone=="O"?5:zone=="I"?4:3):zone=="O"?3:0;
        public bool Finished(int i)=>(Completed&(1<<i))!=0;
        public IEnumerable<int> ActiveContracts()
        {
            int open=0;
            for(int i=0;i<Contracts.Length&&open<3;i++)if(!Finished(i)){open++;yield return i;}
        }

        public int MeasureValue(Measure key)
        {
            switch(key){
                case Measure.Population:return People.Count;
                case Measure.Jobs:return Employed;
                case Measure.Mood:return People.Count>=100?(int)Floor(Happiness):0;
                case Measure.Profit:return (int)Floor(Balance);
                case Measure.Dikes:return (int)Roads.Where(r=>r.Type==Street.Deich).Sum(r=>r.Length);
                case Measure.Riders:return LastRiders;
                case Measure.Education:return People.Count==0?0:(int)(People.Average(a=>(double)a.Education)*50);
                case Measure.Exports:return DailyExports;
                case Measure.Surges:return Surges;
                case Measure.Parks:return Services.Count(f=>f.Linked&&f.Service.Category=="parks");
                case Measure.Landmarks:return Services.Count(f=>f.Linked&&f.Service.Category=="gross");
                case Measure.Clean:return Homes.Count<20?0:100*Homes.Count(b=>b.Pollution<3)/Homes.Count;
                default:throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        void Announce(string de,string en)
        {
            while(Announcements.Count>=8)Announcements.Dequeue();
            Announcements.Enqueue((de,en)); Status=de;
        }
        void RecordDay()
        {
            void Sample(List<int> history,int value){history.Add(value);if(history.Count>90)history.RemoveAt(0);}
            Sample(PriceHistory,HousingPrice());Sample(NetHistory,(int)Round(Balance));
            Sample(History,People.Count); Sample(CashHistory,(int)Round(Money)); Sample(MoodHistory,(int)Round(Happiness));
            DailyExports=ExportsToday; ExportsToday=0;
            LastRiders=0;
            foreach(var l in Lines){LastRiders+=l.Passengers;l.Yesterday=l.Passengers;l.Passengers=0;}
            DebtDays=Money<0&&!Sandbox?DebtDays+1:0;
        }
        void EvaluateProgress()
        {
            if(WeatherAt(Hours-1)==3&&Weather!=3&&People.Count>0&&Homes.Any(h=>h.Residents>0&&h.WaterDepth<.1f)){
                Surges++;
                Announce("Sturmflut überstanden","Storm surge survived");
            }
            if(WeatherAt(Hours+6)==3&&WeatherAt(Hours+5)!=3)
                Announce("Sturmflut in sechs Stunden","Storm surge in six hours");
            while(Milestone+1<Stages.Length&&People.Count>=Stages[Milestone+1].residents){
                var stage=Stages[++Milestone];
                Pay(-stage.reward);
                var bonus=Sandbox?"":"  +"+stage.reward.ToString("N0")+" €";
                Announce(stage.de+bonus,stage.en+bonus);
            }
            while(MilestonesDone<Milestones.Length&&People.Count>=Milestones[MilestonesDone].pop){
                var m=Milestones[MilestonesDone++];
                Pay(-m.reward);
                Announce($"Meilenstein erreicht: {m.de} (+{m.reward:N0} €)",$"Milestone reached: {m.en} (+{m.reward:N0} €)");
            }
            if(!Sandbox)foreach(int i in ActiveContracts().ToArray()){
                var task=Contracts[i];if(MeasureValue(task.Measure)<task.Goal)continue;
                Completed|=1<<i; Pay(-task.Reward);
                var bonus="  +"+task.Reward.ToString("N0")+" €";
                Announce(task.Name+bonus,task.English+bonus);
            }
            if(Result!=Outcome.Playing||Sandbox)return;
            var mission=Mission;
            if(DebtDays>=15)Result=Outcome.Insolvent;
            else if(mission!=null){
                if(mission.Goals.All(g=>MeasureValue(g.Measure)>=g.Goal))Result=Outcome.Won;
                else if(Hours>=mission.Days*24+10)Result=Outcome.Expired;
            }
        }
    }
}
