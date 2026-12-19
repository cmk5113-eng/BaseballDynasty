#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyScoutingSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Scouting Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        s.Board.Ensure(s, s.Calendar.CurrentDate);
        var p = s.League.Clubs[1].Roster.FirstTeam[0];
        var data = s.Scouting; var date = s.Calendar.CurrentDate;
        Check(data.Targets(s, 1).Any(t => t.Player == p), "rival target");
        Check(data.Targets(s, 2).Any(), "draft targets");
        Check(data.ToggleWatch(p) && data.IsWatched(p), "watch");
        float cash = s.Finance.CashEok, cost = data.Price(s, p);
        Check(data.Observe(s, p) == null, "first observation");
        var report = data.Latest(p);
        Check(report.Depth == 1 && report.Current.Length == 1 && report.Potential.Length == 1, "estimated grades");
        Check(Math.Abs(s.Finance.CashEok - cash + cost) < .001f, "cash charged");
        Check(s.Finance.Budget.Payments.Last().Category == BudgetCategory.Recruitment, "budget charged");
        Check(data.Observe(s, p) != null && data.Reports.Count == 1, "cooldown");
        Check(data.Used(date) == 1, "monthly usage");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var loaded = restored.League.Clubs[1].Roster.FirstTeam[0];
        Check(restored.Scouting.IsWatched(loaded) && restored.Scouting.Latest(loaded).Current == report.Current, "shared reference and report");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV8ForTest(s), 8);
        Check(old.Scouting.Reports.Count == 0 && old.Scouting.Watchlist.Count == 0, "v8 migration");
        Check(ScoutingData.Performance(s.League.Current, p).Contains("없음"), "no fabricated stats");
        Debug.Log("Baseball Dynasty v0.27 scouting smoke test passed.");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Scouting test: " + label); }
}
#endif
