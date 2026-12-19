using System;

namespace BaseballDynasty
{
    public enum AgentStyle { Market, Security, Relationship, Flexible }

    // Deterministic representation: no extra save fields, no random rerolls when reopening a negotiation.
    public static class PlayerAgent
    {
        public static AgentStyle Style(PlayerData p)
        {
            uint key = unchecked((uint)GameRandom.StableHash((p.Name ?? "") + "|" + p.ThrowHand + "|" + p.BatSide + "|" + p.Type));
            return (AgentStyle)(key % 4u);
        }

        public static string Label(PlayerData p) => Style(p) switch
        {
            AgentStyle.Market => "시장가 중시 에이전트",
            AgentStyle.Security => "보장 계약 중시 에이전트",
            AgentStyle.Relationship => "관계 중시 에이전트",
            _ => "유연한 협상 에이전트"
        };

        public static string Description(PlayerData p) => Label(p) + " · " +
            ClubhouseData.PersonalityLabel(p);

        public static float RenewalPremium(PlayerData p) => Style(p) switch
        {
            AgentStyle.Market => 1.06f, AgentStyle.Security => 1.025f,
            AgentStyle.Relationship => 0.98f, _ => 1f
        };

        public static float RenewalDiscount(PlayerData p)
        {
            float adjustment = Style(p) switch
            {
                AgentStyle.Market => -0.025f, AgentStyle.Security => -0.01f,
                AgentStyle.Relationship => 0.025f, _ => 0.015f
            };
            var personality = p.Psychology?.Personality ?? PlayerPersonality.Calm;
            if (personality == PlayerPersonality.TeamOriented) adjustment += 0.015f;
            if (personality == PlayerPersonality.Ambitious) adjustment -= 0.015f;
            return adjustment;
        }

        public static float OptionWeight(PlayerData p) => Style(p) switch
        {
            AgentStyle.Security => 0.25f, AgentStyle.Market => 0.40f,
            AgentStyle.Relationship => 0.46f, _ => 0.60f
        };

        public static float FAThresholdAdjustment(PlayerData p) => Style(p) switch
        {
            AgentStyle.Market => 0.025f, AgentStyle.Security => 0.01f,
            AgentStyle.Relationship => -0.02f, _ => -0.01f
        };
    }
}
