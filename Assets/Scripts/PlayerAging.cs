using System;
using System.Collections.Generic;

namespace BaseballDynasty
{
    // Derived from existing player traits and injury history; no new serialized fields.
    // All coefficients are fictional simulation tuning, not medical predictions.
    public static class PlayerAging
    {
        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        public const int MajorLeaguerDelayYears = 4;
        public const float MajorLeaguerDeclineMultiplier = .5f;
        private static int PhysicalAge(PlayerData p) => p.Age - (PlayerTitles.HasMajorLeaguer(p) ? MajorLeaguerDelayYears : 0);

        // Physical skills peak earlier than technique. Durable, professional players age more slowly.
        public static float GrowthFactor(PlayerData p)
        {
            float age = p.Age;
            float factor = age <= 23 ? 1.28f : age <= 27 ? 1f : age <= 30 ? .52f : age <= 33 ? .15f : 0f;
            return factor * Clamp(1f + (p.Professionalism - 65f) * .003f, .8f, 1.15f);
        }

        public static float InjuryBurden(IEnumerable<InjuryEpisode> history, DateTime date)
        {
            if (history == null) return 0f;
            float total = 0f;
            foreach (var e in history)
            {
                if (e == null || e.Start >= date) continue;
                int days = (date.Date - e.Start.Date).Days;
                if (days >= 1095) continue;
                float weight = e.Severity == InjurySeverity.Major ? 1f : e.Severity == InjurySeverity.Moderate ? .35f : .08f;
                if (e.Recurrence) weight *= 1.35f;
                total += weight * (1f - days / 1095f);
            }
            return Clamp(total, 0f, 4f);
        }
        public static float Burden(PlayerData p, InjuryData injuries, DateTime date) =>
            InjuryBurden(injuries?.PlayerHistory(p), date);

        public static float MonthlyDecline(PlayerData p, int skill, float burden)
        {
            // Pitchers: stuff, control, velocity, stamina. Batters: contact, power, discipline, athleticism.
            int peak = p.IsPitcher ? (skill == 2 ? 29 : skill == 3 ? 30 : skill == 0 ? 31 : 34) :
                (skill == 3 ? 29 : skill == 1 ? 31 : skill == 0 ? 32 : 34);
            float longevity = Clamp((p.Durability - 65f) * .045f + (p.Professionalism - 65f) * .025f, -2f, 2f);
            bool majorLeaguer = PlayerTitles.HasMajorLeaguer(p);
            float years = Math.Max(0f, p.Age - peak - longevity - (majorLeaguer ? MajorLeaguerDelayYears : 0));
            float rate = (skill == 3 || (p.IsPitcher && skill == 2)) ? .088f : .065f;
            if(majorLeaguer)rate *= MajorLeaguerDeclineMultiplier;
            return years * rate * Clamp(1.20f - p.Durability * .006f, .55f, 1.2f) *
                (1f + Clamp(burden, 0f, 4f) * .12f);
        }

        // Long absences affect physical skills more than technique, even before normal aging.
        public static float MonthlyRehabLoss(PlayerData p, int skill, float burden)
        {
            float physical = skill == 3 || (p.IsPitcher && skill == 2) ? 1f : .4f;
            return (.08f + .12f * Clamp(burden, 0f, 4f)) * physical *
                Clamp(1.3f - p.Recovery * .006f, .65f, 1.3f);
        }

        public static float InjuryRiskMultiplier(float burden) => 1f + Clamp(burden, 0f, 4f) * .10f;
        public static float RehabRateMultiplier(PlayerData p, float burden) =>
            Clamp(1f - Math.Max(0, p.Age - 30) * .012f - Clamp(burden, 0f, 4f) * .035f, .72f, 1f);

        public static string BurdenLabel(float burden) => burden >= 1.8f ? "높음" : burden >= .65f ? "주의" : "낮음";
        public static string Phase(PlayerData p)
        {
            if (p.Retired) return "은퇴";
            if (p.Age <= 24) return "성장기";
            int physicalAge = PhysicalAge(p);
            if (physicalAge <= 29) return "전성기";
            if (physicalAge <= 33) return "유지·전환기";
            return "노쇠 관리기";
        }

        public static float RetirementChance(PlayerData p, float ability, bool littlePlay, bool unattached, float burden, bool injured)
        {
            if (p.Retired || p.Age < 30) return 0f;
            if (p.Age >= 44) return 1f;
            // Before 34, only repeated serious injury and reduced opportunity can trigger retirement.
            if (p.Age < 34 && (burden < 1.5f || !littlePlay)) return 0f;
            // Lower only age-related retirement pressure, keeping injury, playing time
            // and the mandatory chronological age limit unchanged.
            int physicalAge = PhysicalAge(p);
            float age = Math.Max(0, physicalAge - 33) * .035f;
            float weakness = Math.Max(0f, 62f - ability) * .012f;
            float chance = age + weakness + (littlePlay ? .12f : -.055f) + (unattached ? .16f : 0f);
            if (physicalAge >= 40) chance += .17f;
            chance += Clamp(burden, 0f, 4f) * .055f + (injured ? .05f : 0f);
            chance -= Math.Max(0f, ability - 75f) * .004f;
            chance -= Math.Max(0, p.Professionalism - 70) * .0015f;
            return Clamp(chance, 0f, .90f);
        }
    }
}
