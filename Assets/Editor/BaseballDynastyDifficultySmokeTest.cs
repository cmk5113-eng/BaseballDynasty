#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDifficultySmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Difficulty Smoke Test")]
    public static void Run()
    {
        string[] names = { DifficultyRules.Normal, DifficultyRules.Hard, DifficultyRules.Hardcore };
        float[] cash = { 320f, 260f, 200f }, budgets = { 420f, 390f, 360f }, limits = { 30f, 25f, 20f };
        float[] trust = { 60f, 55f, 50f }, officeMultipliers = { 1f, 1.18f, 1.36f };
        int[] cooldown = { 90, 105, 120 };
        GameSession[] sessions = new GameSession[3];
        float priorNet = float.MaxValue;
        for (int i = 0; i < names.Length; i++)
        {
            var s = sessions[i] = DifficultyRules.CreateNewSession(names[i]);
            DateTime date = s.Calendar.CurrentDate;
            int year = date.Year;
            Check(s.Difficulty == names[i] && Near(s.Finance.CashEok, cash[i]) && Near(s.Board.Trust, trust[i]), "opening resources");
            s.Newsroom.Synchronize(s, date);
            s.Board.Ensure(s, date);
            var mandate = s.Board.Current;
            Check(Near(mandate.OperatingBudgetEok, budgets[i]) && Near(mandate.SupportLimitEok, limits[i]) && mandate.TargetRank == 6 - i,
                "annual mandate");
            Check(Near(s.Finance.Budget.Plan(year).TotalEok, budgets[i]), "budget allocation");
            Check(Near(s.Finance.GetMonthlyStaffAndFrontOfficeExpense(s.Staff, year),
                s.Staff.GetAnnualPayrollEok() / 12f + s.Finance.MonthlyFrontOfficeExpenseEok * officeMultipliers[i]), "office cost");
            var net = s.Finance.GetProjectedAnnualNet(s.Roster, s.Staff, year);
            Check(net < priorNet && Near(mandate.TargetNetEok, (float)Math.Round(mandate.OpeningForecastEok + i * 5f, 1)),
                "harder operating outlook and target");
            priorNet = net;
            // The next year's reference budget grows with the same league cost index in every difficulty.
            Check(Near(DifficultyRules.AnnualBudget(names[i], year + 1), budgets[i] * 1.025f), "indexed budget");
            Check(s.League.Clubs.Count == 10 && Near(s.Trades.Clubs[0].CashEok, 320f) &&
                Near(s.Finance.GetAnnualPlayerPayroll(s.Roster), sessions[0].Finance.GetAnnualPlayerPayroll(sessions[0].Roster)),
                "same league and player contracts");

            // Test support rules with explicit fixtures, not uncertain projected revenue.
            var board = s.Board;
            board.Trust = 100f;
            float threshold = DifficultyRules.SupportCashThreshold(names[i]);
            s.Finance.CashEok = threshold;
            Check(board.SupportProblem(s, 5f, threshold) != null, "support requires need");
            s.Finance.CashEok = threshold - 1f;
            board.LastContribution = date.AddDays(-(cooldown[i] - 1));
            Check(board.SupportProblem(s, 5f, 0f) != null, "cooldown before boundary");
            board.LastContribution = date.AddDays(-cooldown[i]);
            board.Trust = DifficultyRules.SupportRequiredTrust(names[i], 5f) - 1f;
            Check(board.SupportProblem(s, 5f, 0f) != null, "trust below boundary");
            board.Trust++;
            Check(board.SupportProblem(s, 5f, 0f) == null, "support boundary");
            float oldTrust = board.Trust, oldCash = s.Finance.CashEok;
            Check(board.RequestSupport(s, 5f) == null && Near(s.Finance.CashEok, oldCash + 5f) &&
                Near(board.Trust, oldTrust - DifficultyRules.SupportTrustPenalty(names[i], 5f)) &&
                Near(mandate.RemainingSupportEok, limits[i] - 5f), "support ledger");

            // Save/load preserves actual balances and applies difficulty to future costs using the restored session.
            var clone = GameSaveStore.Decode(GameSaveStore.Encode(s));
            Check(clone.Difficulty == names[i] && Near(clone.Finance.CashEok, s.Finance.CashEok) &&
                Near(clone.Board.Trust, board.Trust) && Near(clone.Board.Current.RemainingSupportEok, mandate.RemainingSupportEok) &&
                Near(clone.Finance.GetMonthlyStaffAndFrontOfficeExpense(clone.Staff, year),
                    s.Finance.GetMonthlyStaffAndFrontOfficeExpense(s.Staff, year)), "current save round trip");
        }

        // Forecast and monthly settlement share the same operating-cost policy.
        for (int i = 0; i < sessions.Length; i++)
        {
            var s = sessions[i];
            var date = s.Calendar.CurrentDate;
            var next = date.AddMonths(1);
            var forecast = s.Finance.ForecastReport(date.Year, date.Month, s.Roster, s.Staff);
            float before = s.Finance.CashEok;
            Check(s.Finance.SettleBetween(date, next, s.Roster, s.Staff) == 1, "monthly settlement");
            var actual = s.Finance.GetReport(date.Year, date.Month);
            Check(Near(actual.FrontOfficeExpenseEok, forecast.FrontOfficeExpenseEok) &&
                Near(s.Finance.CashEok - before, actual.NetIncomeEok), "forecast and actual difficulty expense");
            Check(s.Finance.SettleBetween(date, next, s.Roster, s.Staff) == 0, "no double settlement");
        }

        // Simulate an older save that already has a different balance, mandate and financial history.
        var old = new GameSession { Difficulty = DifficultyRules.Hard };
        old.Finance.CashEok = 173.25f;
        old.Board.Trust = 73f;
        old.Newsroom.Synchronize(old, old.Calendar.CurrentDate);
        old.Board.Ensure(old, old.Calendar.CurrentDate);
        old.Board.Current.OperatingBudgetEok = 405f;
        old.Finance.AnnualOperatingBudgetEok = 405f;
        old.Finance.Budget.Ensure(old.Calendar.CurrentDate.Year, 405f);
        old.Finance.Reports.Add(new MonthlyFinanceReport { Year = 2026, Month = 12, FrontOfficeExpenseEok = 4f, NetIncomeEok = -3f });
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV20ForTest(old), 20);
        Check(legacy.Difficulty == DifficultyRules.Hard && Near(legacy.Finance.CashEok, 173.25f) && Near(legacy.Board.Trust, 73f) &&
            Near(legacy.Board.Current.OperatingBudgetEok, 405f) && Near(legacy.Finance.Reports.Single().FrontOfficeExpenseEok, 4f),
            "legacy balance, current mandate and settled history retained");
        Check(Near(legacy.Finance.GetMonthlyStaffAndFrontOfficeExpense(legacy.Staff),
            old.Finance.GetMonthlyStaffAndFrontOfficeExpense(old.Staff)), "legacy future costs rebound");

        Check(DifficultyRules.Level("unknown") == 0 && DifficultyRules.Next(names[2]) == names[0] &&
            DifficultyRules.TradePremium(names[0]) < DifficultyRules.TradePremium(names[1]) &&
            DifficultyRules.TradePremium(names[1]) < DifficultyRules.TradePremium(names[2]) &&
            DifficultyRules.FAPremium(names[0]) < DifficultyRules.FAPremium(names[1]) &&
            DifficultyRules.FAPremium(names[1]) < DifficultyRules.FAPremium(names[2]), "difficulty order and market thresholds");
        Debug.Log("Baseball Dynasty v0.47 difficulty smoke test passed.");
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < .002f;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Difficulty test: " + name);
    }
}
#endif
