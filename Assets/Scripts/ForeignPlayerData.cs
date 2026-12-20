using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    [Serializable]
    public sealed class ForeignPlayerCandidate
    {
        public PlayerData Player;
        public string SourceLeague;
        public bool IsAsianQuota;
        public int AskingTotalUsd;
        public int ObservationLevel;
        public int ScoutSeed;

        public string QuotaLabel => IsAsianQuota ? "아시아" : "일반";
    }

    public enum OverseasRegion { NorthAmerica, LatinAmerica, EastAsia, Oceania }
    public sealed class OverseasMission
    {
        public DateTime Date;
        public OverseasRegion Region;
        public int Found;
        public float CostEok;
    }

    [Serializable]
    public sealed class ForeignPlayerMarket
    {
        public const int RegularNewContractCapUsd = 1000000;
        public const int RegularTeamCapUsd = 4000000;
        public const int RenewalIncreaseUsd = 100000;
        public const int AsianQuotaNewContractCapUsd = 200000;
        public const int PrototypeExchangeRateKrwPerUsd = 1400;

        public readonly List<ForeignPlayerCandidate> Candidates = new();
        private int _generation;
        public List<OverseasMission> Missions = new();
        public static string RegionLabel(OverseasRegion region) => region switch
        {
            OverseasRegion.NorthAmerica => "북미", OverseasRegion.LatinAmerica => "중남미",
            OverseasRegion.EastAsia => "동아시아", _ => "오세아니아"
        };
        public static float MissionCost(OverseasRegion region) => region == OverseasRegion.EastAsia ? .6f : .9f;

        public string Dispatch(GameSession s, OverseasRegion region)
        {
            var date=s.Calendar.CurrentDate;
            if(!Enum.IsDefined(typeof(OverseasRegion),region)) return "잘못된 지역입니다.";
            if(s.Staff.GetByRole(StaffRole.ScoutingDirector)==null) return "스카우트팀장 공석입니다.";
            if(Missions.Any(m=>m.Date.Year==date.Year && m.Date.Month==date.Month && m.Region==region)) return "이번 달 해당 지역 파견 완료";
            if(Candidates.Count>=40) return "후보 풀 최대 40명";
            float cost=MissionCost(region);
            if(!s.Finance.TrySpend(cost,date,BudgetCategory.Recruitment,"해외 스카우트 파견: "+RegionLabel(region))) return "파견비 부족";
            int seed=unchecked(20270401+date.Year*97+date.Month*113+(int)region*199);
            var rng=new Random(seed);
            bool asian=region==OverseasRegion.EastAsia || region==OverseasRegion.Oceania;
            string[][] first={new[]{"Aiden","Mason","Carter","Logan"},new[]{"Mateo","Rafael","Joaquin","Emilio"},new[]{"Haruki","Ren","Wei","Yu"},new[]{"Lachlan","Angus","Callum","Finn"}};
            string[][] last={new[]{"Hale","Mercer","Bishop","West"},new[]{"Vega","Mora","Solis","Reyes"},new[]{"Akiyama","Mori","Lin","Tsai"},new[]{"Hughes","Fletcher","Reed","Baxter"}};
            var names=new HashSet<string>(Candidates.Select(c=>c.Player.Name).Concat(s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster)).Select(p=>p.Name)));
            int found=0;
            for(int i=0;i<4 && Candidates.Count<40;i++)
            {
                int k=(int)region;
                string name=first[k][i]+" "+last[k][(i+date.Month+date.Year)%4];
                if(!names.Add(name)) continue;
                string nation=region==OverseasRegion.NorthAmerica?"미국":region==OverseasRegion.LatinAmerica?(i%2==0?"도미니카공화국":"베네수엘라"):region==OverseasRegion.EastAsia?(i<2?"일본":"대만"):"호주";
                string league=region==OverseasRegion.NorthAmerica?(i<2?"AAA":"AA"):region==OverseasRegion.LatinAmerica?"중남미 윈터리그":region==OverseasRegion.EastAsia?(i<2?"NPB 2군":"CPBL"):"ABL";
                var player=CreateForeignPlayer(rng,name,nation,i%2==0,asian,i+30);
                Candidates.Add(new ForeignPlayerCandidate {Player=player,SourceLeague=league,IsAsianQuota=asian,AskingTotalUsd=rng.Next(asian?100:500,asian?201:1001)*1000,ObservationLevel=1,ScoutSeed=seed+i*431});
                found++;
            }
            Missions.Add(new OverseasMission {Date=date,Region=region,Found=found,CostEok=cost});
            return null;
        }

        public ForeignPlayerMarket()
        {
            Generate(20270401);
        }

        public static float UsdToEok(int usd)
        {
            return (float)(usd * (double)PrototypeExchangeRateKrwPerUsd / 100000000d);
        }

        public void Refresh()
        {
            _generation++;
            Candidates.Clear();
            Generate(20270401 + _generation * 113);
        }

        // Keep previously scouted players and create new fictional names for fresh candidates.
        public void Restock(ISet<string> unavailableNames)
        {
            var names = new HashSet<string>(unavailableNames.Concat(Candidates.Select(c => c.Player.Name)));
            int count = Candidates.Count;
            _generation++;
            Generate(20270401 + _generation * 113);
            string[] western = { "James", "Cole", "Luke", "Dylan", "Adrian", "Owen", "Miles", "Nathan", "Cody", "Bryce", "Derek", "Wes" };
            string[] latin = { "Miguel", "Rafael", "Javier", "Alex", "Andres", "Emilio", "Jose", "Cristian", "Daniel", "Pablo", "Jorge", "Felix" };
            string[] japan = { "Haruto", "Riku", "Yuto", "Daiki", "Kenta", "Sho", "Takumi", "Sora", "Yuki", "Hiro", "Ren", "Ryo" };
            string[] taiwan = { "Yu-Ting", "Chih-Hao", "Wei-Lun", "Cheng-Han", "Chun-Wei", "Po-Yu", "Tzu-Chieh", "Chia-Hao", "Kuan-Yu", "Cheng-Yu", "Hung-Yu", "Yu-Hsuan" };
            for (int i = count; i < Candidates.Count;)
            {
                var p = Candidates[i].Player;
                string surname = p.Name.Substring(p.Name.IndexOf(' ') + 1);
                var first = p.Nationality == "일본" ? japan : p.Nationality == "대만" ? taiwan :
                    p.Nationality == "미국" || p.Nationality == "호주" ? western : latin;
                bool unique = false;
                for (int k = 0; k < first.Length; k++)
                {
                    string suggestion = first[(_generation * 3 + i + k) % first.Length] + " " + surname;
                    if (!names.Add(suggestion)) continue;
                    p.Name = suggestion; unique = true; break;
                }
                if (!unique || Candidates.Take(i).Count(x => x.IsAsianQuota == Candidates[i].IsAsianQuota) >= (Candidates[i].IsAsianQuota ? 10 : 20)) Candidates.RemoveAt(i); else i++;
            }
        }

        public void Remove(ForeignPlayerCandidate candidate)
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

        public int GetNegotiatedTotalUsd(ForeignPlayerCandidate candidate, int negotiation)
        {
            float discount = (negotiation - 50) * 0.001f;
            if (discount < 0f) discount = 0f;
            if (discount > 0.05f) discount = 0.05f;

            int value = (int)Math.Round(candidate.AskingTotalUsd * (1f - discount) / 1000f) * 1000;
            int cap = candidate.IsAsianQuota ? AsianQuotaNewContractCapUsd : RegularNewContractCapUsd;
            if (value > cap) value = cap;
            return value;
        }

        // The market switches to next season once the December contracts expire.
        public static int ContractSeason(DateTime date) => date.Month == 12 ? date.Year + 1 : date.Year;
        public static int EokToUsd(float amount) => (int)Math.Min(int.MaxValue, Math.Max(0d,
            Math.Round(amount * 100000000d / PrototypeExchangeRateKrwPerUsd)));
        public static int ContractUsd(PlayerData p, int year)
        {
            if (p.SalaryEffectiveSeason > year)
                return EokToUsd(p.PriorSeasonSalaryEok);
            if (p.RenewalPendingSeason == year)
                return EokToUsd(RosterManagement.AskingSalary(p, year));
            return p.ForeignContractTotalUsd > 0 ? p.ForeignContractTotalUsd : EokToUsd(p.SalaryEok);
        }
        public static int AsianRenewalLimit(PlayerData p) => EokToUsd(p.SalaryEok) + RenewalIncreaseUsd;
        public static float AsianRenewalMaxEok(PlayerData p) =>
            (float)(Math.Floor(UsdToEok(AsianRenewalLimit(p)) * 100d + .0001d) / 100d);
        private static IEnumerable<PlayerData> ForeignPlayers(RosterData roster, bool asian) =>
            RosterManagement.Players(roster).Where(p => p.IsForeignPlayer && p.IsAsianQuota == asian && !p.Retired);
        private static int RegularAllowance(PlayerData p, int year) =>
            RenewalIncreaseUsd * (p.ForeignRenewals + (p.RenewalPendingSeason == year ? 1 : 0));
        public static int UsedUsd(RosterData roster, int year, bool asian) =>
            ForeignPlayers(roster, asian).Sum(p => ContractUsd(p, year)) +
            (roster.ForeignReleasedSeason == year ? (asian ? roster.ForeignReleasedAsianUsd : roster.ForeignReleasedRegularUsd) : 0);
        public static int LimitUsd(RosterData roster, int year, bool asian)
        {
            if (asian) return Math.Max(AsianQuotaNewContractCapUsd, ForeignPlayers(roster, true)
                .Select(p => p.RenewalPendingSeason == year ? AsianRenewalLimit(p) : p.ForeignAsianRenewalLimitUsd).DefaultIfEmpty(0).Max());
            return RegularTeamCapUsd + ForeignPlayers(roster, false).Sum(p => RegularAllowance(p, year)) +
                (roster.ForeignReleasedSeason == year ? roster.ForeignReleasedRegularAllowanceUsd : 0);
        }
        public static void RecordRelease(RosterData roster, PlayerData p, DateTime date)
        {
            if (!p.IsForeignPlayer || p.RenewalPendingSeason > 0) return;
            int year = ContractSeason(date);
            if (roster.ForeignReleasedSeason != year)
            {
                roster.ForeignReleasedSeason = year;
                roster.ForeignReleasedRegularUsd = roster.ForeignReleasedRegularAllowanceUsd = roster.ForeignReleasedAsianUsd = 0;
            }
            if (p.IsAsianQuota) roster.ForeignReleasedAsianUsd += ContractUsd(p, year);
            else
            {
                roster.ForeignReleasedRegularUsd += ContractUsd(p, year);
                roster.ForeignReleasedRegularAllowanceUsd += RegularAllowance(p, year);
            }
        }

        public bool CanSign(ForeignPlayerCandidate candidate, RosterData roster, out string message) =>
            CanSign(candidate, roster, LeagueEconomy.BaseYear, candidate?.AskingTotalUsd ?? 0, out message);

        public bool CanSign(ForeignPlayerCandidate candidate, RosterData roster, int year, int totalUsd, out string message)
        {
            if (candidate == null || !Candidates.Contains(candidate) || candidate.Player.Retired)
            { message = "시장에 없는 선수입니다."; return false; }
            if (candidate.IsAsianQuota)
            {
                if (roster.GetAsianQuotaCount() >= 1)
                {
                    message = "아시아쿼터는 이미 1명을 보유하고 있습니다.";
                    return false;
                }

                if (totalUsd <= 0 || totalUsd > AsianQuotaNewContractCapUsd)
                {
                    message = "아시아쿼터 신규 계약 총액 상한을 초과합니다.";
                    return false;
                }

                if (UsedUsd(roster, year, true) + totalUsd > LimitUsd(roster, year, true))
                { message = "아시아쿼터 계약비용 잔여 한도가 부족합니다."; return false; }
                message = "아시아쿼터 등록 가능";
                return true;
            }

            if (roster.GetRegularForeignCount() >= 3)
            {
                message = "일반 외국인 선수 3슬롯이 모두 차 있습니다.";
                return false;
            }

            if (candidate.Player.IsPitcher && roster.GetRegularForeignPitcherCount() >= 2)
            {
                message = "일반 외국인 투수는 최대 2명까지만 보유할 수 있습니다.";
                return false;
            }

            if (totalUsd <= 0 || totalUsd > RegularNewContractCapUsd)
            {
                message = "신규 일반 외국인 선수 계약 총액 상한을 초과합니다.";
                return false;
            }

            int excess = UsedUsd(roster, year, false) + totalUsd - LimitUsd(roster, year, false);
            message = excess > 0 ? "등록 가능 · 샐러리캡 $" + excess.ToString("N0") + " 초과 (제재금 발생)" : "일반 외국인 슬롯 등록 가능";
            return true;
        }

        public string GetVisibleSummary(ForeignPlayerCandidate candidate, int scoutEvaluation)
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

        public string GetDetailedReport(ForeignPlayerCandidate candidate, int scoutEvaluation)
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
                    "\n구종  " + p.PitchSkillText;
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

            return "[스카우팅 평가]\n" + abilities +
                   "\n\n평가 신뢰도: " + GetConfidence(candidate, scoutEvaluation) +
                   "\n멘탈: " + EstimateTrait(candidate, p.Mental, scoutEvaluation, 9) +
                   "\n내구성: " + EstimateTrait(candidate, p.Durability, scoutEvaluation, 10) +
                   "\n적응력: " + EstimateTrait(candidate, p.Adaptability, scoutEvaluation, 11) +
                   "\n일관성: " + EstimateTrait(candidate, p.Consistency, scoutEvaluation, 12) +
                   "\n\n※ 해외리그 성적과 환경 차이 때문에 평가가 빗나갈 수 있습니다. 추가 관찰로 오차가 감소합니다.";
        }

        private string GetConfidence(ForeignPlayerCandidate candidate, int scoutEvaluation)
        {
            int score = scoutEvaluation + candidate.ObservationLevel * 12;
            if (score >= 100) return "매우 높음";
            if (score >= 84) return "높음";
            if (score >= 68) return "보통";
            return "낮음";
        }

        private string EstimateTrait(ForeignPlayerCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int estimate = Estimate(candidate, actual, scoutEvaluation, slot);
            if (estimate >= 82) return "매우 좋음";
            if (estimate >= 70) return "좋은 편";
            if (estimate >= 58) return "보통";
            if (estimate >= 46) return "다소 낮음";
            return "낮음";
        }

        private string EstimateGrade(ForeignPlayerCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            return candidate.Player.GetGrade(Estimate(candidate, actual, scoutEvaluation, slot));
        }

        private int Estimate(ForeignPlayerCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int error = 13 - (scoutEvaluation - 45) / 6 - candidate.ObservationLevel * 4;
            if (error < 2) error = 2;
            if (error > 14) error = 14;

            var rng = new Random(candidate.ScoutSeed + slot * 157 + candidate.ObservationLevel * 1009);
            int estimate = actual + rng.Next(-error, error + 1);
            if (estimate < 35) estimate = 35;
            if (estimate > 97) estimate = 97;
            return estimate;
        }

        private void Generate(int seed)
        {
            var rng = new Random(seed);

            string[] regularNames =
            {
                "Ethan Miller", "Marco Rivera", "Tyler Brooks", "Luis Castillo",
                "Jordan Hayes", "Carlos Mendez", "Ryan Walker", "Diego Santos",
                "Noah Bennett", "Victor Ramirez", "Logan Price", "Mateo Cruz"
            };
            string[] regularNations =
            {
                "미국", "도미니카공화국", "미국", "베네수엘라",
                "미국", "도미니카공화국", "미국", "베네수엘라",
                "미국", "도미니카공화국", "미국", "쿠바"
            };
            string[] regularLeagues = { "AAA", "AAA", "AA", "멕시칸리그", "AAA", "AAA", "AA", "멕시칸리그", "AAA", "AAA", "AA", "독립리그" };

            for (int i = 0; i < 12; i++)
            {
                bool pitcher = i < 6;
                var p = CreateForeignPlayer(rng, regularNames[i], regularNations[i], pitcher, false, i);
                int asking = rng.Next(650, 1001) * 1000;

                Candidates.Add(new ForeignPlayerCandidate
                {
                    Player = p,
                    SourceLeague = regularLeagues[i],
                    IsAsianQuota = false,
                    AskingTotalUsd = asking,
                    ObservationLevel = 0,
                    ScoutSeed = seed + i * 431
                });
            }

            string[] asiaNames =
            {
                "Sota Nakamura", "Kaito Ishikawa", "Ren Takahashi",
                "Wei-Chen Lin", "Yu-Hao Chen", "Jack Wilson"
            };
            string[] asiaNations = { "일본", "일본", "일본", "대만", "대만", "호주" };
            string[] asiaLeagues = { "NPB", "NPB 2군", "일본 독립리그", "CPBL", "CPBL", "ABL" };

            for (int i = 0; i < 6; i++)
            {
                bool pitcher = i < 3 || i == 5;
                var p = CreateForeignPlayer(rng, asiaNames[i], asiaNations[i], pitcher, true, i + 20);
                int asking = rng.Next(120, 201) * 1000;

                Candidates.Add(new ForeignPlayerCandidate
                {
                    Player = p,
                    SourceLeague = asiaLeagues[i],
                    IsAsianQuota = true,
                    AskingTotalUsd = asking,
                    ObservationLevel = 0,
                    ScoutSeed = seed + 7000 + i * 503
                });
            }
        }

        private PlayerData CreateForeignPlayer(Random rng, string name, string nationality, bool pitcher, bool asian, int index)
        {
            int min = asian ? 60 : 68;
            int max = asian ? 86 : 94;

            var p = new PlayerData
            {
                Name = name,
                Nationality = nationality,
                Age = rng.Next(asian ? 23 : 25, asian ? 34 : 35),
                Type = pitcher ? PlayerType.Pitcher : PlayerType.Batter,
                ThrowHand = rng.NextDouble() < 0.72 ? "우" : "좌",
                BatSide = rng.NextDouble() < 0.50 ? "우" : "좌",
                Mental = rng.Next(58, 92),
                Durability = rng.Next(48, 94),
                Recovery = rng.Next(50, 94),
                Professionalism = rng.Next(48, 94),
                Growth = rng.Next(asian ? 52 : 45, 91),
                Consistency = rng.Next(50, 94),
                Clutch = rng.Next(48, 92),
                Teamwork = rng.Next(50, 92),
                Adaptability = rng.Next(44, 94),
                IsForeignPlayer = true,
                IsAsianQuota = asian
            };

            string[] pitches = { "슬라이더", "커브", "체인지업", "스플리터", "커터", "투심" };
            string[] hitterPos = { "1B", "2B", "3B", "SS", "LF", "CF", "RF", "C" };

            if (pitcher)
            {
                p.PrimaryPosition = index % 4 == 0 ? "RP" : "SP";
                p.Stuff = rng.Next(min, max + 1);
                p.Control = rng.Next(min - 5, max);
                p.Velocity = rng.Next(min - 3, max + 1);
                p.Stamina = p.PrimaryPosition == "SP" ? rng.Next(min, max + 1) : rng.Next(min - 8, max - 1);
                p.PitchSkills.Add("포심 " + p.GetGrade(Clamp(p.Stuff + rng.Next(-3, 8))));
                p.PitchSkills.Add(pitches[index % pitches.Length] + " " + p.GetGrade(Clamp(p.Stuff + rng.Next(-7, 7))));
                p.PitchSkills.Add(pitches[(index + 2) % pitches.Length] + " " + p.GetGrade(Clamp(p.Stuff + rng.Next(-10, 5))));
                p.PositionSkills.Add(p.PrimaryPosition + " A");
            }
            else
            {
                string pos = hitterPos[index % hitterPos.Length];
                p.PrimaryPosition = pos;
                p.Contact = rng.Next(min, max + 1);
                p.Power = rng.Next(min - 4, max + 1);
                p.Discipline = rng.Next(min - 5, max);
                p.Athleticism = rng.Next(min - 5, max + 1);
                p.PositionSkills.Add(pos + " A");

                if (pos == "LF") p.PositionSkills.Add("RF B");
                else if (pos == "CF") p.PositionSkills.Add("RF B");
                else if (pos == "SS") p.PositionSkills.Add("2B B");
                else if (pos == "3B") p.PositionSkills.Add("1B B");
            }

            return p;
        }

        private static int Clamp(int value)
        {
            if (value < 35) return 35;
            if (value > 97) return 97;
            return value;
        }
    }
}
