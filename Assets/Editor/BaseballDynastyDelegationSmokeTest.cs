using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDelegationSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Delegation Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        if (s.Delegation.Advance(s) != "") throw new Exception("default manual");
        s.Delegation.RenewDomestic = true;
        s.Delegation.Advance(s);
        if (s.Delegation.LastReview != s.Calendar.CurrentDate || s.Delegation.Advance(s) != "") throw new Exception("monthly limit");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        if (!restored.Delegation.RenewDomestic || restored.Delegation.LastReview != s.Delegation.LastReview) throw new Exception("delegation roundtrip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV13ForTest(s));
        if (legacy.Delegation.RenewDomestic || legacy.Delegation.ScoutWatchlist) throw new Exception("legacy default");
        Debug.Log("Delegation smoke test passed.");
    }
}
