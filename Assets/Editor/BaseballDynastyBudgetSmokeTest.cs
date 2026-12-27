#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyBudgetSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Budget Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var date = s.Calendar.CurrentDate;
        s.Board.Ensure(s, date);
        var f = s.Finance; var b = f.Budget; var plan = b.Plan(date.Year);
        Check(Math.Abs(plan.Allocations.Sum() - plan.TotalEok) < .001f, "initial allocation");
        float cash = f.CashEok;
        Check(b.Transfer(f, date, BudgetCategory.Reserve, BudgetCategory.Recruitment, 5f) == null, "transfer");
        Check(f.CashEok == cash && Math.Abs(plan.Allocations.Sum() - plan.TotalEok) < .001f, "cash and total unchanged");
        Check(b.Transfer(f, date, BudgetCategory.Reserve, BudgetCategory.Recruitment, 100f) != null, "oversized transfer rejected");
        Check(f.TrySpend(1f, date, BudgetCategory.Recruitment, "test"), "direct payment");
        Check(Math.Abs(b.Actual(f, date.Year, date)[1] - 1f) < .001f && Math.Abs(f.CashEok - cash + 1f) < .001f, "record exactly once");
        Check(f.TrySpend(float.NaN, date, BudgetCategory.Recruitment, "invalid") == false, "invalid amount rejected");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Finance.Budget.Transfers.Count == 1 && restored.Finance.Budget.Payments.Count == 1, "save round trip");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV7ForTest(s), 7);
        Check(old.Finance.Budget.Plan(date.Year) != null && old.Finance.Budget.Payments.Count == 0, "v7 migration");
        VerifyIncomeStatements();
        Debug.Log("Baseball Dynasty budget and income statement smoke tests passed.");
    }
    private static void VerifyIncomeStatements()
    {
        var f=new FinanceData();
        f.CashEok=123.45f;
        // Insert reports out of order to prove the annual cash snapshot uses the
        // latest settled month, not insertion order or the sum of cash balances.
        f.Reports.Add(new MonthlyFinanceReport { Year=2031,Month=2,TicketRevenueEok=15f,BroadcastingRevenueEok=5f,
            SponsorshipRevenueEok=4f,SponsorFixedRevenueEok=3f,SponsorBonusRevenueEok=1f,MerchandiseRevenueEok=6f,
            PlayerPayrollExpenseEok=8f,FrontOfficeExpenseEok=2f,FacilityExpenseEok=3f,MarketingExpenseEok=1f,
            CampaignExpenseEok=1f,MatchdayExpenseEok=2f,TravelExpenseEok=1f,FacilityCapitalInvestmentEok=40f,
            TotalRevenueEok=30f,TotalExpenseEok=18f,NetIncomeEok=12f,CashAfterEok=210f });
        f.Reports.Add(new MonthlyFinanceReport { Year=2031,Month=1,TicketRevenueEok=10f,BroadcastingRevenueEok=4f,
            SponsorshipRevenueEok=3f,SponsorFixedRevenueEok=2f,SponsorBonusRevenueEok=1f,MerchandiseRevenueEok=3f,
            PlayerPayrollExpenseEok=7f,FrontOfficeExpenseEok=1f,FacilityExpenseEok=1f,MarketingExpenseEok=1f,
            CampaignExpenseEok=1f,MatchdayExpenseEok=1f,TravelExpenseEok=1f,FacilityCapitalInvestmentEok=50f,
            TotalRevenueEok=20f,TotalExpenseEok=13f,NetIncomeEok=7f,CashAfterEok=200f });
        f.Reports.Add(new MonthlyFinanceReport { Year=2030,Month=12,TotalRevenueEok=999f,NetIncomeEok=999f,CashAfterEok=999f });
        var y=f.GetAnnualReport(2031,out int months);
        Check(y!=null&&months==2&&y.Year==2031&&y.Month==0,"settled months only");
        Check(y.TicketRevenueEok==25f&&y.BroadcastingRevenueEok==9f&&y.SponsorshipRevenueEok==7f&&
            y.SponsorFixedRevenueEok==5f&&y.SponsorBonusRevenueEok==2f&&y.MerchandiseRevenueEok==9f,"annual revenue breakdown");
        Check(y.PlayerPayrollExpenseEok==15f&&y.FrontOfficeExpenseEok==3f&&y.FacilityExpenseEok==4f&&
            y.MarketingExpenseEok==2f&&y.CampaignExpenseEok==2f&&y.MatchdayExpenseEok==3f&&y.TravelExpenseEok==2f,"annual expense breakdown");
        Check(y.TotalRevenueEok==50f&&y.TotalExpenseEok==31f&&y.NetIncomeEok==19f&&y.FacilityCapitalInvestmentEok==90f,
            "capital expenditure not double-counted in profit");
        Check(y.CashAfterEok==210f&&f.CashEok==123.45f&&f.Reports.Count==3,"latest cash snapshot and read-only query");
        Check(f.GetAnnualReport(2032,out int missing)==null&&missing==0,"no fabricated data for unclosed years");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Budget test: " + label); }
}
#endif
