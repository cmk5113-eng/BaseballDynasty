#if UNITY_EDITOR
using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
public static class BaseballDynastyEconomySmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Economy Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        Check(LeagueEconomy.CostIndex(2027) == 1f && LeagueEconomy.SalaryIndex(2027) == 1f, "base indices");
        Check(Math.Abs(LeagueEconomy.CostIndex(2028) - 1.025f) < .0001f, "annual cost");
        Check(LeagueEconomy.SalaryIndex(2037) > LeagueEconomy.CostIndex(2037) &&
              LeagueEconomy.CostIndex(2037) > LeagueEconomy.RevenueIndex(2037), "long term pressure");
        Check(LeagueEconomy.PayrollThreshold(2027) == FinanceData.CompetitiveBalanceThresholdEok &&
              LeagueEconomy.PayrollThreshold(2037) > LeagueEconomy.PayrollThreshold(2027), "payroll reference");
        var f = new FinanceData();
        var a = f.ForecastReport(2027, 4, s.Roster, s.Staff);
        var b = f.ForecastReport(2037, 4, s.Roster, s.Staff);
        Check(Math.Abs(a.PlayerPayrollExpenseEok - b.PlayerPayrollExpenseEok) < .001f, "existing salaries unchanged");
        Check(b.BroadcastingRevenueEok > a.BroadcastingRevenueEok && b.TravelExpenseEok > a.TravelExpenseEok &&
              b.FacilityExpenseEok > a.FacilityExpenseEok, "indexed revenue and costs");
        float cash = f.CashEok;
        Check(f.Reports.Count == 0, "forecast does not settle");
        var start = new DateTime(2037, 4, 1);
        Check(f.SettleBetween(start, start.AddMonths(1), s.Roster, s.Staff) == 1, "settlement");
        Check(Math.Abs(f.CashEok - cash - b.NetIncomeEok) < .001f, "forecast matches settlement");
        Check(f.SettleBetween(start, start.AddMonths(1), s.Roster, s.Staff) == 0, "no double settlement");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(Math.Abs(restored.Finance.GetAnnualPlayerPayroll(restored.Roster) - s.Finance.GetAnnualPlayerPayroll(s.Roster)) < .001f, "save compatibility");
        Debug.Log("Baseball Dynasty v0.46 economy smoke test passed.");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Economy test: " + label); }
}
#endif
