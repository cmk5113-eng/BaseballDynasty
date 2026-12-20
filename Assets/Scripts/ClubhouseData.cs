using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum PlayerPersonality { Professional, Competitive, TeamOriented, Ambitious, Sensitive, Calm }
    public enum RoleExpectation { Core, Contributor, Development, Depth }
    public enum ClubhouseTalk { Encourage, DiscussRole, DevelopmentPlan, Mediate }

    // Psychological values are simulation internals, not displayed ability ratings.
    public sealed class PlayerPsychology
    {
        public PlayerPersonality Personality;
        public RoleExpectation Role = RoleExpectation.Depth;
        public float Morale = 65f, ManagerTrust = 63f, Unrest;
        public int ClubId = -1, ExpectationSeason;
        public string ManagerKey = "", Concern = "";
        public bool TradeRequest, LastFirstTeam;
        public DateTime LastConversation;
        public int HealthyFirstGames, HealthyFarmGames, FirstAppearances, FarmAppearances, FirstStarts;
        public int Wins, Losses, PA, AB, H, TB, BB, HBP, SF, Outs, ER;
        public int LastFirstGames, LastFarmGames, LastFirstAppearances, LastFarmAppearances, LastFirstStarts;
        public string LastReport = "아직 정기 평가 전";

        public void ClearPeriod()
        {
            HealthyFirstGames = HealthyFarmGames = FirstAppearances = FarmAppearances = FirstStarts = 0;
            Wins = Losses = PA = AB = H = TB = BB = HBP = SF = Outs = ER = 0;
        }
    }

    public sealed class ClubhouseEvent
    {
        public DateTime Date;
        public int ClubId;
        public PlayerData Player;
        public string Kind, Detail;
    }

    public sealed class ClubhouseData
    {
        public readonly List<ClubhouseEvent> History = new();
        public DateTime Cursor, LastMeeting;
        public int TalkMonth, TalksThisMonth;
        private const int MaxMonthlyTalks = 4;
        private static float Clip(float v, float min, float max) => Math.Max(min, Math.Min(max, v));

        public static PlayerPsychology Profile(PlayerData p)
        {
            if (p.Psychology != null) return p.Psychology;
            return p.Psychology = InitialProfile(p);
        }

        // Deterministic initialization can be evaluated without writing to player state.
        private static PlayerPsychology InitialProfile(PlayerData p)
        {
            var rng = new GameRandom(unchecked(GameRandom.StableHash(p.Name ?? "") + p.Age * 73 + p.Teamwork * 191));
            float professional = p.Professionalism + (float)rng.NextDouble() * 12f;
            float team = p.Teamwork + (float)rng.NextDouble() * 12f;
            float competitive = p.Clutch + (float)rng.NextDouble() * 12f;
            var trait = professional >= 84f && professional >= team ? PlayerPersonality.Professional :
                team >= 84f ? PlayerPersonality.TeamOriented :
                competitive >= 84f ? PlayerPersonality.Competitive :
                p.Adaptability <= 52 ? PlayerPersonality.Sensitive :
                p.Growth >= 70 && p.Age <= 30 ? PlayerPersonality.Ambitious : PlayerPersonality.Calm;
            return new PlayerPsychology { Personality = trait, Morale = 63f + (float)rng.NextDouble() * 5f,
                ManagerTrust = 60f + (float)rng.NextDouble() * 6f };
        }

        public static string PersonalityLabel(PlayerData p) => Profile(p).Personality switch
        {
            PlayerPersonality.Professional => "프로페셔널", PlayerPersonality.Competitive => "승부욕 강함",
            PlayerPersonality.TeamOriented => "팀 중심", PlayerPersonality.Ambitious => "성취 지향",
            PlayerPersonality.Sensitive => "예민함", _ => "차분함"
        };

        public static string RoleLabel(RoleExpectation role) => role switch
        {
            RoleExpectation.Core => "주전·핵심 기대", RoleExpectation.Contributor => "1군 기여 기대",
            RoleExpectation.Development => "육성·성장 기대", _ => "백업·뎁스 수용"
        };

        public static string MoraleLabel(float value) => value >= 78f ? "매우 좋음" : value >= 62f ? "좋음" :
            value >= 47f ? "보통" : value >= 32f ? "침체" : "매우 침체";
        public static string TrustLabel(float value) => value >= 78f ? "매우 신뢰" : value >= 60f ? "신뢰" :
            value >= 43f ? "보통" : value >= 28f ? "불신" : "관계 악화";
        public static string ConcernLabel(PlayerPsychology state) => state.TradeRequest ? "이적 요청" :
            state.Unrest >= 62f ? "심각 · " + (string.IsNullOrEmpty(state.Concern) ? "누적 불만" : state.Concern) :
            state.Unrest >= 35f ? (string.IsNullOrEmpty(state.Concern) ? "불만" : state.Concern) : "특이사항 없음";

        // Modest bounded effects; even a seriously unhappy star remains a strong player.
        public static float PerformanceModifier(PlayerData p) => PerformanceModifier(p, false);
        public static float PerformanceModifier(PlayerData p, bool readOnly)
        {
            var m = readOnly ? (p.Psychology ?? InitialProfile(p)) : Profile(p);
            return Clip((m.Morale - 63f) * .035f + (m.ManagerTrust - 62f) * .012f - m.Unrest * .009f, -2.4f, 1.7f);
        }
        public static float TrainingFactor(PlayerData p)
        {
            var m = Profile(p);
            return Clip(1f + (m.Morale - 63f) * .0018f + (m.ManagerTrust - 62f) * .0009f - m.Unrest * .0005f, .88f, 1.10f);
        }

        private static IEnumerable<PlayerData> Group(RosterData roster, bool farm)
            => (farm ? roster.SecondTeam : roster.FirstTeam).Where(p => !p.Retired && p.ContractYears > 0);
        public static List<PlayerData> Leaders(RosterData roster)
            => Group(roster, false).Where(p => p.Age >= 28)
                .OrderByDescending(p => p.Teamwork * .55f + p.Professionalism * .35f + p.Age * .8f).Take(2).ToList();
        public static float Cohesion(RosterData roster, bool farm = false)
        {
            var players = Group(roster, farm).ToList();
            if (players.Count == 0) return 60f;
            float result = players.Average(p =>
            {
                var m = Profile(p);
                return m.Morale * .49f + m.ManagerTrust * .28f + p.Teamwork * .23f - m.Unrest * .14f;
            });
            if (!farm) result += Leaders(roster).Count(p => Profile(p).Morale >= 67f) * 1.15f;
            return Clip(result, 0f, 100f);
        }
        public static float CohesionModifier(RosterData roster, bool farm) => Clip((Cohesion(roster, farm) - 63f) * .023f, -.75f, .75f);

        private static string ManagerKey(GameSession s, LeagueClub team)
            => team.Id == 0 ? (s.Staff.GetByRole(StaffRole.Manager)?.Name ?? "감독 공석") : team.Rival.Name + " 감독";
        private static float Management(GameSession s, LeagueClub team)
        {
            if (team.Id != 0) return Clip(team.Rival.Negotiation + 2f, 45f, 90f);
            var manager = s.Staff.GetByRole(StaffRole.Manager);
            return manager == null ? 35f : manager.PlayerManagement * .73f + manager.Leadership * .27f;
        }

        private static RoleExpectation ChooseRole(PlayerData p, RosterData roster, bool first)
        {
            if (!first) return p.Age <= 25 ? RoleExpectation.Development : RoleExpectation.Depth;
            var similar = roster.FirstTeam.Where(q => q.IsPitcher == p.IsPitcher).Select(q => q.SalaryEok).OrderBy(x => x).ToList();
            float median = similar.Count == 0 ? 1f : similar[similar.Count / 2];
            return p.Age >= 25 && (p.SalaryEok >= median || p.IsForeignPlayer) ? RoleExpectation.Core :
                p.Age <= 21 ? RoleExpectation.Development : RoleExpectation.Contributor;
        }
        private void Record(DateTime date, int clubId, PlayerData player, string kind, string detail)
            => History.Add(new ClubhouseEvent { Date = date, ClubId = clubId, Player = player, Kind = kind, Detail = detail });

        // Sync only at real game boundaries (and after ownership changes), never while calculating scores.
        public void CaptureRosters(GameSession session, DateTime date)
        {
            foreach (var team in session.League.Clubs)
            {
                string manager = ManagerKey(session, team);
                foreach (var p in RosterManagement.Players(team.Roster).Where(p => !p.Retired))
                {
                    var m = Profile(p);
                    bool first = team.Roster.FirstTeam.Contains(p);
                    if (m.ClubId != team.Id)
                    {
                        bool transferred = m.ClubId >= 0;
                        if (transferred)
                        {
                            m.Morale = Clip((m.Morale + 66f) * .5f + 3f, 0f, 100f);
                            m.ManagerTrust = 61f; m.Unrest = 0f; m.TradeRequest = false; m.Concern = "";
                            m.ClearPeriod();
                            m.LastFirstGames = m.LastFarmGames = m.LastFirstAppearances = m.LastFarmAppearances = m.LastFirstStarts = 0;
                            m.LastReport = "새 구단 적응 중";
                        }
                        m.ClubId = team.Id; m.ExpectationSeason = date.Year; m.ManagerKey = manager;
                        m.Role = ChooseRole(p, team.Roster, first); m.LastFirstTeam = first;
                    }
                    else
                    {
                        // Keep expectations through midseason demotions; reevaluate in the new season.
                        if (m.ExpectationSeason != date.Year)
                        {
                            m.ExpectationSeason = date.Year;
                            m.Role = ChooseRole(p, team.Roster, first);
                            m.LastFirstTeam = first;
                        }
                        if (m.ManagerKey != manager)
                        {
                            m.ManagerTrust = Clip((m.ManagerTrust + 61f) * .5f, 0f, 100f);
                            m.ManagerKey = manager;
                        }
                    }
                }
            }
        }

        public void Initialize(GameSession session, DateTime date)
        {
            Cursor = date.Date;
            CaptureRosters(session, date);
        }

        // Called once per real simulated game, before new match injuries are generated.
        public static void RecordGame(BallGame game, InjuryData injuries)
        {
            if (game.Forfeit) return;
            void Side(LeagueClub club, int runs, int allowed, List<BattingLine> batting, List<PitchingLine> pitching)
            {
                foreach (var p in RosterManagement.Players(club.Roster))
                {
                    if (p.Retired || p.ContractYears <= 0 || p.DraftEntrySeason > game.Date.Year) continue;
                    var m = Profile(p);
                    if (game.IsFutures)
                    {
                        if (club.Roster.SecondTeam.Contains(p) && (injuries == null || !injuries.IsUnavailable(p, game.Date))) m.HealthyFarmGames++;
                    }
                    else
                    {
                        if (runs > allowed) m.Wins++; else if (runs < allowed) m.Losses++;
                        if (injuries == null || !injuries.IsUnavailable(p, game.Date)) m.HealthyFirstGames++;
                    }
                }
                foreach (var line in batting)
                {
                    var m = Profile(line.Player);
                    if (game.IsFutures) m.FarmAppearances++; else m.FirstAppearances++;
                    m.PA += line.PA; m.AB += line.AB; m.H += line.H; m.TB += line.TB; m.BB += line.BB; m.HBP += line.HBP; m.SF += line.SF;
                }
                foreach (var line in pitching)
                {
                    var m = Profile(line.Player);
                    if (game.IsFutures) m.FarmAppearances++; else { m.FirstAppearances++; m.FirstStarts += line.Starts; }
                    m.Outs += line.Outs; m.ER += line.ER;
                }
            }
            Side(game.Away, game.AwayRuns, game.HomeRuns, game.AwayBatters, game.AwayPitchers);
            Side(game.Home, game.HomeRuns, game.AwayRuns, game.HomeBatters, game.HomePitchers);
        }

        private static float Utilization(PlayerData p, PlayerPsychology m, bool first, out bool sample)
        {
            sample = false;
            bool farm = m.Role == RoleExpectation.Development && !first;
            if (m.Role == RoleExpectation.Depth) return 0f;
            int games = farm ? m.HealthyFarmGames : m.HealthyFirstGames;
            if (games < 5) return 0f;
            sample = true;
            int appearances = farm ? m.FarmAppearances : p.PrimaryPosition == "SP" && p.IsPitcher ? m.FirstStarts : m.FirstAppearances;
            float target = p.IsPitcher ? (p.PrimaryPosition == "SP" ? .15f : .22f) : .62f;
            if (m.Role == RoleExpectation.Contributor) target *= .57f;
            if (m.Role == RoleExpectation.Development) target *= .55f;
            // A young reserve receiving genuine first-team chances should not object to fewer farm games.
            if (farm) appearances += m.FirstAppearances;
            return Clip((appearances / (float)games - target) / Math.Max(.05f, target), -1f, 1f);
        }

        public string Advance(GameSession session, DateTime from, DateTime to)
        {
            if (Cursor == default) Initialize(session, from);
            if (to <= Cursor) return "";
            var start = from > Cursor ? from : Cursor;
            float scale = Clip((float)(to.Date - start.Date).TotalDays / 30.4375f, 0f, 1.5f);
            Cursor = to.Date;
            if (scale == 0f) return "";
            int newConcerns = 0, newRequests = 0;
            foreach (var team in session.League.Clubs)
            {
                float management = Management(session, team);
                foreach (var p in RosterManagement.Players(team.Roster).Where(p => !p.Retired && p.ContractYears > 0 && p.DraftEntrySeason <= to.Year))
                {
                    var m = Profile(p);
                    bool first = team.Roster.FirstTeam.Contains(p);
                    bool injured = session.Injuries != null && session.Injuries.IsUnavailable(p, to);
                    bool previousRequest = m.TradeRequest;
                    float oldUnrest = m.Unrest;
                    float sensitivity = m.Personality == PlayerPersonality.Sensitive ? 1.22f : m.Personality == PlayerPersonality.Calm ? .78f : 1f;
                    float ambition = m.Personality == PlayerPersonality.Ambitious ? 1.28f : m.Personality == PlayerPersonality.Professional ? .83f : 1f;

                    float role = Utilization(p, m, first, out bool sample);
                    float teamForm = m.Wins + m.Losses >= 5 ? (m.Wins - m.Losses) / (float)(m.Wins + m.Losses) : 0f;
                    float result = p.IsPitcher ? (m.Outs >= 12 ? Clip((4.35f - 27f * m.ER / m.Outs) / 2.5f, -1f, 1f) : 0f) :
                        (m.PA >= 18 && m.AB > 0 ? Clip(((m.H + m.BB + m.HBP) / (float)Math.Max(1, m.AB + m.BB + m.HBP + m.SF) +
                            m.TB / (float)m.AB - .70f) / .28f, -1f, 1f) : 0f);

                    float moraleDelta = (64f - m.Morale) * .075f + teamForm * (m.Personality == PlayerPersonality.Competitive ? 5.4f : 3.8f)
                        + result * 3.1f + (management - 60f) * .045f;
                    float trustDelta = (62f - m.ManagerTrust) * .035f + (management - 60f) * .075f;
                    float unrestDelta = -3.5f;
                    string reason = "";
                    if (sample)
                    {
                        moraleDelta += role * 5f * ambition;
                        trustDelta += role * 3.8f * ambition;
                        if (role < -.25f) { unrestDelta = (-role * 15f + 3.5f) * ambition; reason = m.Role == RoleExpectation.Development ? "육성 기회 부족" : "출전 역할 불만"; }
                        else if (role >= -.05f) unrestDelta = -9f;
                    }
                    if (first != m.LastFirstTeam && !injured && m.HealthyFirstGames >= 5)
                    {
                        moraleDelta += first ? 3f : -3f * ambition;
                        if (!first && m.Role == RoleExpectation.Core) { unrestDelta += 4f; reason = "1군 제외·출전 불만"; }
                    }
                    m.LastFirstTeam = first;
                    if (to.Month >= 2 && to.Month <= 3 && p.RenewalPendingSeason > 0)
                    {
                        unrestDelta += 4f;
                        if (string.IsNullOrEmpty(reason)) reason = "재계약 협의 지연";
                    }
                    if (injured) moraleDelta -= m.Personality == PlayerPersonality.Sensitive ? 2.0f : .8f;

                    m.Morale = Clip(m.Morale + moraleDelta * scale * sensitivity, 0f, 100f);
                    m.ManagerTrust = Clip(m.ManagerTrust + trustDelta * scale, 0f, 100f);
                    m.Unrest = Clip(m.Unrest + unrestDelta * scale * sensitivity, 0f, 100f);
                    if (!string.IsNullOrEmpty(reason) && unrestDelta > 0) m.Concern = reason;
                    else if (m.Unrest < 35f) m.Concern = "";
                    if (m.Unrest >= 77f && m.ManagerTrust < 48f && m.Role != RoleExpectation.Development) m.TradeRequest = true;
                    if (m.Unrest < 38f && m.ManagerTrust >= 48f) m.TradeRequest = false;

                    // AI managers mediate severe disputes periodically; no roster manipulation.
                    if (team.Id != 0 && m.Unrest >= 62f && (m.LastConversation == default || (to - m.LastConversation).Days >= 30))
                    {
                        m.LastConversation = to;
                        m.Unrest = Clip(m.Unrest - 4f - management * .035f, 0f, 100f);
                        m.ManagerTrust = Clip(m.ManagerTrust + 2f + management * .025f, 0f, 100f);
                    }

                    if (m.Unrest >= 35f && oldUnrest < 35f)
                    {
                        Record(to, team.Id, p, "불만 발생", p.Name + " · " + m.Concern);
                        if (team.Id == 0) newConcerns++;
                    }
                    if (m.TradeRequest && !previousRequest)
                    {
                        Record(to, team.Id, p, "이적 요청", p.Name + " · 출전·관계 개선 요구 (자동 이적 없음)");
                        if (team.Id == 0) newRequests++;
                    }
                    if (previousRequest && !m.TradeRequest) Record(to, team.Id, p, "이적 요청 철회", p.Name + " · 관계 개선");
                    m.LastFirstGames = m.HealthyFirstGames; m.LastFarmGames = m.HealthyFarmGames;
                    m.LastFirstAppearances = m.FirstAppearances; m.LastFarmAppearances = m.FarmAppearances; m.LastFirstStarts = m.FirstStarts;
                    m.LastReport = injured ? "재활 중 · 출전 불만 산정 시 부상 결장 제외" :
                        sample && role < -.25f ? "기대 역할 대비 출전 부족" : sample && role >= -.05f ? "기대 역할 충족" :
                        m.HealthyFirstGames + m.HealthyFarmGames == 0 ? "비시즌 또는 경기 표본 없음" : "출전 표본 제한";
                    m.ClearPeriod();
                }
            }
            var own = RosterManagement.Players(session.Roster).Where(p => !p.Retired).ToList();
            int upset = own.Count(p => Profile(p).Unrest >= 35f);
            return "\n\n선수단 분위기: " + Cohesion(session.Roster).ToString("0") +
                " / 불만 " + upset + "명" + (newConcerns + newRequests > 0 ? " (신규 불만 " + newConcerns + "명 / 이적 요청 " + newRequests + "명)" : "");
        }

        private static int MonthKey(DateTime date) => date.Year * 12 + date.Month;
        public int TalksRemaining(DateTime date) => TalkMonth == MonthKey(date) ? Math.Max(0, MaxMonthlyTalks - TalksThisMonth) : MaxMonthlyTalks;
        public string TalkProblem(GameSession s, PlayerData p, DateTime date, ClubhouseTalk talk)
        {
            if (!s.RosterManagement.Owns(p) || p.Retired || p.DraftEntrySeason > date.Year || p.ContractYears <= 0) return "현재 우리 구단 활동 선수가 아닙니다.";
            var m = Profile(p);
            if (TalksRemaining(date) <= 0) return "이번 달 개별 면담 4회를 모두 사용했습니다.";
            if (m.LastConversation != default && (date - m.LastConversation).TotalDays < 30) return "동일 선수 면담은 30일마다 가능합니다.";
            if (talk == ClubhouseTalk.Mediate && s.Staff.GetByRole(StaffRole.Manager) == null) return "감독이 공석입니다.";
            return null;
        }

        public string Talk(GameSession session, PlayerData p, DateTime date, ClubhouseTalk talk, out string result)
        {
            result = "";
            string error = TalkProblem(session, p, date, talk);
            if (error != null) return error;
            CaptureRosters(session, date);
            var m = Profile(p);
            if (TalkMonth != MonthKey(date)) { TalkMonth = MonthKey(date); TalksThisMonth = 0; }
            TalksThisMonth++; m.LastConversation = date;
            float management = Management(session, session.League.Clubs[0]);
            float leader = session.Staff.GetByRole(StaffRole.GeneralManager)?.Leadership ?? 45f;
            float morale = 3f, trust = 0f, relief = 2f;
            string title;
            switch (talk)
            {
                case ClubhouseTalk.Encourage:
                    title = "격려"; morale = 3f + leader * .045f + (m.Personality == PlayerPersonality.Sensitive ? 2f : 0f); relief = 3f; break;
                case ClubhouseTalk.DiscussRole:
                    title = "역할 면담"; morale = 2f; trust = 1.5f + management * .035f;
                    relief = m.Concern.Contains("출전") || m.Concern.Contains("육성") ? 7f : 3f; break;
                case ClubhouseTalk.DevelopmentPlan:
                    title = "육성 계획 공유"; morale = p.Age <= 25 ? 7f : 3f; trust = 2f;
                    relief = m.Role == RoleExpectation.Development ? 7f : 2f; break;
                default:
                    title = "감독 중재"; morale = 2f; trust = 2f + management * .07f; relief = 5f + management * .04f; break;
            }
            m.Morale = Clip(m.Morale + morale, 0f, 100f);
            m.ManagerTrust = Clip(m.ManagerTrust + trust, 0f, 100f);
            m.Unrest = Clip(m.Unrest - relief, 0f, 100f);
            bool withdrew = m.TradeRequest && m.Unrest < 38f && m.ManagerTrust >= 48f;
            if (withdrew) m.TradeRequest = false;
            if (m.Unrest < 35f) m.Concern = "";
            result = p.Name + " 면담 완료 · 사기 " + MoraleLabel(m.Morale) + " / 감독 관계 " + TrustLabel(m.ManagerTrust) +
                "\n" + ConcernLabel(m) + (withdrew ? " · 이적 요청을 철회했습니다." : "") + "\n출전 및 엔트리 결정권은 감독에게 있습니다.";
            Record(date, 0, p, title, p.Name + " · " + MoraleLabel(m.Morale) + " / " + ConcernLabel(m));
            return null;
        }

        public string MeetingProblem(DateTime date) => LastMeeting != default && (date - LastMeeting).TotalDays < 45 ? "선수단 간담회는 45일마다 가능합니다." : null;
        public string TeamMeeting(GameSession session, DateTime date)
        {
            string problem = MeetingProblem(date); if (problem != null) return problem;
            CaptureRosters(session, date);
            float leadership = session.Staff.GetByRole(StaffRole.GeneralManager)?.Leadership ?? 45f;
            LastMeeting = date;
            foreach (var p in RosterManagement.Players(session.Roster).Where(p => !p.Retired && p.DraftEntrySeason <= date.Year && p.ContractYears > 0))
            {
                var m = Profile(p);
                m.Morale = Clip(m.Morale + 2.5f + leadership * .035f + (m.Personality == PlayerPersonality.TeamOriented ? 1.5f : 0f), 0f, 100f);
                m.Unrest = Clip(m.Unrest - 1.5f, 0f, 100f);
                if (m.Unrest < 35f) m.Concern = "";
            }
            Record(date, 0, null, "선수단 간담회", "구단주·프런트가 팀 공통 목표와 어려움을 공유했습니다.");
            return null;
        }
    }
}
