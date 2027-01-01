using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    [Serializable]
    public sealed class TryoutCandidate
    {
        public PlayerData Player;
        public string Source;
        public float AskingSalaryEok;
        public int ObservationLevel;
        public int ScoutSeed;
    }

    [Serializable]
    public sealed class TryoutMarket
    {
        public readonly List<TryoutCandidate> Candidates = new();
        private int _generation;
        public PlayerSupply Supply = new();

        public TryoutMarket()
        {
            Generate(20270311);
        }

        public void Refresh(int year = LeagueEconomy.BaseYear)
        {
            _generation++;
            Candidates.RemoveAll(c => c.Source != "구단 방출" && !PlayerSupply.IsSupply(c.Source));
            Generate(20270311 + _generation * 97, year);
        }

        // Add a fresh scouting batch without deleting candidates the owner has observed.
        public void Restock(ISet<string> unavailableNames, int year = LeagueEconomy.BaseYear)
        {
            _generation++;
            Generate(20270311 + _generation * 97, year, unavailableNames);
        }

        public void RegisterReleased(PlayerData player, float previousSalary, int year = LeagueEconomy.BaseYear)
        {
            if (player == null || player.Retired || player.IsForeignPlayer || Candidates.Exists(c => c.Player == player)) return;
            Candidates.Add(new TryoutCandidate
            {
                Player = player, Source = "구단 방출", AskingSalaryEok = Math.Max(LeagueEconomy.MinimumDomesticSalary(year), (float)Math.Round(previousSalary * 0.70f, 2)),
                ObservationLevel = 2, ScoutSeed = unchecked(GameRandom.StableHash(player.Name) + player.JerseyNumber * 337)
            });
        }

        public void Remove(TryoutCandidate candidate)
        {
            Candidates.Remove(candidate);
        }

        public string GetScoutQualityLabel(int scoutEvaluation)
        {
            if (scoutEvaluation >= 88) return "매우 높음";
            if (scoutEvaluation >= 78) return "높음";
            if (scoutEvaluation >= 68) return "보통 이상";
            if (scoutEvaluation >= 58) return "보통";
            return "낮음";
        }

        public float GetNegotiatedSalary(TryoutCandidate candidate, int negotiation, int year = LeagueEconomy.BaseYear)
        {
            float discount = (negotiation - 50) * 0.0015f;
            if (discount < 0f) discount = 0f;
            if (discount > 0.08f) discount = 0.08f;
            return Math.Max(LeagueEconomy.MinimumDomesticSalary(year), (float)Math.Round(candidate.AskingSalaryEok * (1f - discount), 2));
        }

        public string GetVisibleSummary(TryoutCandidate candidate, int scoutEvaluation)
        {
            var p = candidate.Player;
            if (p.IsPitcher)
            {
                return "구위 " + EstimateGrade(candidate, p.Stuff, scoutEvaluation, 0) +
                       "  제구 " + EstimateGrade(candidate, p.Control, scoutEvaluation, 1) +
                       "  구속 " + EstimateGrade(candidate, p.Velocity, scoutEvaluation, 2) +
                       "  체력 " + EstimateGrade(candidate, p.Stamina, scoutEvaluation, 3);
            }

            return "컨택 " + EstimateGrade(candidate, p.Contact, scoutEvaluation, 0) +
                   "  파워 " + EstimateGrade(candidate, p.Power, scoutEvaluation, 1) +
                   "  선구 " + EstimateGrade(candidate, p.Discipline, scoutEvaluation, 2) +
                   "  운동 " + EstimateGrade(candidate, p.Athleticism, scoutEvaluation, 3);
        }

        public ScoutStarRating StarRating(TryoutCandidate candidate, int scoutEvaluation)
        {
            var p=candidate.Player;
            var values=ScoutingStars.CoreValues(p);
            int current=(int)Math.Round(values.Select((v,i)=>Estimate(candidate,v,scoutEvaluation,i)).Average());
            var potential=ScoutingStars.EstimateRating(p,scoutEvaluation,candidate.ObservationLevel,candidate.ScoutSeed).Potential;
            return new ScoutStarRating(ScoutingStars.Tier(current),potential);
        }

        public string GetDetailedReport(TryoutCandidate candidate, int scoutEvaluation)
        {
            var p = candidate.Player;
            string abilities;

            if (p.IsPitcher)
            {
                abilities =
                    "구위 " + EstimateGrade(candidate, p.Stuff, scoutEvaluation, 0) +
                    "     제구 " + EstimateGrade(candidate, p.Control, scoutEvaluation, 1) +
                    "     구속 " + EstimateGrade(candidate, p.Velocity, scoutEvaluation, 2) +
                    "     체력 " + EstimateGrade(candidate, p.Stamina, scoutEvaluation, 3) +
                    "\n관찰 구종  " + p.PitchSkillText;
            }
            else
            {
                abilities =
                    "컨택 " + EstimateGrade(candidate, p.Contact, scoutEvaluation, 0) +
                    "     파워 " + EstimateGrade(candidate, p.Power, scoutEvaluation, 1) +
                    "     선구안 " + EstimateGrade(candidate, p.Discipline, scoutEvaluation, 2) +
                    "     운동능력 " + EstimateGrade(candidate, p.Athleticism, scoutEvaluation, 3) +
                    "\n수비 적성  " + p.PositionSkillText;
            }

            return "[스카우팅 평가]\n" + abilities + "\n특수능력: " + p.SpecialSkillText + "\n\n평가 신뢰도: " +
                GetCandidateConfidence(candidate, scoutEvaluation) + "\n" + ObservationTraits(candidate, scoutEvaluation);
        }

        public string ObservationTraits(TryoutCandidate candidate, int scoutEvaluation)
        {
            var p=candidate.Player;
            return "멘탈 추정: " + EstimateMental(candidate, scoutEvaluation) +
                   "\n성장 여지: " + EstimateTrait(candidate, p.Growth, scoutEvaluation, 11) +
                   "\n내구성: " + EstimateTrait(candidate, p.Durability, scoutEvaluation, 12) +
                   "\n프로의식: " + EstimateTrait(candidate, p.Professionalism, scoutEvaluation, 13) +
                   "\n\n※ 트라이아웃 평가는 실제 능력과 차이가 날 수 있습니다. 추가 관찰 또는 우수한 스카우트팀장이 오차를 줄입니다.";
        }

        public string GetCandidateConfidence(TryoutCandidate candidate, int scoutEvaluation)
        {
            int score = scoutEvaluation + candidate.ObservationLevel * 12;
            if (score >= 100) return "매우 높음";
            if (score >= 84) return "높음";
            if (score >= 68) return "보통";
            return "낮음";
        }

        private string EstimateMental(TryoutCandidate candidate, int scoutEvaluation)
        {
            int estimate = Estimate(candidate, candidate.Player.Mental, scoutEvaluation, 9);
            if (estimate >= 82) return "강한 편";
            if (estimate >= 68) return "안정적";
            if (estimate >= 55) return "평범";
            return "불안정";
        }

        private string EstimateTrait(TryoutCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int estimate = Estimate(candidate, actual, scoutEvaluation, slot);
            if (estimate >= 82) return "매우 좋음";
            if (estimate >= 70) return "좋은 편";
            if (estimate >= 58) return "보통";
            if (estimate >= 46) return "다소 낮음";
            return "낮음";
        }

        private string EstimateGrade(TryoutCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int estimate = Estimate(candidate, actual, scoutEvaluation, slot);
            return candidate.Player.GetGrade(estimate);
        }

        private int Estimate(TryoutCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int error = 16 - (scoutEvaluation - 45) / 5 - candidate.ObservationLevel * 4;
            if (error < 2) error = 2;
            if (error > 16) error = 16;

            var rng = new Random(candidate.ScoutSeed + slot * 131 + candidate.ObservationLevel * 997);
            int noise = rng.Next(-error, error + 1);
            int estimate = actual + noise;

            if (estimate < 35) estimate = 35;
            if (estimate > 95) estimate = 95;
            return estimate;
        }

        // Independent-league emergency replacements are ordinary low-talent,
        // one-year players, not a hidden pool of free stars.
        public PlayerData CreateEmergencyPlayer(string role, int clubId, DateTime date, ISet<string> reserved)
        {
            int seed = unchecked(20270311 + (++_generation * 97) + clubId * 7919 + date.Year * 31 + date.DayOfYear);
            var random = new Random(seed);
            var names = new GameRandom(unchecked(seed * 397 + 11273));
            bool pitcher = role == "SP" || role == "RP" || role == "CP";
            var p = new PlayerData {
                Name = KoreanNamePool.NextUnique(names, reserved), Age = random.Next(22, 32),
                Type = pitcher ? PlayerType.Pitcher : PlayerType.Batter, PrimaryPosition = role, Nationality = "한국",
                MilitaryState = MilitaryDuty.Completed, PotentialOverall = 60,
                ThrowHand = random.NextDouble() < .75 ? "우" : "좌", BatSide = random.NextDouble() < .6 ? "우" : "좌",
                Contact = random.Next(43, 59), Power = random.Next(40, 59), Discipline = random.Next(43, 59),
                Athleticism = random.Next(45, 61), Stuff = random.Next(43, 60), Control = random.Next(43, 60),
                Velocity = random.Next(43, 60), Stamina = role == "SP" ? random.Next(50, 66) : random.Next(40, 55),
                Mental = 55, Durability = 65, Recovery = 60, Professionalism = 65, Growth = 48,
                Consistency = 55, Clutch = 55, Teamwork = 65, Adaptability = 60,
                ContractYears = 1, SalaryEok = LeagueEconomy.MinimumDomesticSalary(date.Year)
            };
            reserved.Add(p.Name);
            p.PositionSkills.Add(role + " A");
            if (pitcher) { p.PitchSkills.Add("포심 C"); p.PitchSkills.Add("슬라이더 C"); }
            AppearanceRules.Ensure(p, seed);
            return p;
        }

        private void Generate(int seed, int year = LeagueEconomy.BaseYear,ISet<string> unavailableNames=null)
        {
            var rng = new Random(seed);
            var nameRng=new GameRandom(unchecked(seed*397+11273));
            var reserved=new HashSet<string>(Candidates.Select(c=>c.Player.Name));
            if(unavailableNames!=null)reserved.UnionWith(unavailableNames);
            string[] sources = { "아마추어 출신", "방출 선수", "독립리그", "군 전역", "해외리그 복귀" };
            string[] hitterPos = { "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF" };
            string[] secondary = { "1B", "3B", "SS", "2B", "3B", "RF", "LF", "CF" };
            string[] pitches = { "슬라이더", "커브", "체인지업", "포크", "투심", "커터", "스플리터" };

            for (int i = 0; i < 14; i++)
            {
                bool pitcher = i < 7;
                bool hiddenGem = rng.NextDouble() < 0.10;
                int baseMin = hiddenGem ? 62 : 43;
                int baseMax = hiddenGem ? 86 : 72;

                var p = new PlayerData
                {
                    JerseyNumber = 0,
                    Name = KoreanNamePool.NextUnique(nameRng,reserved),
                    Age = rng.Next(19, 34),
                    Type = pitcher ? PlayerType.Pitcher : PlayerType.Batter,
                    ThrowHand = rng.NextDouble() < 0.72 ? "우" : "좌",
                    BatSide = rng.NextDouble() < 0.48 ? "우" : "좌",
                    SalaryEok = 0f,
                    ContractYears = 1,
                    Mental = rng.Next(48, 87),
                    Durability = rng.Next(40, 91),
                    Recovery = rng.Next(42, 91),
                    Professionalism = rng.Next(38, 92),
                    Growth = rng.Next(45, hiddenGem ? 96 : 86),
                    Consistency = rng.Next(42, 89),
                    Clutch = rng.Next(40, 89),
                    Teamwork = rng.Next(42, 90),
                    Adaptability = rng.Next(44, 92)
                };

                if (pitcher)
                {
                    p.PrimaryPosition = i < 3 ? "SP" : i == 6 ? "CP" : "RP";
                    p.Stuff = rng.Next(baseMin, baseMax + 1);
                    p.Control = rng.Next(baseMin - 4, baseMax);
                    p.Velocity = rng.Next(baseMin - 3, baseMax + 1);
                    p.Stamina = p.PrimaryPosition == "SP" ? rng.Next(baseMin, baseMax + 1) : rng.Next(baseMin - 7, baseMax - 2);
                    p.PitchSkills.Add("포심 " + p.GetGrade(Clamp(p.Stuff + rng.Next(-5, 7))));
                    p.PitchSkills.Add(pitches[(i + 1) % pitches.Length] + " " + p.GetGrade(Clamp(p.Stuff + rng.Next(-10, 6))));
                    if (p.PrimaryPosition == "SP")
                        p.PitchSkills.Add(pitches[(i + 3) % pitches.Length] + " " + p.GetGrade(Clamp(p.Stuff + rng.Next(-12, 5))));
                    p.PositionSkills.Add(p.PrimaryPosition + " A");
                }
                else
                {
                    int pi = (i - 7) % hitterPos.Length;
                    p.PrimaryPosition = hitterPos[pi];
                    p.Contact = rng.Next(baseMin, baseMax + 1);
                    p.Power = rng.Next(baseMin - 5, baseMax + 1);
                    p.Discipline = rng.Next(baseMin - 6, baseMax);
                    p.Athleticism = rng.Next(baseMin - 4, baseMax + 1);
                    p.PositionSkills.Add(p.PrimaryPosition + " A");
                    if (secondary[pi] != p.PrimaryPosition)
                        p.PositionSkills.Add(secondary[pi] + " " + p.GetGrade(rng.Next(52, 78)));
                }

                PlayerSkillRules.Assign(p);
                AppearanceRules.Ensure(p, unchecked(seed * 31 + i));
                float ask = (float)Math.Round((0.30 + rng.NextDouble() * (hiddenGem ? 1.20 : 0.70)) * LeagueEconomy.SalaryIndex(year), 2);

                Candidates.Add(new TryoutCandidate
                {
                    Player = p,
                    Source = sources[(i + seed) % sources.Length],
                    AskingSalaryEok = Math.Max(LeagueEconomy.MinimumDomesticSalary(year), ask),
                    ObservationLevel = 0,
                    ScoutSeed = seed + i * 337
                });
            }
        }

        private static int Clamp(int value)
        {
            if (value < 35) return 35;
            if (value > 95) return 95;
            return value;
        }
    }
}


