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
        Debug.Log("Baseball Dynasty v0.26 budget smoke test passed.");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Budget test: " + label); }
}
#endif
