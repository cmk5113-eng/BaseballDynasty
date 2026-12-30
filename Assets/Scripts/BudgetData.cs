using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum BudgetCategory { PlayerPayroll, Recruitment, FrontOffice, Facilities, Marketing, GameOperations, Reserve }
    public sealed class AnnualBudgetPlan
    {
        public int Year;
        public float TotalEok;
        public float[] Allocations = new float[7];
    }
    public sealed class BudgetPayment
    {
        public DateTime Date;
        public BudgetCategory Category;
        public float AmountEok;
        public string Description;
    }
    public sealed class BudgetTransfer
    {
        public DateTime Date;
        public BudgetCategory From, To;
        public float AmountEok;
    }
    // Budget allocations are separate from cash. Monthly expenses, capital and direct payments are disjoint.
    public sealed class BudgetData
    {
        public readonly List<AnnualBudgetPlan> Plans = new();
        public readonly List<BudgetPayment> Payments = new();
        public readonly List<BudgetTransfer> Transfers = new();
        public DateTime TrackingSince;
        public static readonly string[] Labels = { "선수 급여", "영입·스카우팅", "프런트·직원", "시설·유지", "마케팅·홍보", "경기 운영", "예비비" };
        private static readonly float[] Weights = { .34f, .16f, .12f, .20f, .08f, .07f, .03f };
        public static string Label(BudgetCategory category) => Labels[(int)category];
        private static bool Valid(float amount) => !float.IsNaN(amount) && !float.IsInfinity(amount) && amount >= 0f;
        private static float Round(float value) => (float)Math.Round(value, 2, MidpointRounding.AwayFromZero);
        public AnnualBudgetPlan Plan(int year) => Plans.FirstOrDefault(p => p.Year == year);
        public AnnualBudgetPlan Ensure(int year, float total)
        {
            if (!Valid(total)) throw new ArgumentOutOfRangeException(nameof(total));
            total = Round(total);
            var plan = Plan(year);
            if (plan != null && Math.Abs(plan.TotalEok - total) < .001f) return plan;
            float oldTotal = plan?.TotalEok ?? 0f;
            if (plan == null) { plan = new AnnualBudgetPlan { Year = year }; Plans.Add(plan); }
            float remaining = total;
            for (int i = 0; i < Labels.Length; i++)
            {
                float share = oldTotal > 0f ? plan.Allocations[i] / oldTotal : Weights[i];
                float value = i == Labels.Length - 1 ? remaining : Math.Min(remaining, Round(total * share));
                plan.Allocations[i] = Math.Max(0f, value);
                remaining = Round(remaining - value);
            }
            plan.TotalEok = total;
            return plan;
        }
        public void Record(DateTime date, BudgetCategory category, float amount, string description)
        {
            if (!Valid(amount) || amount <= 0f) return;
            if (TrackingSince == default) TrackingSince = date.Date;
            Payments.Add(new BudgetPayment { Date = date.Date, Category = category, AmountEok = amount, Description = description });
        }
        private static void AddReport(float[] totals, MonthlyFinanceReport r)
        {
            totals[0] += r.PlayerPayrollExpenseEok;
            totals[2] += r.FrontOfficeExpenseEok;
            totals[3] += r.FacilityExpenseEok;
            totals[4] += r.MarketingExpenseEok + r.CampaignExpenseEok;
            totals[5] += r.MatchdayExpenseEok + r.TravelExpenseEok + r.VenueServiceExpenseEok;
        }
        private void AddDirect(float[] totals, FinanceData finance, int year, DateTime through)
        {
            foreach (var p in Payments)
                if (p.Date.Year == year && p.Date <= through) totals[(int)p.Category] += p.AmountEok;
            if (finance.Facilities != null)
                totals[3] += finance.Facilities.Projects.Where(p => p.Start.Year == year && p.Start <= through).Sum(p => p.CostEok) + finance.Facilities.Venues.Where(v=>v.Start.Year==year && v.Start<=through).Sum(v=>v.CostEok) + finance.Facilities.StadiumBusiness.CapitalSpent(year,through:through);
            else totals[3] += finance.Reports.Where(r => r.Year == year).Sum(r => r.FacilityCapitalInvestmentEok);
        }
        public float[] Actual(FinanceData finance, int year, DateTime through)
        {
            var totals = new float[Labels.Length];
            foreach (var r in finance.Reports.Where(r => r.Year == year)) AddReport(totals, r);
            if (finance.Business != null && through.Year == year && finance.GetReport(year, through.Month) == null)
            {
                var m = finance.Business.ActualMonth(year, through.Month);
                totals[4] += m.MarketingExpenseEok + m.CampaignExpenseEok;
                totals[5] += m.MatchdayExpenseEok + m.TravelExpenseEok + m.VenueServiceExpenseEok;
            }
            AddDirect(totals, finance, year, through);
            return totals;
        }
        public float[] Forecast(FinanceData finance, RosterData roster, StaffData staff, int year, DateTime through)
        {
            var totals = new float[Labels.Length];
            for (int month = 1; month <= 12; month++)
                AddReport(totals, finance.GetReport(year, month) ?? finance.ForecastReport(year, month, roster, staff));
            AddDirect(totals, finance, year, through);
            return totals;
        }
        public float DirectBefore(int year, DateTime exclusive) =>
            Payments.Where(p => p.Date.Year == year && p.Date < exclusive).Sum(p => p.AmountEok);
        public string Transfer(FinanceData finance, DateTime date, BudgetCategory from, BudgetCategory to, float amount)
        {
            var plan = Plan(date.Year);
            if (plan == null) return "현재 연도 예산이 없습니다.";
            if (!Enum.IsDefined(typeof(BudgetCategory), from) || !Enum.IsDefined(typeof(BudgetCategory), to) || from == to)
                return "서로 다른 부서를 선택하세요.";
            if (!Valid(amount) || amount < .01f || amount > plan.TotalEok) return "유효한 이체 금액을 입력하세요.";
            amount = Round(amount);
            int a = (int)from, b = (int)to;
            float available = plan.Allocations[a] - Actual(finance, date.Year, date)[a];
            if (amount > available + .0001f || amount > plan.Allocations[a] + .0001f)
                return "이미 집행한 금액은 이체할 수 없습니다. 미집행 예산을 확인하세요.";
            plan.Allocations[a] = Round(plan.Allocations[a] - amount);
            plan.Allocations[b] = Round(plan.Allocations[b] + amount);
            Transfers.Add(new BudgetTransfer { Date = date.Date, From = from, To = to, AmountEok = amount });
            return null;
        }
    }
}

