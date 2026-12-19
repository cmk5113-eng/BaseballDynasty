using System;
using System.Linq;

namespace BaseballDynasty
{
    public enum CoachingPriority { Balanced, FirstTeam, SecondTeam }
    public static class CoachingData
    {
        public static string Label(CoachingPriority priority) => priority == CoachingPriority.FirstTeam ? "1군 집중" :
            priority == CoachingPriority.SecondTeam ? "2군 육성 집중" : "균형 배분";
        public static StaffRole Role(PlayerData p) => p.IsPitcher ? StaffRole.PitchingCoach : StaffRole.HittingCoach;
        public static int Capacity(StaffMember coach) => coach == null ? 16 : 20 + coach.Leadership / 5;
        public static int Workload(RosterData roster, bool pitchers, bool first) =>
            roster.GetPlayers(first ? RosterLevel.FirstTeam : RosterLevel.SecondTeam).Count(p => !p.Retired && p.IsPitcher == pitchers);
        public static float Allocation(CoachingPriority priority, bool first)
        {
            if (priority == CoachingPriority.Balanced) return .50f;
            return (priority == CoachingPriority.FirstTeam) == first ? .65f : .35f;
        }
        public static float EffectiveLoad(StaffData staff, RosterData roster, bool pitchers, bool first, CoachingPriority priority)
        {
            var coach = staff.GetByRole(pitchers ? StaffRole.PitchingCoach : StaffRole.HittingCoach);
            var helper = staff.GetByRole(first ? StaffRole.BenchCoach : StaffRole.DevelopmentDirector);
            float available = Capacity(coach) * Allocation(priority, first) + (helper == null ? 0f : 4f + helper.Leadership * .06f);
            return Workload(roster, pitchers, first) / Math.Max(1f, available);
        }
        public static string LoadLabel(float load) => load > 1.35f ? "과부하" : load > 1f ? "혼잡" : "여유";
        public static int Rating(StaffData staff, RosterData roster, PlayerData p, bool first, CoachingPriority priority)
        {
            var coach = staff.GetByRole(Role(p));
            var helper = staff.GetByRole(first ? StaffRole.BenchCoach : StaffRole.DevelopmentDirector);
            int primary = coach?.Development ?? 45;
            int support = helper?.Development ?? 45;
            float baseRating = first ? primary * .80f + support * .20f : primary * .40f + support * .60f;
            float load = EffectiveLoad(staff, roster, p.IsPitcher, first, priority);
            float attention = (Allocation(priority, first) - .50f) * 30f;
            float penalty = Math.Max(0f, load - 1f) * 16f;
            return Math.Max(25, Math.Min(99, (int)Math.Round(baseRating + attention - penalty)));
        }
    }
}
