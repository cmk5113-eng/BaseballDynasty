using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum ManagerPhilosophy { Balanced, Matchup, Trust, SmallBall, Power, Development }

    // A snapshot per game. Changing managers later cannot rewrite previous game tactics.
    public sealed class ManagerPlan
    {
        public string ManagerName;
        public ManagerPhilosophy Philosophy;
        public int Evaluation, Tactics, RotationSize = 5;
        public float Platoon, BenchUse, StarterPatience, BullpenAggression, Steal, Bunt, Power, Rest, FormWeight, Youth;
        public string StyleLabel => ManagerTactics.Label(Philosophy);
    }

    public sealed class TacticalEvent
    {
        public int ClubId, Inning, Outs, Lead;
        public bool Top;
        public string Kind, Detail;
        public PlayerData Outgoing, Incoming;
    }

    public sealed class ManagerGameReport
    {
        public ManagerPlan Away, Home;
        public readonly List<TacticalEvent> Events = new();
        public void Add(int club, int inning, bool top, int outs, int lead, string kind, string detail,
            PlayerData outgoing = null, PlayerData incoming = null)
        {
            Events.Add(new TacticalEvent { ClubId = club, Inning = inning, Top = top, Outs = outs, Lead = lead,
                Kind = kind, Detail = detail, Outgoing = outgoing, Incoming = incoming });
        }
    }

    public sealed class PitchWork
    {
        public DateTime Date;
        public int Pitches;
    }

    public static class ManagerTactics
    {
        public static string Label(ManagerPhilosophy philosophy) => philosophy switch
        {
            ManagerPhilosophy.Matchup => "데이터·매치업형", ManagerPhilosophy.Trust => "선수 신뢰형",
            ManagerPhilosophy.SmallBall => "기동력·스몰볼형", ManagerPhilosophy.Power => "장타 우선형",
            ManagerPhilosophy.Development => "육성·로테이션형", _ => "균형형"
        };
        public static string Rate(float value) => value >= 1.15f ? "적극적" : value <= .85f ? "보수적" : "균형";
        public static float Clip(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

        public static ManagerPhilosophy Classify(StaffMember staff)
        {
            string style = staff?.Style ?? "";
            if (style.Contains("매치업") || style.Contains("데이터")) return ManagerPhilosophy.Matchup;
            if (style.Contains("신뢰") || style.Contains("장악")) return ManagerPhilosophy.Trust;
            if (style.Contains("기동력") || style.Contains("스몰볼")) return ManagerPhilosophy.SmallBall;
            if (style.Contains("장타")) return ManagerPhilosophy.Power;
            if (style.Contains("육성") || style.Contains("로테이션") || staff?.Role == StaffRole.DevelopmentDirector) return ManagerPhilosophy.Development;
            return ManagerPhilosophy.Balanced;
        }

        public static ManagerPlan ForStaff(StaffMember staff, bool futures = false, float preparation = 0f)
            => Create(staff?.Name ?? "감독 대행", futures ? ManagerPhilosophy.Development : Classify(staff),
                staff?.Tactics ?? 45, (staff?.PlayerEvaluation ?? 45) + (int)preparation, futures, preparation);

        public static ManagerPlan ForClub(LeagueClub club, StaffData staff, bool futures = false, float preparation = 0f)
        {
            if (club.Id == 0) return ForStaff(staff.GetByRole(futures ? StaffRole.DevelopmentDirector : StaffRole.Manager), futures, preparation);
            var styles = new[] { ManagerPhilosophy.Matchup, ManagerPhilosophy.Trust, ManagerPhilosophy.SmallBall,
                ManagerPhilosophy.Power, ManagerPhilosophy.Balanced };
            var philosophy = futures || club.Rival.Strategy == "리빌딩" ? ManagerPhilosophy.Development : styles[(club.Id - 1) % styles.Length];
            return Create(club.Rival.Name + (futures ? " 퓨처스 감독" : " 감독"), philosophy, club.Rival.Negotiation,
                club.Rival.Negotiation, futures, 0f);
        }

        private static ManagerPlan Create(string name, ManagerPhilosophy style, int tactics, int evaluation, bool futures, float preparation)
        {
            var p = new ManagerPlan { ManagerName = name, Philosophy = style, Tactics = (int)Clip(tactics + preparation, 35, 99),
                Evaluation = (int)Clip(evaluation, 35, 99), RotationSize = futures ? 6 : 5,
                Platoon = 1f, BenchUse = 1f, StarterPatience = 1f, BullpenAggression = 1f,
                Steal = 1f, Bunt = 1f, Power = 1f, Rest = 1f, FormWeight = 1f };
            switch (style)
            {
                case ManagerPhilosophy.Matchup:
                    p.Platoon = 1.65f; p.BenchUse = 1.45f; p.StarterPatience = .84f; p.BullpenAggression = 1.28f; p.FormWeight = 1.35f; p.Bunt = .7f; break;
                case ManagerPhilosophy.Trust:
                    p.Platoon = .65f; p.BenchUse = .63f; p.StarterPatience = 1.18f; p.BullpenAggression = .78f; p.FormWeight = .72f; p.Rest = .8f; break;
                case ManagerPhilosophy.SmallBall:
                    p.Platoon = 1.12f; p.BenchUse = 1.3f; p.Steal = 1.8f; p.Bunt = 1.85f; p.Power = .7f; p.BullpenAggression = 1.18f; break;
                case ManagerPhilosophy.Power:
                    p.Platoon = 1.12f; p.BenchUse = .9f; p.Steal = .66f; p.Bunt = .38f; p.Power = 1.48f; p.StarterPatience = 1.05f; break;
                case ManagerPhilosophy.Development:
                    p.RotationSize = 6; p.Rest = 1.55f; p.Youth = 1f; p.StarterPatience = .83f; p.BenchUse = 1.1f; p.FormWeight = .75f; break;
            }
            return p;
        }

        // Evaluation quality determines stable scouting error, not the player's actual ability.
        public static float EvaluationBias(ManagerPlan plan, PlayerData p, int year)
        {
            int seed = unchecked(GameRandom.StableHash(plan.ManagerName ?? "") * 31 + GameRandom.StableHash(p.Name ?? "") + year * 53);
            var random = new GameRandom(seed);
            float error = Clip(10f - (plan.Evaluation - 45) * .14f, 2f, 12f);
            return ((float)random.NextDouble() * 2f - 1f) * error;
        }

        public static float PlatoonFit(ManagerPlan plan, PlayerData hitter, PlayerData pitcher)
            => pitcher == null ? 0f : (hitter.BatSide == "양" || hitter.BatSide != pitcher.ThrowHand ? 2.3f : -1.2f) * plan.Platoon;

        public static float StealChance(ManagerPlan plan, PlayerData runner, PlayerData pitcher, int inning, int lead, int outs)
        {
            if (inning >= 7 && Math.Abs(lead) >= 5) return 0f;
            float chance = (.009f + Math.Max(0, runner.Athleticism - 58) * .00135f) * plan.Steal;
            if (outs == 2) chance *= .68f;
            if (inning >= 7 && Math.Abs(lead) <= 1) chance *= 1.22f;
            if (lead <= -3) chance *= .45f;
            float success = StealSuccess(runner, pitcher);
            if (success < .65f) chance *= plan.Tactics >= 72 ? .35f : .62f;
            return Clip(chance, 0f, .10f);
        }
        public static float StealSuccess(PlayerData runner, PlayerData pitcher)
            => Clip(.66f + (runner.Athleticism - 60) * .006f - (pitcher.Control - 65) * .0015f + PlayerSkillRules.StealBonus(runner), .45f, .88f);
    }
}
