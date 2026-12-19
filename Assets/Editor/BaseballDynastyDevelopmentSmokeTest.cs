#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDevelopmentSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Development Smoke Test")]
    public static void Run()
    {
        var s = new GameSession(); var roster = s.RosterManagement; var d = roster.Development;
        var p = RosterManagement.Players(s.Roster).First(); var date = s.Calendar.CurrentDate;
        Check(d.Set(roster, p, TrainingIntensity.Intensive, date) == null, "request");
        p.TrainingFatigue = 80f;
        Check(d.Effective(p) == TrainingIntensity.Recovery, "safety override");
        p.TrainingFatigue = 10f;
        Check(d.Effective(p) == TrainingIntensity.Intensive, "intensity");
        Check(DevelopmentData.GrowthFactor(TrainingIntensity.Intensive) > 1f && DevelopmentData.LoadDelta(TrainingIntensity.Recovery) < 0f, "effects");
        d.Record(p, date, date.AddDays(1), 1, d.Effective(p), p.GetVisibleSummary());
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var rp = RosterManagement.Players(restored.Roster).First();
        Check(restored.RosterManagement.Development.Requested(rp) == TrainingIntensity.Intensive && restored.RosterManagement.Development.Reports.Count == 1, "round trip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV9ForTest(s), 9);
        Check(legacy.RosterManagement.Development.Programs.Count == 0, "legacy");
        Debug.Log("Development smoke test passed.");
    }
    private static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); }
}
#endif
