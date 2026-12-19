#if UNITY_EDITOR
using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyOwnerProfileSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Owner Profile Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var p = s.Owner;
        Check(p.IsValid() && p.EffectiveNegotiation(60) == 60 && p.NetworkBonus == 0 && p.BusinessBonus == 0f, "neutral defaults");
        foreach (OwnerStyle style in Enum.GetValues(typeof(OwnerStyle)))
        {
            var profile = new OwnerProfile();
            Check(profile.Choose(style) && profile.IsValid(), "valid style");
            Check(profile.Negotiation + profile.Leadership + profile.Network + profile.Business == 200, "equal starting total");
            Check(!profile.Choose(OwnerStyle.Balanced), "style locked");
        }
        Check(p.Choose(OwnerStyle.Negotiator) && p.EffectiveNegotiation(60) == 64 && p.EffectiveNegotiation(100) == 100, "negotiation modifier");
        Check(p.RewardSeason(2027, 91) == 5 && p.RewardSeason(2027, 91) == 0 && p.RewardSeason(2026, 91) == 0, "annual reward once");
        Check(p.Improve(OwnerSkill.Negotiation) && p.Negotiation == 66 && p.Points == 4, "spend point");
        Check(!p.Improve((OwnerSkill)99) && p.Points == 4, "invalid skill");
        var leader = new OwnerProfile(); leader.Choose(OwnerStyle.Leader);
        Check(leader.AdjustTrustDelta(4) > 4 && leader.AdjustTrustDelta(-4) > -4, "leadership");
        var business = new OwnerProfile(); business.Choose(OwnerStyle.Entrepreneur);
        Check(s.Business.MediaOffer(true, business.BusinessBonus) >= s.Business.MediaOffer(true), "business quote");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Owner.Chosen && restored.Owner.Style == OwnerStyle.Negotiator && restored.Owner.Negotiation == 66 && restored.Owner.Points == 4 &&
            restored.Owner.LastRewardYear == 2027, "roundtrip");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV19ForTest(s), 19);
        Check(!old.Owner.Chosen && old.Owner.IsValid() && old.Owner.Points == 0 && old.Owner.Negotiation == 50, "legacy neutral profile");
        Debug.Log("Baseball Dynasty v0.40 owner profile smoke test passed.");
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Owner profile test: " + message);
    }
}
#endif
