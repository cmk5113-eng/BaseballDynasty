using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum WatchedPlayerAction { None, Trade, TryoutContract, ForeignContract, FANegotiation, Renewal, DraftContract }

    public sealed class ScoutTarget
    {
        public PlayerData Player;
        public string Source;
        public int Market;
        public OverseasCase Overseas;
        public RetirementRecord Retirement;
        public string SearchTerms;
    }

    public sealed class ScoutReport
    {
        public PlayerData Player;
        public DateTime Date;
        public string Source, Scout, Analyst, Current, Potential, Tools, Traits, Confidence;
        public int Depth, Seed;
        public float CostEok;
    }

    // Reports are dated snapshots, not live access to hidden attributes.
    public sealed class ScoutingData
    {
        public readonly List<ScoutReport> Reports = new();
        public readonly List<PlayerData> Watchlist = new();
        public const int MaxWatchlist = 50;
        public const int RefreshDays = 90;
        public const int OverseasMarket = 8;
        public const int RetiredMarket = 9;
        public static readonly string[] Markets = { "우리 구단", "상대 구단", "드래프트", "FA", "외국인", "트라이아웃", "관심 선수", "전체", "해외 진출", "은퇴 선수" };

        public static int FieldEvaluation(GameSession s)
        {
            var scout = s.Staff.GetByRole(StaffRole.ScoutingDirector);
            var analyst = s.Staff.GetByRole(StaffRole.AnalyticsDirector);
            var date = s.Calendar.CurrentDate;
            int support = analyst == null ? 0 : Math.Max(0, (analyst.DataAnalysis - 50) / 8);
            return Math.Max(1, Math.Min(100, (scout?.PlayerEvaluation ?? 45) + s.Facilities.ScoutingBonus(date)
                + support + s.Facilities.AnalyticsEvaluation(date) + s.Owner.NetworkBonus));
        }
        public static int MonthlyCapacity(GameSession s)
        {
            var scout = s.Staff.GetByRole(StaffRole.ScoutingDirector);
            return 2 + (scout?.Leadership ?? 40) / 25 + s.Facilities.LevelAt(FacilityKind.Scouting, s.Calendar.CurrentDate) - 1;
        }
        public int Used(DateTime date) => Reports.Count(r => r.Date.Year == date.Year && r.Date.Month == date.Month);
        public ScoutReport Latest(PlayerData p) => Reports.LastOrDefault(r => ReferenceEquals(r.Player, p));
        public bool IsWatched(PlayerData p) => Watchlist.Contains(p);
        public bool ToggleWatch(PlayerData p)
        {
            if (p == null) return false;
            if (Watchlist.Remove(p)) return true;
            if (Watchlist.Count >= MaxWatchlist) return false;
            Watchlist.Add(p); return true;
        }
        public static IEnumerable<ScoutTarget> ActiveTargets(GameSession s)
        {
            // Departed players no longer belong to domestic roster or recruitment pools.
            // Reuse the persisted player instance so career and watchlist identity remain intact.
            foreach (var c in s.Overseas.Cases.Where(c => c.Away && c.Player != null && !c.Player.Retired)
                .GroupBy(c => c.Player).Select(g => g.Last()))
            {
                string origin = s.League.Clubs.FirstOrDefault(club => club.Id == c.OriginClubId)?.Name(s.ClubName) ?? "";
                string country = c.Accepted == null ? "" : c.Accepted.League == OverseasLeague.Japan ? "일본 NPB" : "미국";
                yield return new ScoutTarget { Player = c.Player, Source = c.SearchClubLabel, Market = OverseasMarket, Overseas = c,
                    SearchTerms = origin + " " + country + " 해외 진출 " + c.StatusLabel + " " + c.Accepted?.LeagueLabel };
            }
            foreach (var club in s.League.Clubs)
            {
                foreach (var p in club.Roster.FirstTeam.Concat(club.Roster.SecondTeam).Distinct().Where(p => !p.Retired))
                    yield return new ScoutTarget { Player = p, Source = club.Name(s.ClubName) + (club.Roster.FirstTeam.Contains(p) ? " 1군" : " 2군"), Market = club.Id == 0 ? 0 : 1 };
            }
            foreach(var c in s.Draft.Prospects)
                yield return new ScoutTarget { Player=c.Player, Source=c.School, Market=2 };
            foreach(var c in s.Draft.PendingProspects())
                yield return new ScoutTarget { Player=c.Player, Source=c.School+" · 계약 대기", Market=2 };
            foreach (var c in s.FreeAgents.Candidates)
                yield return new ScoutTarget { Player = c.Player, Source = "FA " + c.Grade + "등급", Market = 3 };
            foreach (var c in s.ForeignMarket.Candidates)
                yield return new ScoutTarget { Player = c.Player, Source = c.SourceLeague, Market = 4 };
            foreach (var c in s.Tryouts.Candidates)
                yield return new ScoutTarget { Player = c.Player, Source = c.Source, Market = 5 };
        }
        // The retirement archive already holds the original player reference and final club.
        // Build search rows from it, never scan every historical season or calculate WAR.
        private static IEnumerable<ScoutTarget> RetiredTargets(GameSession s)
        {
            var clubs = s.League.Clubs.ToDictionary(c => c.Id, c => c.Name(s.ClubName));
            foreach (var r in s.Career.Retirements)
            {
                if (r.Player == null || !r.Player.Retired) continue;
                string club = clubs.TryGetValue(r.LastClubId, out string name) ? name : "미소속";
                yield return new ScoutTarget
                {
                    Player = r.Player, Market = RetiredMarket, Retirement = r,
                    Source = club + " · 은퇴",
                    SearchTerms = r.Date.ToString("yyyy.MM.dd") + " " + r.Date.Year + "년 은퇴"
                };
            }
        }
        public IEnumerable<ScoutTarget> Targets(GameSession s, int market)
        {
            if (market == RetiredMarket)
                return RetiredTargets(s).GroupBy(t => t.Player).Select(g => g.Last());

            var active = ActiveTargets(s).Where(t => t.Player != null && !t.Player.Retired);
            if (market == 7)
                return active.Concat(RetiredTargets(s)).GroupBy(t => t.Player).Select(g => g.First());
            if (market != 6)
                return active.Where(t => t.Market == market).GroupBy(t => t.Player).Select(g => g.First());

            var watched = new HashSet<PlayerData>(Watchlist);
            var matches = (Watchlist.Any(p => p != null && p.Retired) ? active.Concat(RetiredTargets(s)) : active)
                .Where(t => watched.Contains(t.Player)).GroupBy(t => t.Player).ToDictionary(g => g.Key, g => g.First());
            return Watchlist.Where(p => p != null).Select(p => matches.TryGetValue(p, out var target) ? target :
                new ScoutTarget { Player = p, Source = p.Retired ? "은퇴" : "시장 이탈 / 보관", Market = p.Retired ? RetiredMarket : -1 });
        }
        // Resolve the action from the authoritative market/registration, not
        // ContractYears alone: a rival's unsigned reserved player is not a free agent.
        public static WatchedPlayerAction WatchAction(GameSession s, ScoutTarget target)
        {
            var p = target?.Player;
            if (p == null || p.Retired || target.Overseas != null || target.Market == OverseasMarket)
                return WatchedPlayerAction.None;
            switch (target.Market)
            {
                case 0:
                    return p.RenewalPendingSeason > 0 ? WatchedPlayerAction.Renewal : WatchedPlayerAction.None;
                case 1:
                    return p.ContractYears > 0 ? WatchedPlayerAction.Trade : WatchedPlayerAction.None;
                case 2:
                    return OwnPendingPick(s,p) != null ? WatchedPlayerAction.DraftContract : WatchedPlayerAction.None;
                case 3:
                    return s.FreeAgents.Candidates.Any(c=>c.Player==p) ? WatchedPlayerAction.FANegotiation : WatchedPlayerAction.None;
                case 4:
                    return s.ForeignMarket.Candidates.Any(c=>c.Player==p) ? WatchedPlayerAction.ForeignContract : WatchedPlayerAction.None;
                case 5:
                    return s.Tryouts.Candidates.Any(c=>c.Player==p) ? WatchedPlayerAction.TryoutContract : WatchedPlayerAction.None;
                default: return WatchedPlayerAction.None;
            }
        }

        public static DraftPick OwnPendingPick(GameSession s,PlayerData p)
        {
            for(int i=s.Draft.History.Count-1;i>=0;i--)
            {
                var pick=s.Draft.History[i];
                if(pick.ClassYear<s.Draft.ClassYear-1)break;
                if(pick.IsOwn && pick.Status==DraftPickStatus.Pending && pick.Prospect?.Player==p &&
                    s.Calendar.CurrentDate.Date<=pick.RightsDeadline.Date)return pick;
            }
            return null;
        }

        // The market candidate keeps its original observation progress and pricing.
        // Old unified reports also count toward the two-observation cap, so a save
        // made before the profile integration never charges for already-known info.
        public int CandidateDepth(PlayerData p, int level) =>
            Math.Max(0, Math.Min(2, Math.Max(level, Latest(p)?.Depth ?? 0)));

        public TryoutCandidate TryoutEvaluation(TryoutCandidate c)
        {
            if (c == null) return null;
            int depth = CandidateDepth(c.Player, c.ObservationLevel);
            if (depth == c.ObservationLevel) return c;
            return new TryoutCandidate { Player = c.Player, Source = c.Source, AskingSalaryEok = c.AskingSalaryEok,
                ObservationLevel = depth, ScoutSeed = c.ScoutSeed };
        }

        public ForeignPlayerCandidate ForeignEvaluation(ForeignPlayerCandidate c)
        {
            if (c == null) return null;
            int depth = CandidateDepth(c.Player, c.ObservationLevel);
            if (depth == c.ObservationLevel) return c;
            return new ForeignPlayerCandidate { Player = c.Player, SourceLeague = c.SourceLeague, IsAsianQuota = c.IsAsianQuota,
                AskingTotalUsd = c.AskingTotalUsd, ObservationLevel = depth, ScoutSeed = c.ScoutSeed };
        }

        public int ObservationDepth(GameSession s, PlayerData p)
        {
            var draft = s.Draft.UncontractedProspect(p);
            if (draft != null) return draft.ObservationLevel;
            var tryout = TryoutEvaluation(s.Tryouts.Candidates.FirstOrDefault(c => c.Player == p));
            if (tryout != null) return tryout.ObservationLevel;
            var foreign = ForeignEvaluation(s.ForeignMarket.Candidates.FirstOrDefault(c => c.Player == p));
            if (foreign != null) return foreign.ObservationLevel;
            return Latest(p)?.Depth ?? 0;
        }

        public string Confidence(GameSession s, PlayerData p, int? quality = null)
        {
            if (p?.Retired == true) return "-";
            int q = quality ?? FieldEvaluation(s);
            var draft = s.Draft.UncontractedProspect(p);
            if (draft != null) return s.Draft.Confidence(draft, q);
            var tryout = TryoutEvaluation(s.Tryouts.Candidates.FirstOrDefault(c => c.Player == p));
            if (tryout != null) return s.Tryouts.GetCandidateConfidence(tryout, q);
            var foreign = ForeignEvaluation(s.ForeignMarket.Candidates.FirstOrDefault(c => c.Player == p));
            if (foreign != null) return s.ForeignMarket.GetConfidence(foreign, q);
            return Latest(p)?.Confidence ?? "기초";
        }

        public string ObservationLabel(GameSession s, PlayerData p)
        {
            if (p?.Retired == true || s.Overseas.IsAway(p)) return "-";
            if (s.Draft.UncontractedProspect(p) != null ||
                s.Tryouts.Candidates.Any(c => c.Player == p) || s.ForeignMarket.Candidates.Any(c => c.Player == p))
                return ObservationDepth(s, p) + "/2";
            var report = Latest(p);
            return report == null ? "-" : (s.Calendar.CurrentDate - report.Date).TotalDays >= RefreshDays ? "갱신 필요" : report.Depth + "/3";
        }

        public static bool MatchesAge(ScoutTarget t,bool under23Only) =>
            t?.Player!=null && (!under23Only || (t.Retirement?.Age??t.Player.Age)<=23);

        public static bool Matches(ScoutTarget t, string query) => string.IsNullOrWhiteSpace(query) ||
            (t.Player.Name + " " + t.Player.PrimaryPosition + " " + t.Source + " " + t.SearchTerms)
                .IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        public int NextDepth(PlayerData p, DateTime date)
        {
            var last = Latest(p);
            if (last == null) return 1;
            return Math.Min(3, last.Depth + 1);
        }
        public float Price(GameSession s, PlayerData p)
        {
            if(s.Draft.UncontractedProspect(p)!=null)return s.Draft.ObservationPriceEok;
            if(s.Tryouts.Candidates.Any(c=>c.Player==p))return .10f;
            if(s.ForeignMarket.Candidates.Any(c=>c.Player==p))return .30f;
            float baseCost = .10f * NextDepth(p, s.Calendar.CurrentDate);
            return Math.Max(.01f, (float)Math.Round(baseCost * (1f - s.Facilities.ObservationDiscount(s.Calendar.CurrentDate)), 2));
        }
        public string CanObserve(GameSession s, PlayerData p)
        {
            if (p?.Retired == true) return "은퇴 선수는 관찰할 수 없습니다.";
            if (p != null && s.Overseas.IsAway(p)) return "해외 경기 기록이 없어 추가 관찰할 수 없습니다.";
            var draft=s.Draft.UncontractedProspect(p);
            if(draft!=null)return s.Draft.ObservationProblem(draft);
            if (p == null || p.Retired || !ActiveTargets(s).Any(t => t.Player == p)) return "현재 관찰할 수 없는 선수입니다.";
            var tryout=s.Tryouts.Candidates.FirstOrDefault(c=>c.Player==p);
            var foreign=s.ForeignMarket.Candidates.FirstOrDefault(c=>c.Player==p);
            if(tryout!=null||foreign!=null)
            {
                int depth=CandidateDepth(p,tryout!=null?tryout.ObservationLevel:foreign.ObservationLevel);
                if(depth>=2)return "추가 관찰 완료 (2/2회)";
                return s.Finance.CashEok+.0001f<Price(s,p)?"관찰 비용을 지출할 현금이 부족합니다.":null;
            }
            var date = s.Calendar.CurrentDate;
            var last = Latest(p);
            if (last != null && (date - last.Date).TotalDays < (last.Depth >= 3 ? RefreshDays : 14))
                return "다음 관찰 가능일: " + last.Date.AddDays(last.Depth >= 3 ? RefreshDays : 14).ToString("yyyy.MM.dd");
            if (Used(date) >= MonthlyCapacity(s)) return "이번 달 관찰 가능 횟수를 모두 사용했습니다.";
            if (s.Finance.CashEok + .0001f < Price(s, p)) return "관찰 비용을 지출할 현금이 부족합니다.";
            return null;
        }
        private static int Estimate(int value, int seed, int slot, int error) => ScoutingStars.Estimate(value, seed, slot, error);
        private static string Trait(int value) => value >= 75 ? "강점 추정" : value < 55 ? "주의 필요" : "보통 추정";
        public string Observe(GameSession s, PlayerData p)
        {
            if (p?.Retired == true || (p != null && s.Overseas.IsAway(p))) return CanObserve(s, p);
            // Draft and search share the same maximum of two observations. Do not
            // create a normal professional report containing potential or hidden traits.
            var draft=s.Draft.UncontractedProspect(p);
            if(draft!=null)return s.Draft.Observe(draft);
            string reason = CanObserve(s, p);
            if (reason != null) return reason;
            var date = s.Calendar.CurrentDate;
            var tryout=s.Tryouts.Candidates.FirstOrDefault(c=>c.Player==p);
            var foreign=s.ForeignMarket.Candidates.FirstOrDefault(c=>c.Player==p);
            if(tryout!=null||foreign!=null)
            {
                int candidateDepth=CandidateDepth(p,tryout!=null?tryout.ObservationLevel:foreign.ObservationLevel);
                if(!s.Finance.TrySpend(Price(s,p),date,BudgetCategory.Recruitment,
                    (tryout!=null?"트라이아웃":"외국인")+" 추가 관찰: "+p.Name))return "관찰 비용 지출 실패";
                if(tryout!=null)tryout.ObservationLevel=candidateDepth+1;
                else foreign.ObservationLevel=candidateDepth+1;
                return null;
            }
            var target = ActiveTargets(s).First(t => t.Player == p);
            var previous = Latest(p);
            int depth = NextDepth(p, date);
            int quality = FieldEvaluation(s);
            int error = ScoutingStars.Error(quality, depth);
            int seed = previous?.Seed ?? ScoutingStars.Seed(p);
            int[] values = ScoutingStars.CoreValues(p);
            string[] labels = p.IsPitcher ? new[] { "구위", "제구", "구속", "체력" } : new[] { "컨택", "파워", "선구", "운동" };
            int[] estimates = values.Select((v, i) => Estimate(v, seed, i, error)).ToArray();
            var rating = ScoutingStars.EstimateRating(p, quality, depth, seed);
            float cost = Price(s, p);
            var report = new ScoutReport
            {
                Player = p, Date = date.Date, Source = target.Source, Depth = depth, Seed = seed, CostEok = cost,
                Scout = s.Staff.GetByRole(StaffRole.ScoutingDirector)?.Name ?? "대행 스카우트",
                Analyst = s.Staff.GetByRole(StaffRole.AnalyticsDirector)?.Name ?? "분석팀 공석",
                Current = ScoutingStars.GradeLabel(rating.Current), Potential = ScoutingStars.GradeLabel(rating.Potential),
                Tools = string.Join("  /  ", labels.Select((label, i) => label + " " + p.GetGrade(estimates[i]))),
                Traits = depth < 2 ? "추가 관찰 필요" : "내구성: " + Trait(Estimate(p.Durability, seed, 5, error + 4))
                    + " / 성장성: " + Trait(Estimate(p.Growth, seed, 6, error + 4))
                    + (depth < 3 ? "" : "\n프로의식: " + Trait(Estimate(p.Professionalism, seed, 7, error + 4))
                    + " / 일관성: " + Trait(Estimate(p.Consistency, seed, 8, error + 4))),
                Confidence = error <= 5 ? "높음" : error <= 10 ? "보통" : "낮음"
            };
            if (!s.Finance.TrySpend(cost, date, BudgetCategory.Recruitment, "통합 스카우팅: " + p.Name)) return "관찰 비용 지출 실패";
            Reports.Add(report);
            return null;
        }
        // Compare observed regular-season results within each league; no inferred future performance.
        public static string Performance(LeagueSeason season, PlayerData p)
        {
            if (season == null) return "기록 없음";
            var record = season.Record(p);
            if (record == null) return season.Year + "년 기록 없음";
            if (p.IsPitcher)
            {
                var a = record.Pitching;
                if (a.Outs == 0) return season.Year + "년 이닝 기록 없음";
                string text = season.Year + "년  " + a.IP + "이닝 / ERA " + a.ERA.ToString("0.00") + " / WHIP " + a.WHIP.ToString("0.00")
                    + " / K/9 " + (27f * a.K / a.Outs).ToString("0.0") + " / BB/9 " + (27f * a.BB / a.Outs).ToString("0.0");
                var cohort = season.Players.Values.Where(x => x.Player.IsPitcher && x.Pitching.Outs >= 45).Select(x => x.Pitching.ERA).ToList();
                return text + (a.Outs < 45 || cohort.Count < 5 ? " / 표본 부족" :
                    " / ERA 백분위 " + Percentile(cohort, a.ERA, false) + " (15이닝 이상)");
            }
            var b = record.Batting;
            if (b.PA == 0) return season.Year + "년 타석 기록 없음";
            string summary = season.Year + "년  " + b.PA + "타석 / OPS " + b.OPS.ToString("0.000") + " / wRC+ 약 " + season.ApproxWrcPlus(b)
                + " / BB% " + (100f * b.BB / b.PA).ToString("0.0") + " / K% " + (100f * b.K / b.PA).ToString("0.0");
            var bats = season.Players.Values.Where(x => !x.Player.IsPitcher && x.Batting.PA >= 50).Select(x => x.Batting.OPS).ToList();
            return summary + (b.PA < 50 || bats.Count < 5 ? " / 표본 부족" :
                " / OPS 백분위 " + Percentile(bats, b.OPS, true) + " (50타석 이상)");
        }
        private static int Percentile(List<float> values, float value, bool higherBetter)
        {
            int worse = values.Count(v => higherBetter ? v < value : v > value);
            int equal = values.Count(v => v == value);
            return (int)Math.Round(100f * (worse + .5f * equal) / values.Count);
        }
    }
}
