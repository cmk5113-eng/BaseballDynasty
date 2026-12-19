using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class LeagueClub
    {
        public int Id;
        public TradeClub Rival; // 사용자 구단은 null
        public RosterData Roster;
        public string Name(string ownName) => Rival == null ? ownName : Rival.Name;
    }

    public sealed class ClubStanding
    {
        public LeagueClub Club;
        public int Wins, Losses, Ties, Runs, RunsAllowed;
        public int Games => Wins + Losses + Ties;
        public float WinPct => Wins + Losses == 0 ? 0f : (float)Wins / (Wins + Losses);
        public int RunDiff => Runs - RunsAllowed;
    }

    public sealed class BattingLine
    {
        public PlayerData Player;
        public string Position;
        public int PA, AB, H, Doubles, Triples, HR, BB, HBP, K, R, RBI, SB, CS, SF, GIDP;
        public int Singles => H - Doubles - Triples - HR;
        public int TB => H + Doubles + Triples * 2 + HR * 3;
        public float AVG => AB == 0 ? 0f : (float)H / AB;
        public float OBP => AB + BB + HBP + SF == 0 ? 0f : (float)(H + BB + HBP) / (AB + BB + HBP + SF);
        public float SLG => AB == 0 ? 0f : (float)TB / AB;
        public float OPS => OBP + SLG;
        public float WeightedOnBase => PA == 0 ? 0f : (0.69f * BB + 0.72f * HBP + 0.89f * Singles + 1.27f * Doubles + 1.62f * Triples + 2.10f * HR) / PA;
        public void Add(BattingLine b)
        {
            PA += b.PA; AB += b.AB; H += b.H; Doubles += b.Doubles; Triples += b.Triples;
            HR += b.HR; BB += b.BB; HBP += b.HBP; K += b.K; R += b.R; RBI += b.RBI;
            SB += b.SB; CS += b.CS; SF += b.SF; GIDP += b.GIDP;
        }
    }

    public sealed class PitchingLine
    {
        public PlayerData Player;
        public int Outs, H, HR, BB, HBP, K, R, ER, Pitches, W, L, Saves, Holds, Starts;
        public bool SaveOpportunity, BlownLead;
        public int ExitLead;
        public float ERA => Outs == 0 ? 0f : 27f * ER / Outs;
        public float WHIP => Outs == 0 ? 0f : 3f * (H + BB) / Outs;
        public string IP => (Outs / 3) + "." + (Outs % 3);
        public void Add(PitchingLine p)
        {
            Outs += p.Outs; H += p.H; HR += p.HR; BB += p.BB; HBP += p.HBP; K += p.K;
            R += p.R; ER += p.ER; Pitches += p.Pitches; W += p.W; L += p.L; Saves += p.Saves; Holds += p.Holds; Starts += p.Starts;
        }
    }

    public sealed class SeasonPlayerRecord
    {
        public PlayerData Player;
        public int BattingGames, PitchingGames;
        public readonly BattingLine Batting = new();
        public readonly PitchingLine Pitching = new();
        public int LastClubId;
        public int FirstAge, FirstServiceSeasons;
        public readonly Dictionary<string, int> PositionOuts = new();
        public int DhPA;
        public Dictionary<int, ClubSeasonSplit> ClubSplits = new();
        public ClubSeasonSplit ClubSplit(int clubId)
        {
            if (!ClubSplits.TryGetValue(clubId, out var split)) { split = new ClubSeasonSplit { ClubId = clubId }; ClubSplits.Add(clubId, split); }
            return split;
        }
        public void RecordPosition(string position, int outs, int pa)
        {
            if (string.IsNullOrEmpty(position)) return;
            if (position == "DH") { DhPA += pa; return; }
            PositionOuts[position] = (PositionOuts.TryGetValue(position, out int count) ? count : 0) + outs;
        }
    }

    public sealed class BallGame
    {
        public DateTime Date;
        public LeagueClub Away, Home;
        public int AwayRuns, HomeRuns;
        public bool Played;
        public bool Forfeit;
        public bool IsFutures;
        public int PostseasonStage = -1;
        public MatchBusinessRecord Business;
        public readonly List<InjuryEpisode> Injuries = new();
        public readonly List<int> AwayInnings = new();
        public readonly List<int> HomeInnings = new(); // -1 = 공격하지 않음
        public readonly List<BattingLine> AwayBatters = new(), HomeBatters = new();
        public readonly List<PitchingLine> AwayPitchers = new(), HomePitchers = new();
        public int AwayHits => AwayBatters.Sum(p => p.H);
        public int HomeHits => HomeBatters.Sum(p => p.H);
        public bool Involves(int id) => Away.Id == id || Home.Id == id;
        public int ResultFor(int id) => !Played || AwayRuns == HomeRuns ? 0 :
            (Home.Id == id ? HomeRuns > AwayRuns : AwayRuns > HomeRuns) ? 1 : -1;
    }

    public sealed class LeagueSeason
    {
        public const int GamesPerTeam = 144;
        public readonly int Year;
        public readonly bool IsFutures;
        public readonly List<BallGame> Schedule;
        public readonly List<ClubStanding> Standings;
        public readonly Dictionary<PlayerData, SeasonPlayerRecord> Players = new();
        public int GamesPlayed { get; private set; }
        public bool Complete => GamesPlayed == Schedule.Count;
        public PostseasonBracket Postseason { get; internal set; }
        public ChampionshipAwards Awards { get; internal set; }
        private List<int> _finalOrder;
        private readonly Dictionary<int, int> _priorRank;
        public LeagueSeason(int year, IReadOnlyList<LeagueClub> clubs, IEnumerable<int> priorOrder = null, bool futures = false)
        {
            Year = year; IsFutures = futures;
            _priorRank = (priorOrder ?? clubs.Select(c => c.Id)).Select((id, rank) => new { id, rank }).ToDictionary(x => x.id, x => x.rank);
            Standings = clubs.Select(c => new ClubStanding { Club = c }).ToList();
            Schedule = futures ? FuturesLeague.BuildSchedule(year, clubs) : BuildSchedule(year, clubs);
        }
        public List<ClubStanding> Ranked()
        {
            if (_finalOrder != null) return _finalOrder.Select(id => Standings[id]).ToList();
            return Rank(Standings);
        }
        public List<ClubStanding> DivisionRanked(int division) => Rank(Standings.Where(s => FuturesLeague.Division(s.Club.Id) == division));
        private List<ClubStanding> Rank(IEnumerable<ClubStanding> standings)
        {
            var ranked = new List<ClubStanding>();
            foreach (var group in standings.GroupBy(s => s.WinPct).OrderByDescending(g => g.Key))
            {
                if (group.Count() == 1) { ranked.Add(group.First()); continue; }
                var ids = new HashSet<int>(group.Select(s => s.Club.Id));
                var matches = Schedule.Where(g => g.Played && ids.Contains(g.Away.Id) && ids.Contains(g.Home.Id)).ToList();
                ranked.AddRange(group.OrderByDescending(s => matches.Count(g => g.Involves(s.Club.Id) && g.ResultFor(s.Club.Id) > 0))
                    .ThenByDescending(s => matches.Where(g => g.Involves(s.Club.Id)).Sum(g => g.Home.Id == s.Club.Id ? g.HomeRuns : g.AwayRuns))
                    .ThenBy(s => _priorRank[s.Club.Id]).ThenBy(s => s.Club.Id));
            }
            return ranked;
        }
        internal void LockRank(IEnumerable<LeagueClub> order) => _finalOrder = order.Select(c => c.Id).ToList();
        public List<ClubStanding> FinalSeasonOrder()
        {
            var rank = Ranked();
            if (Postseason == null || !Postseason.Complete) return rank;
            var champion = Standings[Postseason.Champion.Id]; var runnerUp = Standings[Postseason.RunnerUp.Id];
            rank.Remove(champion); rank.Remove(runnerUp);
            rank.Insert(0, runnerUp); rank.Insert(0, champion);
            return rank;
        }
        public SeasonPlayerRecord Record(PlayerData player) => Players.TryGetValue(player, out var entry) ? entry : null;
        public IEnumerable<BallGame> OwnGames => Schedule.Where(g => g.Involves(0));
        public float GamesBehind(ClubStanding club)
        {
            var first = IsFutures ? DivisionRanked(FuturesLeague.Division(club.Club.Id))[0] : Ranked()[0];
            return ((first.Wins - club.Wins) + (club.Losses - first.Losses)) / 2f;
        }
        public int ApproxWrcPlus(BattingLine b)
        {
            if (b.PA == 0) return 0;
            var bats = Players.Values.Select(v => v.Batting).ToList();
            int plate = bats.Sum(v => v.PA);
            if (plate == 0) return 0;
            float leagueWoba = bats.Sum(v => v.WeightedOnBase * v.PA) / plate;
            float runsPerPA = (float)Standings.Sum(t => t.Runs) / plate;
            if (runsPerPA <= 0f) return 100;
            return (int)Math.Round(100f * ((b.WeightedOnBase - leagueWoba) / 1.20f + runsPerPA) / runsPerPA);
        }
        public void ApplyResult(BallGame game)
        {
            if (game.Played) return;
            var a = Standings[game.Away.Id]; var h = Standings[game.Home.Id];
            a.Runs += game.AwayRuns; a.RunsAllowed += game.HomeRuns;
            h.Runs += game.HomeRuns; h.RunsAllowed += game.AwayRuns;
            if (game.AwayRuns > game.HomeRuns) { a.Wins++; h.Losses++; }
            else if (game.HomeRuns > game.AwayRuns) { h.Wins++; a.Losses++; }
            else { a.Ties++; h.Ties++; }
            AddLines(game.Away.Id, game.Date, game.AwayBatters, game.AwayPitchers);
            AddLines(game.Home.Id, game.Date, game.HomeBatters, game.HomePitchers);
            game.Played = true;
            GamesPlayed++;
        }
        private SeasonPlayerRecord Get(PlayerData player, int club)
        {
            if (!Players.TryGetValue(player, out var s))
            {
                s = new SeasonPlayerRecord { Player = player, FirstAge = player.Age, FirstServiceSeasons = player.ServiceSeasons };
                s.Batting.Player = player; s.Pitching.Player = player;
                Players.Add(player, s);
            }
            s.LastClubId = club;
            return s;
        }
        private void AddLines(int club, DateTime date, List<BattingLine> batting, List<PitchingLine> pitching)
        {
            foreach (var line in batting)
            {
                var s = Get(line.Player, club); s.BattingGames++; s.Batting.Add(line); s.RecordPosition(line.Position, pitching.Sum(p => p.Outs), line.PA);
                s.ClubSplit(club).AddBatting(line, date, line.Player.JerseyNumber);
            }
            foreach (var line in pitching)
            {
                var s = Get(line.Player, club); s.PitchingGames++; s.Pitching.Add(line);
                s.ClubSplit(club).AddPitching(line, date, line.Player.JerseyNumber);
            }
        }
        // 이전 세이브의 원본 박스스코어에서 구단별 실적만 재구성한다. 과거 등번호는 추정하지 않는다.
        public void RebuildClubSplits()
        {
            foreach (var record in Players.Values) record.ClubSplits.Clear();
            void AddClub(int clubId, BallGame game, List<BattingLine> bats, List<PitchingLine> arms)
            {
                foreach (var line in bats)
                    if (Players.TryGetValue(line.Player, out var r)) r.ClubSplit(clubId).AddBatting(line, game.Date, 0);
                foreach (var line in arms)
                    if (Players.TryGetValue(line.Player, out var r)) r.ClubSplit(clubId).AddPitching(line, game.Date, 0);
            }
            foreach (var game in Schedule.Where(g => g.Played && !g.Forfeit))
            {
                AddClub(game.Away.Id, game, game.AwayBatters, game.AwayPitchers);
                AddClub(game.Home.Id, game, game.HomeBatters, game.HomePitchers);
            }
        }
        private static List<BallGame> BuildSchedule(int year, IReadOnlyList<LeagueClub> clubs)
        {
            if (clubs.Count != 10) throw new ArgumentException("10개 구단 필요");
            var dates = new List<DateTime>();
            for (var day = new DateTime(year, 3, 25); day <= new DateTime(year, 9, 30); day = day.AddDays(1))
                if (day.DayOfWeek != DayOfWeek.Monday && !(day.Month == 7 && day.Day >= 12 && day.Day <= 16)) dates.Add(day);
            if (dates.Count < GamesPerTeam) throw new InvalidOperationException("경기 가능일 부족");
            var chosen = new List<DateTime>();
            for (int i = 0; i < GamesPerTeam; i++) chosen.Add(dates[i * (dates.Count - 1) / (GamesPerTeam - 1)]);
            var wheel = Enumerable.Range(0, 10).ToList();
            var rounds = new List<List<(int A, int B)>>();
            for (int r = 0; r < 9; r++)
            {
                var pair = new List<(int, int)>();
                for (int i = 0; i < 5; i++) pair.Add((wheel[i], wheel[9 - i]));
                rounds.Add(pair);
                int last = wheel[9]; wheel.RemoveAt(9); wheel.Insert(1, last);
            }
            var schedule = new List<BallGame>(720);
            int nextDay = 0;
            int[] series = { 3, 3, 2, 3, 3, 2 }; // 16경기, 상대별 8홈 / 8원정
            for (int cycle = 0; cycle < series.Length; cycle++)
                for (int round = 0; round < rounds.Count; round++)
                    for (int day = 0; day < series[cycle]; day++)
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            var pair = rounds[round][i];
                            bool aHome = (round + i + cycle) % 2 == 0;
                            schedule.Add(new BallGame { Date = chosen[nextDay], Home = clubs[aHome ? pair.A : pair.B], Away = clubs[aHome ? pair.B : pair.A] });
                        }
                        nextDay++;
                    }
            return schedule;
        }
    }

    public sealed class LeagueAdvanceReport
    {
        public DateTime From, To;
        public int LeagueGames, Wins, Losses, Ties, Runs, RunsAllowed;
        public int FuturesGames, FuturesWins, FuturesLosses, FuturesTies;
        public int OwnFuturesGames => FuturesWins + FuturesLosses + FuturesTies;
        public string FuturesSummary => OwnFuturesGames + "경기 " + FuturesWins + "승 " + FuturesLosses + "패 " + FuturesTies + "무";
        public int TiebreakGames, PostseasonGames, OwnPostseasonGames, PostseasonWins, PostseasonLosses, PostseasonTies;
        public PostseasonSeries LastSeries;
        public LeagueClub Champion;
        public bool AwardsPublished;
        public string PostseasonSummary => PostseasonGames == 0 ? "포스트시즌 경기 없음" :
            "리그 " + PostseasonGames + "경기 / 우리 " + OwnPostseasonGames + "경기 " + PostseasonWins + "승 " + PostseasonLosses + "패 " + PostseasonTies + "무";
        public int OwnGames => Wins + Losses + Ties;
        public string Summary => OwnGames == 0 ? "정규시즌 경기 없음" :
            OwnGames + "경기 " + Wins + "승 " + Losses + "패 " + Ties + "무 / " + Runs + "득점 " + RunsAllowed + "실점";
    }

    public sealed class LeagueSimulation
    {
        public readonly List<LeagueClub> Clubs = new();
        public readonly List<LeagueSeason> Seasons = new();
        public readonly FuturesLeague Futures;
        public LeagueSeason Current => Seasons[Seasons.Count - 1];
        public LeagueAdvanceReport LatestReport { get; private set; }
        public BusinessData Business { get; set; }
        public FacilityData Facilities { get; set; }
        public InjuryData Injuries { get; set; }
        private readonly StaffData _staff;
        private readonly Dictionary<PlayerData, DateTime> _lastStart = new(), _lastPitch = new();
        private readonly Dictionary<PlayerData, int> _lastPitches = new();
        private readonly Dictionary<PlayerData, DateTime> _lastGame = new();
        private readonly GameRandom _random = new GameRandom(20270325);
        private readonly GameRandom _futuresRandom = new GameRandom(20270320);

        public LeagueSimulation(RosterData own, TradeMarket trade, StaffData staff, int year)
        {
            _staff = staff;
            Clubs.Add(new LeagueClub { Id = 0, Roster = own });
            foreach (var club in trade.Clubs) Clubs.Add(new LeagueClub { Id = Clubs.Count, Rival = club, Roster = club.Roster });
            Seasons.Add(new LeagueSeason(year, Clubs));
            Futures = new FuturesLeague(Clubs, year);
        }
        public LeagueSeason LastCompleted => Seasons.LastOrDefault(s => s.Complete);
        public LeagueAdvanceReport Advance(DateTime from, DateTime to)
        {
            var report = new LeagueAdvanceReport { From = from, To = to };
            while (true)
            {
                // 날짜순으로 두 리그를 함께 진행한다. 같은 날에는 1군을 우선 처리한다.
                var pending = Current.Schedule.Concat(Futures.Current.Schedule)
                    .Where(g => !g.Played && g.Date < to).OrderBy(g => g.Date).ThenBy(g => g.IsFutures ? 1 : 0).ToList();
                foreach (var game in pending)
                {
                    SimulateAndRecord(game, game.IsFutures ? 12 : 11);
                    if (game.IsFutures)
                    {
                        Futures.ApplyResult(game);
                        report.FuturesGames++;
                        if (game.Involves(0))
                        {
                            int result2 = game.ResultFor(0);
                            if (result2 > 0) report.FuturesWins++; else if (result2 < 0) report.FuturesLosses++; else report.FuturesTies++;
                        }
                        continue;
                    }
                    Current.ApplyResult(game);
                    report.LeagueGames++;
                    if (!game.Involves(0)) continue;
                    int result = game.ResultFor(0);
                    if (result > 0) report.Wins++; else if (result < 0) report.Losses++; else report.Ties++;
                    report.Runs += game.Home.Id == 0 ? game.HomeRuns : game.AwayRuns;
                    report.RunsAllowed += game.Home.Id == 0 ? game.AwayRuns : game.HomeRuns;
                }
                if (Current.Complete)
                {
                    if (Current.Postseason == null) Current.Postseason = new PostseasonBracket(Current);
                    // 경기 엔진은 공유하되 정규시즌 기록과 포스트시즌 기록은 분리한다.
                    Current.Postseason.AdvanceUntil(to, SimulateAndRecord, report);
                    if (Current.Awards == null && to >= new DateTime(Current.Year, 11, 20))
                    {
                        Current.Awards = new ChampionshipAwards(Current, Seasons);
                        report.AwardsPublished = true;
                    }
                }
                if (Current.Year >= to.Year || !Current.Complete || Current.Postseason == null || !Current.Postseason.Complete) break;
                Seasons.Add(new LeagueSeason(Current.Year + 1, Clubs, Current.FinalSeasonOrder().Select(t => t.Club.Id)));
                Futures.StartSeason(Current.Year);
                _lastStart.Clear(); _lastPitch.Clear(); _lastPitches.Clear(); _lastGame.Clear();
            }
            Injuries?.AdvanceTo(to);
            Business?.AdvanceTo(to);
            if (report.OwnGames > 0) LatestReport = report;
            return report;
        }

        private sealed class Runner
        {
            public BattingLine Batter;
            public PitchingLine Responsible;
            public bool Unearned;
        }
        private sealed class TeamGame
        {
            public LeagueClub Club;
            public List<BattingLine> Batters;
            public List<PitchingLine> Pitchers;
            public List<PlayerData> Arms;
            public int BatIndex, Runs;
            public PitchingLine Active;
            public int Manager;
            public float Preparation, Chemistry;
        }

        private static float Clamp(float x, float min, float max) => Math.Max(min, Math.Min(max, x));
        private static float HitterValue(PlayerData p) => p.Contact * 0.34f + p.Power * 0.33f + p.Discipline * 0.23f + p.Athleticism * 0.10f - p.TrainingFatigue * 0.08f + ClubhouseData.PerformanceModifier(p) * .25f;
        private static float PitcherValue(PlayerData p) => p.Stuff * 0.38f + p.Control * 0.35f + p.Velocity * 0.27f - p.TrainingFatigue * 0.08f + ClubhouseData.PerformanceModifier(p) * .25f;
        private int Rest(Dictionary<PlayerData, DateTime> map, PlayerData p, DateTime date) =>
            map.TryGetValue(p, out var last) ? Math.Max(0, (date - last).Days) : 99;
        private float Wear(PlayerData p, DateTime date)
        {
            int days = Rest(_lastPitch, p, date);
            return days >= 4 ? 0 : (_lastPitches.TryGetValue(p, out int count) ? count : 0) * (4 - days) / 4f;
        }
        private List<PlayerData> Available(LeagueClub club, bool pitchers, DateTime date, bool futures)
        {
            bool Eligible(PlayerData p) => !p.Retired && p.IsPitcher == pitchers && p.DraftEntrySeason <= date.Year && p.ContractYears > 0 &&
                (Injuries == null || !Injuries.IsUnavailable(p, date)) &&
                (!_lastGame.TryGetValue(p, out var last) || last != date);
            var available = (futures ? club.Roster.SecondTeam : club.Roster.FirstTeam).Where(Eligible).Distinct().ToList();
            if (futures) return available; // 2군 전용, 1군 선수 임시 차출 금지.
            int minimum = pitchers ? 5 : 9;
            if (available.Count < minimum) available.AddRange(club.Roster.SecondTeam.Where(Eligible).Take(minimum - available.Count));
            return available.Distinct().ToList();
        }
        private PlayerData Starter(LeagueClub club, DateTime date, bool futures)
        {
            var arms = Available(club, true, date, futures);
            var rotation = arms.Where(p => p.PrimaryPosition == "SP").OrderByDescending(PitcherValue).Take(5).ToList();
            if (rotation.Count < 5) rotation.AddRange(arms.Where(p => !rotation.Contains(p)).OrderByDescending(p => PitcherValue(p) + p.Stamina * 0.12f).Take(5 - rotation.Count));
            return rotation.OrderByDescending(p => Rest(_lastStart, p, date) >= 5 ? 1000f + PitcherValue(p) - Wear(p, date) * 0.35f :
                Rest(_lastStart, p, date) * 100f + PitcherValue(p) - Wear(p, date)).FirstOrDefault();
        }
        private float FieldFit(PlayerData p, string position)
        {
            if (position == "DH") return 0f;
            if (p.PrimaryPosition == position) return 20f;
            if (p.PositionSkills.Any(x => x.StartsWith(position + " ", StringComparison.Ordinal))) return 12f;
            return -18f;
        }
        private TeamGame BuildTeam(LeagueClub club, PlayerData starter, PlayerData opposingStarter, BallGame game, List<BattingLine> batting, List<PitchingLine> pitching)
        {
            var available = Available(club, false, game.Date, game.IsFutures);
            var selected = new List<BattingLine>();
            int tactics = club.Id == 0 ? _staff.GetByRole(game.IsFutures ? StaffRole.DevelopmentDirector : StaffRole.Manager)?.Tactics ?? 50 : club.Rival.Negotiation;
            float preparation = club.Id == 0 ? Facilities?.AnalyticsPreparation(game.Date) ?? 0f : 0f;
            if (club.Id == 0) tactics = Math.Min(99, tactics + (int)preparation);
            // 수비 포지션을 먼저 채우고, 출루·장타 능력을 바탕으로 타순을 정한다.
            foreach (string position in new[] { "C", "SS", "2B", "CF", "3B", "RF", "LF", "1B", "DH" })
            {
                var pick = available.Where(p => selected.All(b => b.Player != p))
                    .OrderByDescending(p => HitterValue(p) + FieldFit(p, position) + (game.IsFutures ? Math.Min(8f, Rest(_lastGame, p, game.Date) * 2f) + (p.Age <= 24 ? 2.5f : 0f) : 0f) +
                    (opposingStarter != null && p.BatSide != opposingStarter.ThrowHand ? 1.5f : 0f)).FirstOrDefault();
                if (pick != null) selected.Add(new BattingLine { Player = pick, Position = position });
            }
            var lineup = new List<BattingLine>();
            var remaining = new List<BattingLine>(selected);
            for (int spot = 0; spot < selected.Count; spot++)
            {
                var b = remaining.OrderByDescending(x => spot == 0 ? x.Player.Discipline * 0.45f + x.Player.Contact * 0.35f + x.Player.Athleticism * 0.20f :
                    spot == 1 ? x.Player.Contact * 0.55f + x.Player.Discipline * 0.45f :
                    spot >= 2 && spot <= 4 ? x.Player.Power * 0.65f + x.Player.Contact * 0.35f : HitterValue(x.Player)).First();
                lineup.Add(b); remaining.Remove(b);
            }
            batting.AddRange(lineup);
            var team = new TeamGame { Club = club, Batters = batting, Pitchers = pitching, Arms = Available(club, true, game.Date, game.IsFutures), Manager = tactics, Preparation = preparation, Chemistry = ClubhouseData.CohesionModifier(club.Roster, game.IsFutures) };
            if (starter != null)
            {
                team.Active = new PitchingLine { Player = starter, Starts = 1 };
                pitching.Add(team.Active);
            }
            return team;
        }

        private void ChooseReliever(TeamGame defense, int inning, int lead, int runnersOn, DateTime date)
        {
            var active = defense.Active;
            if (active == null) return;
            int pitchLimit = active.Starts > 0 ? (int)(62 + active.Player.Stamina * 0.53f - Wear(active.Player, date) * 0.22f) :
                (int)(15 + active.Player.Stamina * 0.21f);
            int hook = Math.Max(1, 5 - (defense.Manager - 50) / 18);
            bool change = active.Pitches >= pitchLimit || (active.Starts > 0 && active.R >= hook && active.Pitches >= 45) ||
                (inning >= 9 && lead > 0 && lead <= 3 && active.Outs >= 3 && active.Pitches >= 25);
            if (!change) return;
            var arm = defense.Arms.Where(p => defense.Pitchers.All(x => x.Player != p))
                .OrderByDescending(p => PitcherValue(p) - Wear(p, date) * 0.72f +
                    (p.PrimaryPosition != "SP" ? 8 : -8) + (inning >= 9 && lead > 0 && lead <= 3 && p.PrimaryPosition == "CP" ? 14 : 0))
                .FirstOrDefault();
            if (arm == null) return;
            active.ExitLead = lead;
            defense.Active = new PitchingLine { Player = arm, SaveOpportunity = lead > 0 && (lead <= 3 || lead <= runnersOn + 2) };
            defense.Pitchers.Add(defense.Active);
        }

        private void SimulateAndRecord(BallGame game, int maxInnings)
        {
            Injuries?.AdvanceTo(game.Date.AddDays(1));
            if (!game.IsFutures) Business?.AdvanceTo(game.Date);
            Simulate(game, maxInnings);
            if (!game.Forfeit)
            {
                foreach (var bat in game.AwayBatters.Concat(game.HomeBatters)) _lastGame[bat.Player] = game.Date;
                foreach (var arm in game.AwayPitchers.Concat(game.HomePitchers)) _lastGame[arm.Player] = game.Date;
            }
            if (!game.IsFutures) Business?.RecordGame(game);
            ClubhouseData.RecordGame(game, Injuries);
            Injuries?.RecordGame(game);
        }

        private void Simulate(BallGame game, int maxInnings)
        {
            var awayStarter = Starter(game.Away, game.Date, game.IsFutures); var homeStarter = Starter(game.Home, game.Date, game.IsFutures);
            var away = BuildTeam(game.Away, awayStarter, homeStarter, game, game.AwayBatters, game.AwayPitchers);
            var home = BuildTeam(game.Home, homeStarter, awayStarter, game, game.HomeBatters, game.HomePitchers);
            if (away.Batters.Count != 9 || home.Batters.Count != 9 || away.Active == null || home.Active == null)
            {
                game.Forfeit = true;
                bool a = away.Batters.Count == 9 && away.Active != null, h = home.Batters.Count == 9 && home.Active != null;
                game.AwayRuns = a && !h ? 9 : 0; game.HomeRuns = h && !a ? 9 : 0;
                game.AwayBatters.Clear(); game.HomeBatters.Clear(); game.AwayPitchers.Clear(); game.HomePitchers.Clear();
                return;
            }
            for (int inning = 1; inning <= maxInnings; inning++)
            {
                int a = away.Runs; PlayHalf(away, home, inning, false, game.Date, game.IsFutures); game.AwayInnings.Add(away.Runs - a);
                if (inning >= 9 && home.Runs > away.Runs) { game.HomeInnings.Add(-1); break; }
                int h = home.Runs; PlayHalf(home, away, inning, true, game.Date, game.IsFutures); game.HomeInnings.Add(home.Runs - h);
                if (inning >= 9 && away.Runs != home.Runs) break;
            }
            game.AwayRuns = away.Runs; game.HomeRuns = home.Runs;
            if (away.Runs != home.Runs)
            {
                var winner = away.Runs > home.Runs ? away : home;
                var loser = winner == away ? home : away;
                // 승패투수는 선발 5이닝 요건과 투구 기여도를 사용한 프로토타입 판정.
                var winning = winner.Pitchers[0].Outs >= 15 ? winner.Pitchers[0] : winner.Pitchers.OrderByDescending(x => x.Outs).ThenBy(x => x.R).First();
                winning.W++;
                loser.Pitchers.OrderByDescending(x => x.R).ThenByDescending(x => x.Outs).First().L++;
                var last = winner.Pitchers.Last();
                if (last != winning && last.Outs > 0 && !last.BlownLead && (last.SaveOpportunity || last.Outs >= 9)) last.Saves++;
            }
            foreach (var team in new[] { away, home })
                foreach (var arm in team.Pitchers.Take(Math.Max(0, team.Pitchers.Count - 1)))
                    if (arm.W == 0 && arm.Outs > 0 && arm.SaveOpportunity && !arm.BlownLead && arm.ExitLead > 0) arm.Holds++;
            foreach (var arm in away.Pitchers.Concat(home.Pitchers))
            {
                _lastPitch[arm.Player] = game.Date; _lastPitches[arm.Player] = arm.Pitches;
                if (arm.Starts > 0) _lastStart[arm.Player] = game.Date;
            }
        }

        private void PlayHalf(TeamGame offense, TeamGame defense, int inning, bool home, DateTime date, bool futures = false)
        {
            var random = futures ? _futuresRandom : _random;
            var bases = new Runner[3];
            if (futures && inning >= 10)
            {
                ChooseReliever(defense, inning, defense.Runs - offense.Runs, 2, date);
                int count = offense.Batters.Count;
                int next = offense.BatIndex % count;
                // 선행하는 두 타순을 무사 1·2루에 배치한다. 자동 주자의 득점은 비자책.
                bases[0] = new Runner { Batter = offense.Batters[(next + count - 1) % count], Responsible = defense.Active, Unearned = true };
                bases[1] = new Runner { Batter = offense.Batters[(next + count - 2) % count], Responsible = defense.Active, Unearned = true };
            }
            int outs = 0, plate = 0;
            int walkOff = home && inning >= 9 ? defense.Runs + 1 : -1;
            void Run(Runner runner, BattingLine batter, bool homer = false)
            {
                if (runner == null || (!homer && walkOff >= 0 && offense.Runs >= walkOff)) return;
                offense.Runs++; runner.Batter.R++;
                if (offense.Runs >= defense.Runs && defense.Active.SaveOpportunity) defense.Active.BlownLead = true;
                runner.Responsible.R++; if (!runner.Unearned) runner.Responsible.ER++; // 자동 승부치기 주자는 비자책
                if (batter != null) batter.RBI++;
            }
            while (outs < 3 && plate < 100 && (walkOff < 0 || offense.Runs < walkOff))
            {
                ChooseReliever(defense, inning, defense.Runs - offense.Runs, bases.Count(b => b != null), date);
                var p = defense.Active;
                var pitcher = p.Player;
                if (bases[0] != null && bases[1] == null && random.NextDouble() < 0.014 + Math.Max(0, bases[0].Batter.Player.Athleticism - 60) * 0.0012)
                {
                    float steal = Clamp(0.66f + (bases[0].Batter.Player.Athleticism - 60) * 0.006f - (pitcher.Control - 65) * 0.0015f, 0.45f, 0.88f);
                    if (random.NextDouble() < steal) { bases[0].Batter.SB++; bases[1] = bases[0]; bases[0] = null; }
                    else { bases[0].Batter.CS++; bases[0] = null; outs++; p.Outs++; if (outs == 3) break; }
                }
                var b = offense.Batters[offense.BatIndex++ % offense.Batters.Count];
                var batter = b.Player; b.PA++; plate++;
                var runner = new Runner { Batter = b, Responsible = p };
                float fatigue = Math.Max(0, p.Pitches - (p.Starts > 0 ? 65 : 18)) * 0.11f + Wear(pitcher, date) * 0.025f;
                float pitchMood = ClubhouseData.PerformanceModifier(pitcher) + defense.Chemistry;
                float batMood = ClubhouseData.PerformanceModifier(batter) + offense.Chemistry;
                float stuff = (pitcher.Stuff * 0.65f + pitcher.Velocity * 0.35f) - fatigue + pitchMood;
                float contact = batter.Contact - batter.TrainingFatigue * 0.055f + offense.Preparation + batMood;
                float discipline = batter.Discipline + offense.Preparation * 0.5f + batMood * .5f;
                float command = pitcher.Control + defense.Preparation + pitchMood * .6f;
                float platoon = batter.BatSide == "양" || batter.BatSide != pitcher.ThrowHand ? 0.012f : -0.006f;
                float k = Clamp(0.184f + (stuff - contact) * 0.0027f - (discipline - 68) * 0.0007f, 0.075f, 0.35f);
                float bb = Clamp(0.082f + (discipline - 68) * 0.0014f - (command - fatigue - 68) * 0.0018f, 0.035f, 0.18f);
                float hp = 0.008f;
                float hr = Clamp(0.027f + (batter.Power - 68) * 0.00115f - (stuff - 68) * 0.0006f, 0.007f, 0.075f);
                float triple = Clamp(0.005f + (batter.Athleticism - 68) * 0.00019f, 0.001f, 0.012f);
                float dbl = Clamp(0.044f + (batter.Power - 68) * 0.00055f + (contact - 68) * 0.00045f, 0.022f, 0.085f);
                float single = Clamp(0.159f + (contact - 68) * 0.0021f - (stuff - 68) * 0.0010f + platoon + (home ? 0.006f : 0), 0.07f, 0.26f);
                double roll = random.NextDouble();
                p.Pitches += random.Next(2, 7);
                if (roll < k) { b.AB++; b.K++; p.K++; outs++; p.Outs++; continue; }
                roll -= k;
                if (roll < bb + hp)
                {
                    if (roll < bb) { b.BB++; p.BB++; } else { b.HBP++; p.HBP++; }
                    if (bases[0] != null)
                    {
                        if (bases[1] != null) { if (bases[2] != null) Run(bases[2], b); bases[2] = bases[1]; }
                        bases[1] = bases[0];
                    }
                    bases[0] = runner; continue;
                }
                roll -= bb + hp;
                if (roll < hr)
                {
                    b.AB++; b.H++; b.HR++; p.H++; p.HR++;
                    for (int i = 2; i >= 0; i--) { Run(bases[i], b, true); bases[i] = null; }
                    Run(runner, b, true); continue;
                }
                roll -= hr;
                if (roll < triple)
                {
                    b.AB++; b.H++; b.Triples++; p.H++;
                    for (int i = 2; i >= 0; i--) { Run(bases[i], b); bases[i] = null; }
                    bases[2] = runner; continue;
                }
                roll -= triple;
                if (roll < dbl)
                {
                    b.AB++; b.H++; b.Doubles++; p.H++;
                    Run(bases[2], b); Run(bases[1], b);
                    bases[2] = bases[0]; bases[0] = null;
                    if (bases[2] != null && random.NextDouble() < 0.42) { Run(bases[2], b); bases[2] = null; }
                    bases[1] = runner; continue;
                }
                roll -= dbl;
                if (roll < single)
                {
                    b.AB++; b.H++; p.H++; Run(bases[2], b);
                    bases[2] = bases[1];
                    if (bases[2] != null && random.NextDouble() < 0.60) { Run(bases[2], b); bases[2] = null; }
                    bases[1] = bases[0]; bases[0] = runner; continue;
                }
                if (outs < 2 && bases[0] != null && random.NextDouble() < 0.12)
                {
                    b.AB++; b.GIDP++; bases[0] = null; outs += 2; p.Outs += 2; continue;
                }
                if (outs < 2 && bases[2] != null && random.NextDouble() < 0.19)
                {
                    b.SF++; Run(bases[2], b); bases[2] = null;
                }
                else b.AB++;
                outs++; p.Outs++;
            }
        }
    }
}
