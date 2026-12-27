using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum TrainingIntensity { Standard, Intensive, Recovery, Adaptive }
    public sealed class TrainingProgram
    {
        public TrainingIntensity Intensity;
        public DateTime Changed;
    }
    public sealed class DevelopmentReport
    {
        public PlayerData Player;
        public DateTime From, To;
        public int HealthyDays;
        public string Focus, Intensity, Before, After, Condition, Assessment;
    }
    public sealed class DevelopmentData
    {
        public readonly Dictionary<PlayerData, TrainingProgram> Programs = new();
        public PremiumSupportData Support = new();
        public readonly List<DevelopmentReport> Reports = new();
        public static string Label(TrainingIntensity i) => i == TrainingIntensity.Intensive ? "집중 훈련" :
            i == TrainingIntensity.Recovery ? "회복 훈련" : i == TrainingIntensity.Adaptive ? "자동 조절" : "표준 훈련";
        public TrainingIntensity Requested(PlayerData p) => Programs.TryGetValue(p, out var plan) ? plan.Intensity : TrainingIntensity.Standard;
        public TrainingIntensity Effective(PlayerData p)
        {
            var requested = Requested(p);
            if (p.TrainingFatigue >= 75f) return TrainingIntensity.Recovery;
            if (requested == TrainingIntensity.Adaptive)
                return p.TrainingFatigue >= 45f ? TrainingIntensity.Recovery :
                    p.Age <= 25 && p.TrainingFatigue < 25f ? TrainingIntensity.Intensive : TrainingIntensity.Standard;
            return requested;
        }
        public static float GrowthFactor(TrainingIntensity i) => i == TrainingIntensity.Intensive ? 1.25f : i == TrainingIntensity.Recovery ? .70f : 1f;
        public static float LoadDelta(TrainingIntensity i) => i == TrainingIntensity.Intensive ? 8f : i == TrainingIntensity.Recovery ? -10f : 0f;
        public string Set(RosterManagement roster, PlayerData p, TrainingIntensity intensity, DateTime date)
        {
            if (!roster.Owns(p) || p.Retired) return "소속 선수만 훈련을 요청할 수 있습니다.";
            if (!Enum.IsDefined(typeof(TrainingIntensity), intensity)) return "잘못된 훈련 방식입니다.";
            if (p.DraftEntrySeason > date.Year) return "입단 후 훈련을 요청할 수 있습니다.";
            if (roster.Injuries != null && roster.Injuries.IsUnavailable(p, date)) return "재활 중에는 메디컬팀의 지침을 따릅니다.";
            Programs[p] = new TrainingProgram { Intensity = intensity, Changed = date.Date };
            return null;
        }
        public void Record(PlayerData p, DateTime from, DateTime to, int days, TrainingIntensity intensity, string before, string focusOverride=null,bool includeFielding=false)
        {
            string focus = focusOverride??RosterManagement.FocusLabel(p);
            string after=p.GetVisibleSummary()+(includeFielding?"\n수비 "+p.PositionSkillText:"");
            string label = days == 0 ? "재활·휴식" : Label(intensity);
            var previous = Reports.LastOrDefault(x => ReferenceEquals(x.Player, p));
            // Short game turns should not reduce 24 training intervals to
            // only a few weeks. Consolidate contiguous identical plans within
            // the same month, retaining the first and last actual evaluations.
            if (previous != null && previous.To == from && previous.From.Year == from.Year &&
                previous.From.Month == from.Month && previous.Focus == focus && previous.Intensity == label)
            {
                previous.To = to;
                previous.HealthyDays += days;
                previous.After = after;
                previous.Condition = RosterManagement.ConditionLabel(p);
                previous.Assessment = p.LatestTrainingReport;
                return;
            }
            Reports.Add(new DevelopmentReport { Player = p, From = from, To = to, HealthyDays = days,
                Focus = focus, Intensity = label,
                Before = before, After = after, Condition = RosterManagement.ConditionLabel(p), Assessment = p.LatestTrainingReport });
            // Keep the most recent 24 training intervals per player; no raw attributes are exposed.
            int count = Reports.Count(x => ReferenceEquals(x.Player, p));
            if (count > 24) Reports.RemoveAt(Reports.FindIndex(x => ReferenceEquals(x.Player, p)));
        }
        public void Prune(RosterManagement roster)
        {
            foreach (var p in Programs.Keys.Where(p => !roster.Owns(p)).ToList()) Programs.Remove(p);
            Reports.RemoveAll(r => !roster.Owns(r.Player));
        }
    }
}
