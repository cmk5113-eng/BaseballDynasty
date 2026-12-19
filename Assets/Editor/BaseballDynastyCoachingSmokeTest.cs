#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
public static class BaseballDynastyCoachingSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Coaching Smoke Test")]
    public static void Run()
    {
        var s = new GameSession(); var p = RosterManagement.Players(s.Roster).First();
        int a = CoachingData.Rating(s.Staff, s.Roster, p, true, CoachingPriority.FirstTeam);
        int b = CoachingData.Rating(s.Staff, s.Roster, p, true, CoachingPriority.SecondTeam);
        if (a < b) throw new InvalidOperationException("coaching allocation");
        s.RosterManagement.PitchingPriority = CoachingPriority.SecondTeam;
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        if (restored.RosterManagement.PitchingPriority != CoachingPriority.SecondTeam) throw new InvalidOperationException("coaching save");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV10ForTest(s), 10);
        if (legacy.RosterManagement.PitchingPriority != CoachingPriority.Balanced) throw new InvalidOperationException("coaching migration");
        Debug.Log("Coaching smoke test passed.");
    }
}
#endif
