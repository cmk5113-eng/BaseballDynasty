using System;

namespace BaseballDynasty
{
    public enum OwnerStyle { Balanced, Negotiator, Leader, Networker, Entrepreneur }
    public enum OwnerSkill { Negotiation, Leadership, Network, Business }

    // Owner modifiers are intentionally small: the GM, coaches and manager retain their authority.
    public sealed class OwnerProfile
    {
        public OwnerStyle Style;
        public bool Chosen;
        public int Negotiation = 50, Leadership = 50, Network = 50, Business = 50;
        public int Points, LastRewardYear;
        public const int SkillCap = 85;
        public const int PointCap = 30;

        public static string StyleLabel(OwnerStyle style) => style switch
        {
            OwnerStyle.Negotiator => "협상 전문가",
            OwnerStyle.Leader => "조직 리더",
            OwnerStyle.Networker => "인맥 중심",
            OwnerStyle.Entrepreneur => "사업가",
            _ => "균형형"
        };
        public static string SkillLabel(OwnerSkill skill) => skill switch
        {
            OwnerSkill.Negotiation => "협상력",
            OwnerSkill.Leadership => "리더십",
            OwnerSkill.Network => "인맥",
            _ => "경영 감각"
        };
        public static int StartingValue(OwnerStyle style, OwnerSkill skill) =>
            style == OwnerStyle.Balanced ? 50 : (int)style == (int)skill + 1 ? 65 : 45;

        public bool Choose(OwnerStyle style)
        {
            if (Chosen || !Enum.IsDefined(typeof(OwnerStyle), style)) return false;
            Style = style;
            Negotiation = StartingValue(style, OwnerSkill.Negotiation);
            Leadership = StartingValue(style, OwnerSkill.Leadership);
            Network = StartingValue(style, OwnerSkill.Network);
            Business = StartingValue(style, OwnerSkill.Business);
            Chosen = true;
            return true;
        }
        public int Value(OwnerSkill skill) => skill switch
        {
            OwnerSkill.Negotiation => Negotiation,
            OwnerSkill.Leadership => Leadership,
            OwnerSkill.Network => Network,
            OwnerSkill.Business => Business,
            _ => 0
        };
        public bool Improve(OwnerSkill skill)
        {
            if (!Chosen || Points <= 0 || !Enum.IsDefined(typeof(OwnerSkill), skill) || Value(skill) >= SkillCap) return false;
            switch (skill)
            {
                case OwnerSkill.Negotiation: Negotiation++; break;
                case OwnerSkill.Leadership: Leadership++; break;
                case OwnerSkill.Network: Network++; break;
                case OwnerSkill.Business: Business++; break;
            }
            Points--;
            return true;
        }
        public int RewardSeason(int year, float score)
        {
            if (year <= LastRewardYear || year < 1 || float.IsNaN(score) || float.IsInfinity(score)) return 0;
            LastRewardYear = year;
            int before = Points;
            Points = Math.Min(PointCap, Points + (score >= 90f ? 5 : score >= 78f ? 4 : 3));
            return Points - before;
        }
        public int NegotiationBonus => (int)Math.Round((Negotiation - 50) * .25f, MidpointRounding.AwayFromZero);
        public int EffectiveNegotiation(int gm) => Math.Max(1, Math.Min(100, gm + NegotiationBonus));
        public int NetworkBonus => (int)Math.Round((Network - 50) * .25f, MidpointRounding.AwayFromZero);
        public float LeadershipFactor => (Leadership - 50) * .006f;
        public float AdjustTrustDelta(float delta) => delta >= 0f ? delta * (1f + LeadershipFactor) : delta * (1f - LeadershipFactor);
        public float BusinessBonus => (Business - 50) * .002f;
        public bool IsValid() =>
            Enum.IsDefined(typeof(OwnerStyle), Style) && Points >= 0 && Points <= PointCap && LastRewardYear >= 0 &&
            Negotiation >= 45 && Negotiation <= SkillCap && Leadership >= 45 && Leadership <= SkillCap &&
            Network >= 45 && Network <= SkillCap && Business >= 45 && Business <= SkillCap &&
            (Chosen || (Style == OwnerStyle.Balanced && Negotiation == 50 && Leadership == 50 && Network == 50 && Business == 50));
    }
}
