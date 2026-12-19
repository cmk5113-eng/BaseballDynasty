using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyPersonnelSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Personnel Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var p = s.Staff.Members.First();
        var date = s.Calendar.CurrentDate;
        float cash = s.Finance.CashEok;
        float cost = StaffData.RewardCost(p);
        float before = StaffData.RenewalSalary(p, date.Year);
        if (s.Staff.Reward(p,s.Finance,date) != null || p.LastRewardYear != date.Year ||
            Math.Abs(s.Finance.CashEok - (cash-cost)) > .001f || StaffData.RenewalSalary(p,date.Year) > before)
            throw new Exception("staff reward");
        if (s.Staff.Reward(p,s.Finance,date) == null) throw new Exception("duplicate reward");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        if (restored.Staff.GetByRole(p.Role).LastRewardYear != date.Year) throw new Exception("reward roundtrip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV12ForTest(s));
        if (legacy.Staff.GetByRole(p.Role).LastRewardYear != 0) throw new Exception("legacy reward migration");
        Debug.Log("Personnel smoke test passed.");
    }
}
