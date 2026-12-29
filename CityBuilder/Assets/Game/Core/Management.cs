using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Flutwerk
{
    public enum District : byte { None, Port, OldTown, Technology, Garden }
    public enum Policy { Stilts, FreeTransit, Recycling, QuietHours }
    public enum Department { Power, Water, Services, Parks, Transport }
    public sealed class Credit
    {
        public int Principal;
        public double Remaining, Daily;
    }
    public sealed partial class Town
    {
        public const int Block=32,Blocks=2048/Block;
        public readonly byte[] Districts=new byte[Blocks*Blocks];
        public readonly bool[] Policies=new bool[4];
        public readonly int[] Funding={100,100,100,100,100};
        public readonly List<Credit> Credits=new List<Credit>();
        public readonly double[] Taxes=new double[4], Costs=new double[6];
        public double TradeRevenue,ImportCost,TicketRevenue,Administration,Repayment;
        public int DistrictVersion,RoadVersion,Footprints;
        public static readonly string[] DistrictKeys={"","Hafen","Altstadt","Technik","Garten"};
        public static Point BlockCenter(int i)=>new Point(i%Blocks*Block-1024+Block/2,i/Blocks*Block-1024+Block/2);
        public static int BlockAt(Point p)=>Clamp((int)((p.X+1024)/Block),0,Blocks-1)+Blocks*Clamp((int)((p.Z+1024)/Block),0,Blocks-1);
        public District DistrictAt(Point p)=>(District)Districts[BlockAt(p)];
        public bool PaintDistrict(Point p,float radius,District district)
        {
            if(radius<=0||!Enum.IsDefined(typeof(District),district))return false;
            var painted=new List<int>();int nearest=BlockAt(p);
            for(int i=0;i<Districts.Length;i++){
                if(i!=nearest&&(BlockCenter(i)-p).Squared>radius*radius)continue;
                if(Districts[i]==(byte)district)continue;
                Districts[i]=(byte)district;painted.Add(i);QuarterNames.Remove(i);
            }
            if(painted.Count==0)return false;
            ConnectQuarters(painted);
            foreach(var b in Lots){
                b.District=DistrictKeys[(int)DistrictAt(b.P)];
                if(!b.Built&&b.District=="Altstadt")b.Dense=false;
            }
            DistrictVersion++;return true;
        }

        public bool Active(Policy p)=>Policies[(int)p];
        public float Fund(Department d)=>Funding[(int)d]*.01f;
        public static int DepartmentOf(string category)
        {
            switch(category){
                case "energie":return 0;
                case "wasser":return 1;
                case "dienste":return 2;
                case "parks":return 3;
                case "gross":return 5;
                default:return 4;
            }
        }
        public float Fund(Facility f)=>f.Category=="gross"?1:Funding[DepartmentOf(f.Category)]*.01f;
        public bool TakeCredit(int amount)
        {
            if(Sandbox||Credits.Count>=3||(amount!=25000&&amount!=80000&&amount!=250000))return false;
            var total=Round(amount*1.12);
            Credits.Add(new Credit{Principal=amount,Remaining=total,Daily=total/30});
            Money+=amount;Loan+=total;return true;
        }
        public bool Repay(Credit credit)
        {
            if(credit==null||Sandbox||!(credit.Remaining>0&&credit.Remaining<=Money)||!Credits.Remove(credit))return false;
            Money-=credit.Remaining;Loan=Credits.Sum(l=>l.Remaining);return true;
        }

        // Bestandsgrößen (Bargeld, Schulden) werden nur am Stundentakt verändert.
        // Der Haushaltsentwurf lässt sich auch bei pausiertem Spiel neu berechnen.
        public void EstimateBudget()
        {
            Tourism();
            Array.Clear(Taxes,0,Taxes.Length);Array.Clear(Costs,0,Costs.Length);
            foreach(var b in Lots){
                if(!b.Built)continue;
                if(b.Service!=null){
                    Costs[DepartmentOf(b.Service.Category)]+=b.Service.Upkeep*(b.Level==2?1.5:1)*Fund(b.Service);
                    continue;
                }
                int z=ZoneOf(b.Key);
                float rate=b.District=="Garten"?.85f:1;
                if((b.District=="Technik"&&b.Key=="O")||(b.District=="Hafen"&&b.Key=="I"))rate*=1.25f;
                if(b.Key=="C"&&Active(Policy.QuietHours))rate*=.92f;
                if(!b.Linked||b.Fire||b.WaterDepth>.1f||!b.Supply[0])rate*=.3f;
                if(b.Home)rate*=Clamp(.9f+PricePerMetre(b)/23000f,.91f,1.14f);
                double amount=b.Home?b.Residents*2.35:b.Staff*(b.Key=="O"?7.2:b.Key=="I"?5.2:5.6);
                Taxes[z]+=amount*(.75+b.Level*.13)*rate*Tax[z]/9;
            }
            bool port=Services.Exists(f=>f.Key=="hafen"&&Operational(f));
            TradeRevenue=Exports*1.6*(port?2:1);
            ImportCost=Imports*1.3;
            Costs[4]=(Roads.Where(r=>!r.Outside).Sum(r=>r.Length*(r.Half*.006)+r.BridgeLength*.1)+
                Lines.Sum(l=>l.Fleet*(l.Mode==TransitMode.Metro?190:l.Mode==TransitMode.Rail?230:l.Mode==TransitMode.Tram?110:l.Mode==TransitMode.Ferry?85:45)))*Fund(Department.Transport);
            Administration=Sheltered*1.25+People.Count*(.4+3.4*Landscape.Smooth(400,11000,People.Count)+(Active(Policy.Recycling)?.15:0));
            Repayment=Credits.Sum(c=>Min(c.Daily,c.Remaining*24));
            Income=Taxes.Sum()+TradeRevenue+TicketRevenue+VisitorRevenue;
            Expenses=Costs.Sum()+ImportCost+Administration+Repayment;
            Balance=Income-Expenses;
        }
        void Budget()
        {
            // Der Fahrkartenverkauf dieser Stunde fließt vollständig in die Stadtkasse.
            // Die Tagesrate für die Anzeige hat wie die übrigen Positionen die Einheit €/Tag.
            TicketRevenue=Fares*24; Fares=0;
            EstimateBudget();
            if(Sandbox)return;
            Money+=Balance/24;
            foreach(var credit in Credits)credit.Remaining=Max(0,credit.Remaining-credit.Daily/24);
            Credits.RemoveAll(c=>c.Remaining<.00001);
            Loan=Credits.Sum(c=>c.Remaining);
        }
    }
}
