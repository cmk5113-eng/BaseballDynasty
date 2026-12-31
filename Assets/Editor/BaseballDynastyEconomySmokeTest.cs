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
        var roster = new RosterData();
        for (int i = 1; i <= 45; i++)
        {
            var p = new PlayerData { Name = "Domestic " + i, SalaryEok = i, ContractYears = 1 };
            if (i <= 24) roster.FirstTeam.Add(p); else roster.SecondTeam.Add(p);
        }
        roster.SecondTeam[20].AnnualSigningBonusEok = 2f;
        roster.SecondTeam[20].FAAnnualOptionEok = 3f;
        roster.SecondTeam.Add(new PlayerData { SalaryEok = 1000, DraftEntrySeason = 2027, ContractYears = 1 });
        var regular = new PlayerData { IsForeignPlayer = true, SalaryEok = 1000, ContractYears = 1,
            ForeignContractTotalUsd = 900000, ForeignRenewals = 2 };
        var asian = new PlayerData { IsForeignPlayer = true, IsAsianQuota = true, ContractYears = 1,
            ForeignContractTotalUsd = 180000 };
        roster.FirstTeam.Add(regular); roster.SecondTeam.Add(asian);
        var capFinance = new FinanceData();
        Check(Math.Abs(capFinance.GetDomesticCapPayroll(roster, 2027) - 1022f) < .001f, "top 40 across both teams; foreign and rookie excluded");
        Check(Math.Abs(capFinance.GetDomesticCapPayroll(roster, 2027, true) - 1025f) < .001f, "option projection");
        Check(capFinance.GetDomesticCapPayroll(roster, 2028) > 1900f, "rookie becomes eligible next season");
        Check(ForeignPlayerMarket.UsedUsd(roster, 2027, false) == 900000 &&
            ForeignPlayerMarket.LimitUsd(roster, 2027, false) == 4200000, "regular separate cap and renewals");
        Check(ForeignPlayerMarket.UsedUsd(roster, 2027, true) == 180000 &&
            ForeignPlayerMarket.LimitUsd(roster, 2027, true) == 200000, "Asian separate cap");
        Check(Math.Abs(ForeignPlayerMarket.UsdToEok(4000000) - 56f) < .001f, "USD conversion overflow");
        ForeignPlayerMarket.RecordRelease(roster, regular, new DateTime(2027, 7, 1));
        roster.FirstTeam.Remove(regular);
        Check(ForeignPlayerMarket.UsedUsd(roster, 2027, false) == 900000 &&
            ForeignPlayerMarket.UsedUsd(roster, 2028, false) == 0, "release does not erase season commitment");
        var bandFinance = new FinanceData();
        var low = new RosterData { DomesticCapSettledSeason = 2027, DomesticCapSettledEok = 80f };
        var high = new RosterData { DomesticCapSettledSeason = 2027, DomesticCapSettledEok = 110f, FranchiseCapSettledExemptionEok = 10f };
        bandFinance.InitializeDomesticCapBand(2028, new[] { low, high });
        var band = bandFinance.GetDomesticCapBand(2028);
        Check(band.AverageEok == 100f && band.UpperEok == 120f && band.LowerEok == 75f && !band.Estimated,
            "Prior settled gross league mean fixes next year's cap band");
        high.DomesticCapSettledEok = 900f;
        bandFinance.InitializeDomesticCapBand(2028, new[] { low, high });
        Check(bandFinance.GetDomesticCapBand(2028).UpperEok == 120f, "Season band is immutable");
        high.DomesticCapSettledSeason = low.DomesticCapSettledSeason = 2028;
        high.DomesticCapSettledEok = 140f; low.DomesticCapSettledEok = 55f;
        Check(bandFinance.SettleDomesticCapPenalty(high, 2028) == 10f &&
            bandFinance.SettleDomesticCapPenalty(low, 2028) == 2f, "Independent upper/lower first violation fines");
        Check(bandFinance.SettleDomesticCapPenalty(high, 2028) == 0f, "No duplicate fine");
        bandFinance.DomesticCapBands[2029] = DomesticCapBand.FromAverage(2029, 100f);
        high.DomesticCapSettledSeason = low.DomesticCapSettledSeason = 2029;
        Check(bandFinance.SettleDomesticCapPenalty(high, 2029) == 20f &&
            bandFinance.SettleDomesticCapPenalty(low, 2029) == 3f, "Consecutive violation escalates");
        bandFinance.DomesticCapBands[2030] = DomesticCapBand.FromAverage(2030, 100f);
        high.DomesticCapSettledSeason = 2030; high.DomesticCapSettledEok = 100f;
        Check(bandFinance.SettleDomesticCapPenalty(high, 2030) == 0f && high.DomesticCapUpperStreak == 0, "Compliant year resets streak");
        var under = new RosterData { DomesticCapSettledSeason = 2028, DomesticCapSettledEok = 55f };
        var paid = new PlayerData { SalaryEok = 1f, ContractYears = 1 };
        under.FirstTeam.Add(paid);
        var charges = bandFinance.SettleDomesticCapCharges(under, 2028, new DateTime(2028,12,1), 12f);
        Check(Math.Abs(charges.Distribution - 10f) < .001f && Math.Abs(charges.Fine - 2f) < .001f &&
            Math.Abs(paid.CareerPayYears[0].PaidSalaryEok - 10f) < .001f && paid.SalaryEok == 1f, "Floor payout without salary rewrite");
        charges = bandFinance.SettleDomesticCapCharges(under, 2028, new DateTime(2028,12,1), 12f);
        Check(charges.Distribution == 0f && charges.Fine == 0f, "Floor charges are idempotent");
        var crisisCap = new FinanceData();
        crisisCap.DomesticCapBands[2125] = DomesticCapBand.FromAverage(2125, 400f);
        var crisisRosters = new RosterData[10];
        for (int i = 0; i < crisisRosters.Length; i++)
            crisisRosters[i] = new RosterData { DomesticCapSettledSeason = 2125, DomesticCapSettledEok = i < 6 ? 0f : 400f };
        crisisCap.InitializeDomesticCapBand(2126, crisisRosters);
        Check(crisisCap.GetDomesticCapBand(2126).AverageEok >= 380f && crisisCap.GetDomesticCapBand(2126).UpperEok >= 456f,
            "Collapsed rosters cannot cause a cap cliff");
        var s = new GameSession();
        Check(LeagueEconomy.CostIndex(2027) == 1f && LeagueEconomy.SalaryIndex(2027) == 1f, "base indices");
        Check(Math.Abs(LeagueEconomy.CostIndex(2028) - 1.025f) < .0001f, "annual cost");
        Check(Math.Abs(LeagueEconomy.SalaryIndex(2037) - LeagueEconomy.RevenueIndex(2037)) < .0001f &&
            LeagueEconomy.MinimumDomesticSalary(2126) > LeagueEconomy.MinimumDomesticSalary(2027),
            "matched indices and indexed new-contract minimum");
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
        var sample = s.Roster.FirstTeam[0];
        sample.AnnualSigningBonusEok = 1.25f;
        s.Roster.ForeignReleasedSeason = 2027;
        s.Roster.ForeignReleasedRegularUsd = 200000;
        s.Roster.DomesticCapUpperStreak = 2;
        var current = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(current.Finance.GetDomesticCapBand(2027).LowerEok == s.Finance.GetDomesticCapBand(2027).LowerEok &&
            current.Roster.DomesticCapUpperStreak == 2, "Cap policy and violation streak persist");
        var migrated = GameSaveStore.Decode(GameSaveStore.EncodeV51ForTest(s), 51);
        Check(migrated.Finance.DomesticCapBands.ContainsKey(migrated.FreeAgents.WindowYear) &&
            migrated.Roster.DomesticCapUpperStreak == 0, "v51 cap migration without retroactive fines");
        Check(current.Roster.FirstTeam[0].AnnualSigningBonusEok == 1.25f &&
            current.Roster.ForeignReleasedRegularUsd == 200000, "cap state survives save");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV21ForTest(s), 21);
        Check(legacy.Roster.FirstTeam[0].AnnualSigningBonusEok == 0 &&
            legacy.Roster.ForeignReleasedRegularUsd == 0, "v21 save migration");
        Check(Math.Abs(LeagueEconomy.PayrollThreshold(2028) - 158.7294f) < .0001f, "published 2028 cap");
        Debug.Log("Baseball Dynasty economy and salary cap smoke test passed.");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Economy test: " + label); }
}
#endif


