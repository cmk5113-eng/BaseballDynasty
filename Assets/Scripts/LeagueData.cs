using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class LeagueClub
    {
        public int Id;
        public int OriginalIndex = -1; // permanent fictional club identity; -1 for ad-hoc fixtures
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

    // Only aggregate opportunities, not play-by-play events, are saved.
    public sealed class FieldingLine
    {
        public int Chances, Converted, SecondaryChances, SecondarySuccesses;
        public float ExpectedOuts, RangeRuns, SecondaryRuns;
        public float OutsAboveExpected => Converted - ExpectedOuts;
        public void RecordRange(bool converted, float expected)
        {
            Chances++; if (converted) Converted++;
            ExpectedOuts += expected;
            RangeRuns += ((converted ? 1f : 0f) - expected) * .75f;
        }
        public void RecordSecondary(bool success, float expected, float runWeight)
        {
            SecondaryChances++; if (success) SecondarySuccesses++;
            SecondaryRuns += ((success ? 1f : 0f) - expected) * runWeight;
        }
        public void Add(FieldingLine other)
        {
            if (other == null) return;
            Chances += other.Chances; Converted += other.Converted; ExpectedOuts += other.ExpectedOuts;
            SecondaryChances += other.SecondaryChances; SecondarySuccesses += other.SecondarySuccesses;
            RangeRuns += other.RangeRuns; SecondaryRuns += other.SecondaryRuns;
        }
    }

    public sealed class BattingLine
    {
        public PlayerData Player;
        public string Position;
        // Nonzero lineup slot marks the new substitution-aware game record; legacy lines retain zero.
        public int LineupSlot, EntryInning, FieldingOuts, SH;
        public string EntryRole;
        public FieldingLine Defense; // null for older saves and players with no tracked opportunities
        public float ParkRunDelta; // sum of PA * (effective run factor - 1)
        public FieldingLine FieldingRecord() => Defense ??= new FieldingLine();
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
            SB += b.SB; CS += b.CS; SF += b.SF; GIDP += b.GIDP; SH += b.SH;
            if (b.Defense != null) FieldingRecord().Add(b.Defense);
            ParkRunDelta += b.ParkRunDelta;
        }
    }

    public sealed class PitchingLine
    {
        public PlayerData Player;
        public int Outs, H, HR, BB, HBP, K, R, ER, Pitches, W, L, Saves, Holds, Starts;
        public bool SaveOpportunity, BlownLead;
        public float ParkRunOutDelta, ParkHrOutDelta, ParkWalkOutDelta;
        public int ExitLead;
        public float ERA => Outs == 0 ? 0f : 27f * ER / Outs;
        public float WHIP => Outs == 0 ? 0f : 3f * (H + BB) / Outs;
        public string IP => (Outs / 3) + "." + (Outs % 3);
        public void Add(PitchingLine p)
        {
            Outs += p.Outs; H += p.H; HR += p.HR; BB += p.BB; HBP += p.HBP; K += p.K;
            R += p.R; ER += p.ER; Pitches += p.Pitches; W += p.W; L += p.L; Saves += p.Saves; Holds += p.Holds; Starts += p.Starts;
            ParkRunOutDelta += p.ParkRunOutDelta; ParkHrOutDelta += p.ParkHrOutDelta; ParkWalkOutDelta += p.ParkWalkOutDelta;
        }
    }

    public sealed class SeasonPlayerRecord
    {
        public PlayerData Player;
        public int BattingGames, PitchingGames;
        public BattingLine Batting = new();
        public PitchingLine Pitching = new();
        public int LastClubId;
        public int FirstAge, FirstServiceSeasons;
        public readonly Dictionary<string, int> PositionOuts = new();
        public int DhPA;
        // Null in pre-fielding saves. A multi-position player's actual opportunities are separated.
        public Dictionary<string, FieldingLine> FieldingByPosition;
        public void RecordFielding(string position, FieldingLine line)
        {
            if (line == null || string.IsNullOrEmpty(position) || position == "DH") return;
            if (FieldingByPosition == null) FieldingByPosition = new Dictionary<string, FieldingLine>();
            if (!FieldingByPosition.TryGetValue(position, out var total))
            {
                total = new FieldingLine(); FieldingByPosition.Add(position, total);
            }
            total.Add(line);
        }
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
        public bool PopularitySettled;
        public bool Forfeit;
        public bool IsFutures;
        public int PostseasonStage = -1;
        public MatchBusinessRecord Business;
        public GameEnvironment Environment;
        public readonly List<InjuryEpisode> Injuries = new();
        // v55 retains the original field names in the legacy wire layout via
        // SessionGraph.SavedFieldName. Only closed, immutable seasons are packed.
        internal ManagerGameReport _tacticalReport;
        internal List<int> _awayInnings = new(), _homeInnings = new();
        internal List<BattingLine> _awayBatters = new(), _homeBatters = new();
        internal List<PitchingLine> _awayPitchers = new(), _homePitchers = new();
        internal HistoricalGameReferences _archiveReferences;
        internal byte[] _archiveBytes;
        // Runtime-only slice: v59 writes its portable chunk ID and offset instead.
        [NonSerialized] internal HistoricalArchiveSlice _archiveSlice;
        public bool IsArchived => _archiveBytes != null || _archiveSlice != null;
        internal int ArchiveByteCount => _archiveBytes?.Length ?? _archiveSlice?.Length ?? 0;
        internal byte[] ReadArchiveBytes() => _archiveBytes ?? _archiveSlice?.Read();
        internal void MoveArchiveToDisk(HistoricalArchiveSlice slice)
        {
            if (!IsArchived || slice == null || slice.Length != ArchiveByteCount)
                throw new System.IO.InvalidDataException("경기 보관 위치가 잘못되었습니다.");
            _archiveSlice = slice;
            _archiveBytes = null;
        }
        internal bool ArchiveShapeValid => IsArchived
            ? Played && ArchiveByteCount > 0 && ArchiveByteCount <= 1024 * 1024 &&
                (_archiveSlice == null || (_archiveBytes == null && _archiveSlice.Valid)) &&
                _archiveReferences?.Players != null && _archiveReferences.Texts != null &&
                _awayInnings == null && _homeInnings == null && _awayBatters == null && _homeBatters == null &&
                _awayPitchers == null && _homePitchers == null && _tacticalReport == null
            : _archiveReferences == null && _awayInnings != null && _homeInnings != null &&
                _awayBatters != null && _homeBatters != null && _awayPitchers != null && _homePitchers != null;
        private HistoricalGameView Archived => HistoricalGameArchive.View(this, _archiveReferences);
        public ManagerGameReport TacticalReport
        {
            get => IsArchived ? Archived.Tactical : _tacticalReport;
            set
            {
                if (IsArchived) throw new InvalidOperationException("완료 시즌의 경기 기록은 변경할 수 없습니다.");
                _tacticalReport = value;
            }
        }
        public List<int> AwayInnings => IsArchived ? Archived.AwayInnings : _awayInnings;
        public List<int> HomeInnings => IsArchived ? Archived.HomeInnings : _homeInnings; // -1 = 공격하지 않음
        public List<BattingLine> AwayBatters => IsArchived ? Archived.AwayBatters : _awayBatters;
        public List<BattingLine> HomeBatters => IsArchived ? Archived.HomeBatters : _homeBatters;
        public List<PitchingLine> AwayPitchers => IsArchived ? Archived.AwayPitchers : _awayPitchers;
        public List<PitchingLine> HomePitchers => IsArchived ? Archived.HomePitchers : _homePitchers;
        internal void SetArchive(HistoricalGameReferences references, byte[] bytes)
        {
            if (!Played || IsArchived || references == null || bytes == null || bytes.Length == 0)
                throw new InvalidOperationException("경기 기록을 보관할 수 없습니다.");
            _archiveReferences = references; _archiveBytes = bytes;
            _awayInnings = null; _homeInnings = null;
            _awayBatters = null; _homeBatters = null;
            _awayPitchers = null; _homePitchers = null;
            _tacticalReport = null;
        }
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
        internal bool GameArchiveComplete;
        public readonly List<BallGame> Schedule;
        public readonly List<ClubStanding> Standings;
        // Only the current and immediately preceding seasons need mutable records.
        // Legacy wire names are preserved by SessionGraph.SavedFieldName.
        private Dictionary<PlayerData, SeasonPlayerRecord> _players = new();
        private Dictionary<PlayerData, SeasonPlayerRecord> _sangmuPlayers = new();
        internal HistoricalSeasonRecords _playerArchive, _sangmuArchive;
        public Dictionary<PlayerData, SeasonPlayerRecord> Players => _playerArchive == null ? _players : _playerArchive.Materialize();
        // 상무 개인 퓨처스 성적은 10개 구단의 순위/경기 기록과 분리한다.
        public Dictionary<PlayerData, SeasonPlayerRecord> SangmuPlayers
        {
            get => _sangmuArchive == null ? _sangmuPlayers : _sangmuArchive.Materialize();
            set
            {
                if (_sangmuArchive != null) throw new InvalidOperationException("완료 시즌 기록은 변경할 수 없습니다.");
                _sangmuPlayers = value;
            }
        }
        public IEnumerable<PlayerData> PlayerKeys => _playerArchive == null ? _players.Keys.AsEnumerable() : _playerArchive.Keys;
        public IEnumerable<PlayerData> SangmuPlayerKeys => _sangmuArchive == null ? _sangmuPlayers.Keys.AsEnumerable() : _sangmuArchive.Keys;
        public bool SeasonRecordsArchived => _playerArchive != null;
        public int ArchivedRecordCount => (_playerArchive?.Keys.Length ?? 0) + (_sangmuArchive?.Keys.Length ?? 0);
        public long ArchivedRecordBytes => (long)(_playerArchive?.Bytes.Length ?? 0) + (_sangmuArchive?.Bytes.Length ?? 0);
        public SeasonPlayerRecord SangmuRecord(PlayerData player) => _sangmuArchive != null ? _sangmuArchive.Find(player) :
            _sangmuPlayers.TryGetValue(player, out var record) ? record : null;

        internal void ArchiveRecords()
        {
            if (SeasonRecordsArchived || !Complete || (Postseason != null && !Postseason.Complete)) return;
            // Build both before discarding either mutable dictionary.
            var major = HistoricalGameArchive.PackRecords(_players);
            var sangmu = HistoricalGameArchive.PackRecords(_sangmuPlayers);
            _playerArchive = major; _sangmuArchive = sangmu;
            _players = null; _sangmuPlayers = null;
        }

        internal bool RecordArchiveShapeValid => _playerArchive == null
            ? _sangmuArchive == null && _players != null && _sangmuPlayers != null
            : Complete && (Postseason == null || Postseason.Complete) && _players == null && _sangmuPlayers == null &&
                _playerArchive.ShapeValid && _sangmuArchive != null && _sangmuArchive.ShapeValid;
        public int GamesPlayed { get; private set; }
        public bool Complete => GamesPlayed == Schedule.Count;
        public PostseasonBracket Postseason { get; internal set; }
        public ChampionshipAwards Awards { get; internal set; }
        private List<int> _finalOrder;
        private readonly Dictionary<int, int> _priorRank;
        public LeagueSeason(int year, IReadOnlyList<LeagueClub> clubs, IEnumerable<int> priorOrder = null, bool futures = false)
        {
            Year = year; IsFutures = futures;
            _priorRank = (priorOrder ?? clubs.OrderBy(c => c.OriginalIndex >= 0 ? c.OriginalIndex : c.Id).Select(c => c.Id)).Select((id, rank) => new { id, rank }).ToDictionary(x => x.id, x => x.rank);
            Standings = clubs.Select(c => new ClubStanding { Club = c }).ToList();
            Schedule = futures ? FuturesLeague.BuildSchedule(year, clubs) : BuildSchedule(year, clubs);
        }
        public List<ClubStanding> Ranked()
        {
            if (_finalOrder != null) return _finalOrder.Select(id => Standings[id]).ToList();
            return Rank(Standings);
        }
        public List<ClubStanding> DivisionRanked(int division) => Rank(Standings.Where(s => FuturesLeague.Division(s.Club) == division));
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
        public SeasonPlayerRecord Record(PlayerData player) => _playerArchive != null ? _playerArchive.Find(player) :
            _players.TryGetValue(player, out var entry) ? entry : null;
        public IEnumerable<BallGame> OwnGames => Schedule.Where(g => g.Involves(0));
        public float GamesBehind(ClubStanding club)
        {
            var first = IsFutures ? DivisionRanked(FuturesLeague.Division(club.Club))[0] : Ranked()[0];
            return ((first.Wins - club.Wins) + (club.Losses - first.Losses)) / 2f;
        }
        public int ApproxWrcPlus(BattingLine b)
        {
            return new LeagueAnalytics(this).WrcPlus(b);
        }
        public void ApplyResult(BallGame game)
        {
            if (game.Played) return;
            if (SeasonRecordsArchived) throw new InvalidOperationException("완료 시즌 기록은 변경할 수 없습니다.");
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
                var s = Get(line.Player, club); s.BattingGames++; s.Batting.Add(line); s.RecordPosition(line.Position, line.LineupSlot > 0 ? line.FieldingOuts : pitching.Sum(p => p.Outs), line.PA);
                s.RecordFielding(line.Position, line.Defense);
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
            if (SeasonRecordsArchived) throw new InvalidOperationException("완료 시즌 기록은 변경할 수 없습니다.");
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
            var wheel = clubs.OrderBy(c => c.OriginalIndex >= 0 ? c.OriginalIndex : c.Id).Select(c => c.Id).ToList();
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

    public sealed partial class LeagueSimulation
    {
        public readonly List<LeagueClub> Clubs = new();
        public readonly List<LeagueSeason> Seasons = new();
        public readonly FuturesLeague Futures;
        public LeagueSeason Current => Seasons[Seasons.Count - 1];
        public LeagueAdvanceReport LatestReport { get; private set; }
        public BusinessData Business { get; set; }
        public FacilityData Facilities { get; set; }
        public InjuryData Injuries { get; set; }
        public MatchSupportData MatchSupport = new();
        private readonly StaffData _staff;
        private readonly Dictionary<PlayerData, DateTime> _lastStart = new(), _lastPitch = new();
        private readonly Dictionary<PlayerData, int> _lastPitches = new();
        public Dictionary<PlayerData, List<PitchWork>> RecentPitchWorkload = new();
        private readonly Dictionary<PlayerData, DateTime> _lastGame = new();
        private readonly GameRandom _random = new GameRandom(20270325);
        private readonly GameRandom _futuresRandom = new GameRandom(20270320);

        public LeagueSimulation(RosterData own, TradeMarket trade, StaffData staff, int year, int ownerIndex = 0)
        {
            _staff = staff;
            Clubs.Add(new LeagueClub { Id = 0, OriginalIndex = ownerIndex, Roster = own });
            foreach (var club in trade.Clubs) Clubs.Add(new LeagueClub { Id = Clubs.Count,
                OriginalIndex = StartingClubCatalog.SwapSlot(Clubs.Count, ownerIndex), Rival = club, Roster = club.Roster });
            Seasons.Add(new LeagueSeason(year, Clubs));
            Futures = new FuturesLeague(Clubs, year);
        }
        public LeagueSeason LastCompleted => Seasons.LastOrDefault(s => s.Complete);
        // Past games use their immutable environment snapshot; previews never advance random state.
        public GameEnvironment EnvironmentFor(BallGame game) => game.Environment ?? (game.Played ? null : ParkWeatherModel.Create(game.Home,Facilities,game.Date,game.IsFutures));
        public LeagueAdvanceReport Advance(DateTime from, DateTime to, bool startNextSeason = true)
        {
            var report = new LeagueAdvanceReport { From = from, To = to };
            PlayerPopularity.InitializeRosters(this);
            DateTime popularityCursor = from;
            void AdvancePopularity(DateTime date)
            {
                if (date <= popularityCursor) return;
                PlayerPopularity.AdvanceCalendar(this, popularityCursor, date);
                popularityCursor = date;
            }
            while (true)
            {
                // 날짜순으로 두 리그를 함께 진행한다. 같은 날에는 1군을 우선 처리한다.
                var pending = Current.Schedule.Concat(Futures.Current.Schedule)
                    .Where(g => !g.Played && g.Date < to).OrderBy(g => g.Date).ThenBy(g => g.IsFutures ? 1 : 0).ToList();
                DateTime warDay=default;
                foreach (var game in pending)
                {
                    // Settle the milestone after all first-team games of a day,
                    // including every day traversed during fast-forward.
                    if(warDay!=default&&game.Date.Date!=warDay)
                    {
                        CareerWarMilestones.Refresh(this);
                        warDay=default;
                    }
                    AdvancePopularity(game.Date);
                    SimulateAndRecord(game, game.IsFutures ? 12 : 11);
                    if (game.IsFutures)
                    {
                        Futures.ApplyResult(game);
                        Futures.RecordSangmuDay(game.Date, Injuries);
                        report.FuturesGames++;
                        if (game.Involves(0))
                        {
                            int result2 = game.ResultFor(0);
                            if (result2 > 0) report.FuturesWins++; else if (result2 < 0) report.FuturesLosses++; else report.FuturesTies++;
                        }
                        continue;
                    }
                    Current.ApplyResult(game);
                    warDay=game.Date.Date;
                    report.LeagueGames++;
                    if (!game.Involves(0)) continue;
                    int result = game.ResultFor(0);
                    if (result > 0) report.Wins++; else if (result < 0) report.Losses++; else report.Ties++;
                    report.Runs += game.Home.Id == 0 ? game.HomeRuns : game.AwayRuns;
                    report.RunsAllowed += game.Home.Id == 0 ? game.AwayRuns : game.HomeRuns;
                }
                if(warDay!=default)CareerWarMilestones.Refresh(this);
                if (Current.Complete)
                {
                    if (Current.Postseason == null) Current.Postseason = new PostseasonBracket(Current);
                    // 경기 엔진은 공유하되 정규시즌 기록과 포스트시즌 기록은 분리한다.
                    Current.Postseason.AdvanceUntil(to, (game, innings) => { AdvancePopularity(game.Date); SimulateAndRecord(game, innings); }, report);
                    if (Current.Awards == null && to >= new DateTime(Current.Year, 11, 20))
                    {
                        var awardsDate = new DateTime(Current.Year, 11, 20);
                        AdvancePopularity(awardsDate);
                        Business?.AdvanceTo(awardsDate);
                        Current.Awards = new ChampionshipAwards(Current, Seasons);
                        PlayerPopularity.AwardSeason(Current, awardsDate);
                        Business?.RecordSeasonHistory(Current, awardsDate);
                        report.AwardsPublished = true;
                    }
                }
                if (!startNextSeason || Current.Year >= to.Year || !Current.Complete || Current.Postseason == null || !Current.Postseason.Complete) break;
                Seasons.Add(new LeagueSeason(Current.Year + 1, Clubs, Current.FinalSeasonOrder().Select(t => t.Club.Id)));
                Futures.StartSeason(Current.Year);
                _lastStart.Clear(); _lastPitch.Clear(); _lastPitches.Clear(); _lastGame.Clear();
                // Offseason recovery: no short-term workload survives the winter.
                RecentPitchWorkload.Clear();
            }
            AdvancePopularity(to);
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
            public List<BattingLine> Batters, Order;
            public List<PitchingLine> Pitchers;
            public List<PlayerData> Arms, Bench;
            public int BatIndex, Runs, PinchHits, PinchRuns, DefReplacements, Bunts, IntentionalWalks, LastPHInning;
            public PitchingLine Active;
            public ManagerPlan Plan;
            public ManagerGameReport Report;
            public float Preparation, Chemistry, MatchPreparation;
            public readonly Dictionary<PlayerData, float> Form = new();
            public bool AceStarter, HigherRankOpponent, RivalryMatch, ClosingAssignment, Postseason;
        }

        private static float Clamp(float x, float min, float max) => Math.Max(min, Math.Min(max, x));
        private float MatchFormModifier(PlayerData p, DateTime date)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Seasons.Count == 0 && DevDuelContexts.TryGetValue(this, out var duel) && !duel.UseForm) return 0f;
#endif
            return PlayerForm.Modifier(p, date);
        }
        private float GameForm(TeamGame team, PlayerData p, DateTime date)
        {
            if (!team.Form.TryGetValue(p, out var form)) team.Form[p] = form = MatchFormModifier(p, date);
            return form;
        }
        private static float HitterValue(PlayerData p, bool readOnly = false) => p.Contact * 0.34f + p.Power * 0.33f + p.Discipline * 0.23f + p.Athleticism * 0.10f - p.TrainingFatigue * 0.08f - Math.Max(0f,p.TrainingFatigue-65f)*.15f + ClubhouseData.PerformanceModifier(p, readOnly) * .25f;
        private static float PitcherValue(PlayerData p, bool readOnly = false) => p.Stuff * 0.38f + p.Control * 0.35f + p.Velocity * 0.27f - p.TrainingFatigue * 0.08f - Math.Max(0f,p.TrainingFatigue-65f)*.13f + ClubhouseData.PerformanceModifier(p, readOnly) * .25f;
        private int Rest(Dictionary<PlayerData, DateTime> map, PlayerData p, DateTime date) =>
            map.TryGetValue(p, out var last) ? Math.Max(0, (date - last).Days) : 99;
        // Weighted rolling workload includes consecutive-day reliever usage.
        public float Wear(PlayerData p, DateTime date) => Wear(p, date, out _);
        public float Wear(PlayerData p, DateTime date, out int consecutiveDays)
        {
            consecutiveDays = 0;
            if (p == null || !p.IsPitcher) return 0f;
            if (p.PrimaryPosition != "SP")
            {
                float recent;
                if (RecentPitchWorkload.TryGetValue(p, out var reliefLog))
                    recent = PlateAppearanceModel.ReliefRecentWear(reliefLog, date, out consecutiveDays);
                else
                {
                    // Legacy save fallback: only the most recent real appearance
                    // is known, so do not fabricate a consecutive-days streak.
                    int days = _lastPitch.TryGetValue(p, out var last) ? (date.Date - last.Date).Days : 99;
                    int pitches = _lastPitches.TryGetValue(p, out var lastPitchCount) ? lastPitchCount : 0;
                    recent = PlateAppearanceModel.ReliefDailyWear(pitches, days);
                    consecutiveDays = days == 1 && pitches > 0 ? 1 : 0;
                }
                return PlateAppearanceModel.ReliefAdjustedWear(recent, p.Stamina, p.Recovery,
                    PlayerSkillRules.PitchFatigueMultiplier(p));
            }
            if (RecentPitchWorkload.TryGetValue(p, out var log))
            {
                float wear = log.Where(x => x.Date < date).Sum(x =>
                {
                    int days = (date.Date - x.Date.Date).Days;
                    return days == 1 ? x.Pitches * .70f : days == 2 ? x.Pitches * .38f : days == 3 ? x.Pitches * .16f : 0f;
                });
                if (log.Any(x => x.Date.Date == date.Date.AddDays(-1)) && log.Any(x => x.Date.Date == date.Date.AddDays(-2))) wear += 12f;
                return wear * PlayerSkillRules.PitchFatigueMultiplier(p) * PlateAppearanceModel.StaminaWearFactor(p.Stamina);
            }
            // Existing saves have only most recent appearance.
            int rest = Rest(_lastPitch, p, date);
            return rest >= 4 ? 0 : (_lastPitches.TryGetValue(p, out int count) ? count : 0) * (4 - rest) / 4f
                * PlayerSkillRules.PitchFatigueMultiplier(p) * PlateAppearanceModel.StaminaWearFactor(p.Stamina);
        }
        public bool BullpenRestRecommended(PlayerData p, DateTime date)
        {
            if (p == null || !p.IsPitcher || p.PrimaryPosition == "SP") return false;
            var asOf = _lastPitch.TryGetValue(p, out var last) && last.Date == date.Date
                ? date.Date.AddDays(1) : date.Date;
            float wear = Wear(p, asOf, out int consecutiveDays);
            return PlateAppearanceModel.BullpenUsageTier(wear, consecutiveDays, false, false) > 0;
        }

        // UI value is before the next possible appearance; if he has already
        // pitched today, show tomorrow's projected condition explicitly.
        public string BullpenConditionLabel(PlayerData p, DateTime date)
        {
            bool pitchedToday = _lastPitch.TryGetValue(p, out var last) && last.Date == date.Date;
            var asOf = pitchedToday ? date.Date.AddDays(1) : date.Date;
            float wear = Wear(p, asOf, out int consecutiveDays);
            float condition = Clamp(100f - wear, 0f, 100f);
            int tier = PlateAppearanceModel.BullpenUsageTier(wear, consecutiveDays, false, false);
            return (pitchedToday ? "다음 날 예상" : "등판 전") + " 경기 체력 " + condition.ToString("0") +
                " / 100 · 직전 연속 등판 " + consecutiveDays + "일" +
                " · " + (tier == 2 ? "비상 상황 외 휴식" : tier == 1 ? "휴식 권장" : "기용 가능");
        }

        private void NotePitchWork(PlayerData p, DateTime date, int pitches)
        {
            if (pitches <= 0) return;
            if (!RecentPitchWorkload.TryGetValue(p, out var list))
            {
                list = new List<PitchWork>(); RecentPitchWorkload.Add(p, list);
            }
            list.RemoveAll(x => x.Date.Date < date.Date.AddDays(-5));
            var previous = list.FirstOrDefault(x => x.Date.Date == date.Date);
            if (previous == null) list.Add(new PitchWork { Date = date.Date, Pitches = pitches }); else previous.Pitches += pitches;
        }
        private float ObservedForm(PlayerData p, bool futures)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // The duel has no league season, and recorded outcomes must not
            // change the selection criteria for subsequent experiments.
            if (IsDevDuel) return 0f;
#endif
            var r = (futures ? Futures.Current : Current).Record(p);
            if (r == null) return 0;
            return p.IsPitcher ? (r.Pitching.Outs >= 45 ? Clamp((4.35f - r.Pitching.ERA) * 1.5f, -5f, 5f) : 0f) :
                (r.Batting.PA >= 50 ? Clamp((r.Batting.OPS - .71f) * 13f, -5f, 5f) : 0f);
        }
        private float PitchChoice(PlayerData p, ManagerPlan plan, DateTime date, bool futures, bool readOnly = false)
            => PitcherValue(p, readOnly) + ManagerTactics.EvaluationBias(plan, p, date.Year) + ObservedForm(p, futures) * plan.FormWeight + MatchFormModifier(p, date) * .45f +
                (plan.Youth > 0f && p.Age <= 25 ? 2.8f : 0f);
        private float HitChoice(PlayerData p, ManagerPlan plan, DateTime date, bool futures, bool readOnly = false)
            => HitterValue(p, readOnly) + ManagerTactics.EvaluationBias(plan, p, date.Year) + ObservedForm(p, futures) * plan.FormWeight + MatchFormModifier(p, date) * .45f +
                (p.Power - 65f) * (plan.Power - 1f) * .34f + (p.Athleticism - 65f) * (plan.Steal - 1f) * .22f +
                (plan.Youth > 0f && p.Age <= 25 ? 3f : 0f);
        private List<PlayerData> Available(LeagueClub club, bool pitchers, DateTime date, bool futures, bool allReserveBatters = false)
        {
            bool Eligible(PlayerData p) => !p.Retired && !MilitaryRules.IsServing(p, date) && !PlayerLifeEvents.IsSuspended(p,date) && p.IsPitcher == pitchers && p.DraftEntrySeason <= date.Year && p.ContractYears > 0 &&
                (Injuries == null || !Injuries.IsUnavailable(p, date)) &&
                (!_lastGame.TryGetValue(p, out var last) || last != date);
            var available = (futures ? club.Roster.SecondTeam : club.Roster.FirstTeam).Where(Eligible).Distinct().ToList();
            if (futures) return available; // 2군 전용, 1군 선수 임시 차출 금지.
            // Batters are reinforced only if the first-team lineup has a vacancy
            // or an uncovered defensive position. SelectBattingRoster chooses
            // the necessary reserves rather than taking the first names in the farm.
            if (!pitchers)
            {
                if (allReserveBatters) available.AddRange(club.Roster.SecondTeam.Where(Eligible));
            }
            else if (available.Count < 5)
                available.AddRange(club.Roster.SecondTeam.Where(Eligible).Take(5 - available.Count));
            return available.Distinct().ToList();
        }
        private PlayerData Starter(LeagueClub club, DateTime date, bool futures, ManagerPlan plan, bool readOnly = false)
            => StarterWithRank(club, date, futures, plan, out _, readOnly);
        private List<PlayerData> SelectRotation(List<PlayerData> arms, ManagerPlan plan, DateTime date, bool futures, bool readOnly)
        {
            var rotation = arms.Where(p => p.PrimaryPosition == "SP").OrderByDescending(p => PitchChoice(p, plan, date, futures, readOnly)).Take(plan.RotationSize).ToList();
            if (rotation.Count < plan.RotationSize)
                rotation.AddRange(arms.Where(p => !rotation.Contains(p)).OrderByDescending(p => PitchChoice(p, plan, date, futures, readOnly) + p.Stamina * .17f).Take(plan.RotationSize - rotation.Count));
            return rotation;
        }
        private PlayerData StarterWithRank(LeagueClub club, DateTime date, bool futures, ManagerPlan plan, out bool ace, bool readOnly = false)
        {
            var arms = Available(club, true, date, futures);
            var rotation = SelectRotation(arms, plan, date, futures, readOnly);
            // Prefer the regular rotation, but a sufficiently rested long reliever can make a spot start.
            var pool = rotation.Where(p => Rest(_lastStart, p, date) >= plan.RotationSize && Wear(p, date) <= 65f).ToList();
            if (pool.Count == 0) pool = rotation.Where(p => Rest(_lastStart, p, date) >= 4 && Wear(p, date) <= 65f).ToList();
            if (pool.Count == 0)
                pool = arms.Where(p => Rest(_lastStart, p, date) >= 4 && Wear(p, date) <= 55f && p.Stamina >= 56).ToList();
            if (pool.Count == 0) pool = rotation;
            // Once eligible, take rotation turns rather than letting the strongest
            // arm jump the queue after every weekly off day. Ability breaks ties.
            var starter = pool.OrderByDescending(p => Rest(_lastStart, p, date))
                .ThenByDescending(p => PitchChoice(p, plan, date, futures, readOnly) +
                    p.Stamina * .10f - Wear(p, date) * (.35f + plan.Rest * .10f)).FirstOrDefault();
            ace = starter != null && rotation.Take(2).Contains(starter);
            return starter;
        }
        private float FieldFit(PlayerData p, string position) => FieldingAptitude.Fit(p,position);
        private bool CanCover(PlayerData p, string position) => FieldingAptitude.CanCover(p,position);

        private static readonly string[] StartingPositions = { "C", "SS", "2B", "CF", "3B", "RF", "LF", "1B", "DH" };

        // Maximum-weight rectangular assignment (9 positions, N unique players).
        // The bounded Hungarian solver avoids a greedy selection stealing a player
        // required at a later position, without enumerating every possible lineup.
        private static int[] AssignStartingPositions(double[,] scores)
        {
            int rows = scores.GetLength(0), columns = scores.GetLength(1);
            var u = new double[rows + 1];
            var v = new double[columns + 1];
            var matched = new int[columns + 1];
            var way = new int[columns + 1];
            var min = new double[columns + 1];
            var used = new bool[columns + 1];
            for (int row = 1; row <= rows; row++)
            {
                matched[0] = row;
                int column = 0;
                for (int j = 0; j <= columns; j++) { min[j] = double.PositiveInfinity; used[j] = false; }
                do
                {
                    used[column] = true;
                    int current = matched[column], next = 0;
                    double delta = double.PositiveInfinity;
                    for (int j = 1; j <= columns; j++)
                    {
                        if (used[j]) continue;
                        double cost = -scores[current - 1, j - 1] - u[current] - v[j];
                        if (cost < min[j]) { min[j] = cost; way[j] = column; }
                        if (min[j] < delta) { delta = min[j]; next = j; }
                    }
                    for (int j = 0; j <= columns; j++)
                        if (used[j]) { u[matched[j]] += delta; v[j] -= delta; }
                        else min[j] -= delta;
                    column = next;
                }
                while (matched[column] != 0);
                do
                {
                    int previous = way[column];
                    matched[column] = matched[previous];
                    column = previous;
                }
                while (column != 0);
            }
            var result = new int[rows];
            for (int j = 1; j <= columns; j++)
                if (matched[j] != 0) result[matched[j] - 1] = j - 1;
            return result;
        }

        // Only use an eligible reserve from the farm if the starting nine cannot
        // be filled with qualified first-team players. No unrestricted farm bench.
        // Futures games still use their own roster exclusively.
        private List<PlayerData> SelectBattingRoster(LeagueClub club, PlayerData opposingStarter,
            DateTime date, bool futures, ManagerPlan plan, bool readOnly, out List<BattingLine> lineup)
        {
            var available = Available(club, false, date, futures);
            lineup = SelectStartingOrder(available, opposingStarter, date, futures, plan, readOnly);
            if (futures || (lineup.Count == StartingPositions.Length && lineup.All(b => CanCover(b.Player, b.Position))))
                return available;
            var all = Available(club, false, date, false, true);
            if (all.Count == available.Count) return available;
            var firstTeam = new HashSet<PlayerData>(available);
            lineup = SelectStartingOrder(all, opposingStarter, date, false, plan, readOnly, firstTeam);
            foreach (var b in lineup)
                if (firstTeam.Add(b.Player)) available.Add(b.Player);
            return available;
        }

        // Shared by the live match engine and read-only lineup projections.
        private List<BattingLine> SelectStartingOrder(List<PlayerData> available, PlayerData opposingStarter,
            DateTime date, bool futures, ManagerPlan plan, bool readOnly = false, HashSet<PlayerData> firstTeam = null)
        {
            var selected = new List<BattingLine>();
            if (available.Count == 0) return selected;
            int columns = Math.Max(StartingPositions.Length, available.Count);
            var scores = new double[StartingPositions.Length, columns];
            var offense = available.Select(p => (double)HitChoice(p, plan, date, futures, readOnly) +
                ManagerTactics.PlatoonFit(plan, p, opposingStarter) +
                (futures ? Math.Min(8f, Rest(_lastGame, p, date) * 2f) : Math.Min(4f, Rest(_lastGame, p, date) * .7f * plan.Rest)) -
                (firstTeam != null && !firstTeam.Contains(p) ? 500d : 0d)).ToArray();
            for (int row = 0; row < StartingPositions.Length; row++)
            {
                string position = StartingPositions[row];
                for (int col = 0; col < columns; col++)
                {
                    // When fewer than nine eligible players exist, report a vacancy
                    // rather than inventing a hitter; keep the defensive slots first.
                    if (col >= available.Count)
                    {
                        scores[row, col] = position == "DH" ? -100000d : -200000d;
                        continue;
                    }
                    var p = available[col];
                    double defense = 2d * FieldFit(p, position) + PlayerSkillRules.FieldingBonus(p, position) * .25d;
                    if (position != "DH" && p.PrimaryPosition == position) defense += 10d;
                    // Coverage dominates batting quality, platoon and reserve preference.
                    // Emergency defense remains possible only where a legal assignment
                    // is impossible; prioritize a qualified catcher in a shortage.
                    double penalty = CanCover(p, position) ? 0d : position == "C" ? 12000d : 10000d;
                    scores[row, col] = offense[col] + defense - penalty;
                }
            }
            var assignment = AssignStartingPositions(scores);
            for (int row = 0; row < assignment.Length; row++)
            {
                int col = assignment[row];
                if (col < available.Count)
                    selected.Add(new BattingLine { Player = available[col], Position = StartingPositions[row], EntryInning = 1, EntryRole = "선발" });
            }
            var lineup = new List<BattingLine>();
            var remaining = new List<BattingLine>(selected);
            for (int spot = 0; spot < selected.Count; spot++)
            {
                float Score(BattingLine x)
                {
                    var p = x.Player;
                    float value = spot == 0 ? p.Discipline * .43f + p.Contact * .30f + p.Athleticism * .27f :
                        spot == 1 ? p.Contact * .54f + p.Discipline * .46f :
                        spot >= 2 && spot <= 4 ? p.Power * .65f + p.Contact * .35f : HitChoice(p, plan, date, futures, readOnly);
                    if (spot <= 1) value += (p.Athleticism - 65f) * (plan.Steal - 1f) * .48f;
                    if (spot >= 2 && spot <= 4) value += (p.Power - 65f) * (plan.Power - 1f) * .52f;
                    return value + ManagerTactics.EvaluationBias(plan, p, date.Year) * .35f + ManagerTactics.PlatoonFit(plan, p, opposingStarter) * .5f;
                }
                var b = remaining.OrderByDescending(Score).First();
                b.LineupSlot = spot + 1; lineup.Add(b); remaining.Remove(b);
            }
            return lineup;
        }

        private TeamGame BuildTeam(LeagueClub club, PlayerData starter, PlayerData opposingStarter, BallGame game, List<BattingLine> batting, List<PitchingLine> pitching, ManagerPlan plan)
        {
            var available = SelectBattingRoster(club, opposingStarter, game.Date, game.IsFutures, plan, false, out var lineup);
            float preparation = Facilities?.AnalyticsPreparation(game.Date, club.Id) ?? 0f;
            batting.AddRange(lineup);
            var team = new TeamGame { Club = club, Batters = batting, Order = lineup, Pitchers = pitching,
                Arms = Available(club, true, game.Date, game.IsFutures),
                Bench = available.Where(p => lineup.All(b => b.Player != p)).ToList(),
                Plan = plan, Report = game.TacticalReport, Preparation = preparation, Chemistry = ClubhouseData.CohesionModifier(club.Roster, game.IsFutures) };
            if (starter != null)
            {
                team.Active = new PitchingLine { Player = starter, Starts = 1 };
                pitching.Add(team.Active);
            }
            return team;
        }

        private void ChooseReliever(TeamGame defense, int inning, int lead, int outs, int runnersOn, DateTime date, bool top, PlayerData nextBatter, bool futures)
        {
            var active = defense.Active;
            if (active == null || active.Pitches <= 0) return;
            bool starter = active.Starts > 0;
            var plan = defense.Plan;
            float chronicLoad = Math.Max(0f, active.Player.TrainingFatigue - 45f);
            int pitchLimit = PlateAppearanceModel.PitchChangeLimit(starter, active.Player.Stamina,
                Wear(active.Player, date), chronicLoad, plan.StarterPatience, plan.BullpenAggression,
                PlayerSkillRules.PitchFatigueMultiplier(active.Player));
            int hook = Math.Max(2, (int)Math.Round((5.0f - (plan.Tactics - 50) / 22f) * plan.StarterPatience));
            bool lateClose = inning >= 7 && Math.Abs(lead) <= 3;
            bool closer = inning >= 9 && lead > 0 && lead <= 3;
            bool tired = active.Pitches >= pitchLimit;
            bool poor = starter && active.R >= hook && active.Pitches >= 34;
            bool leverage = lateClose && (runnersOn >= 2 || closer) && active.Pitches >= (starter ? 65 : 18) && plan.BullpenAggression >= .95f;
            bool blowout = Math.Abs(lead) >= 6 && inning >= 5 && starter && active.Pitches >= 68 && plan.StarterPatience <= 1.05f;
            if (!tired && !poor && !leverage && !blowout) return;
            var candidates = defense.Arms.Where(p => defense.Pitchers.All(x => x.Player != p)).ToList();
            if (candidates.Count == 0) return;
            // Preserve starting arms for their rotation turns. Use SP in relief
            // only when there are no reasonably recovered RP/CP arms left.
            var preferred = new List<PlayerData>();
            var bullpen = new List<PlayerData>();
            foreach (var pitcher in candidates)
            {
                if (pitcher.PrimaryPosition == "SP") continue;
                float wear = Wear(pitcher, date, out int consecutiveDays);
                int tier = PlateAppearanceModel.BullpenUsageTier(wear, consecutiveDays, closer, pitcher.PrimaryPosition == "CP");
                if (tier == 0) preferred.Add(pitcher);
                else if (tier == 1) bullpen.Add(pitcher);
            }
            if (preferred.Count > 0) candidates = preferred;
            else if (bullpen.Count > 0) candidates = bullpen;
            else
            {
                // Emergency relief still avoids pitchers who started in the
                // previous two days where another unused pitcher is available.
                var emergency = candidates.Where(p => p.PrimaryPosition != "SP" ||
                    Rest(_lastStart, p, date) >= 3).ToList();
                if (emergency.Count > 0) candidates = emergency;
            }
            float ReliefScore(PlayerData p)
            {
                float quality = PitchChoice(p, plan, date, futures);
                float score = quality - Wear(p, date) * (.62f + plan.Rest * .17f) + (p.PrimaryPosition != "SP" ? 7f : -8f);
                if (closer) score += 5f * PlayerSkillRules.Scale(p, PlayerSpecialSkill.Closer);
                else score += 4f * PlayerSkillRules.Scale(p, PlayerSpecialSkill.BullpenHeart);
                if (closer && p.PrimaryPosition == "CP") score += 22f;
                else if (p.PrimaryPosition == "CP") score -= lateClose ? 4f : 13f;
                if (lateClose && inning < 9 && p.PrimaryPosition == "RP") score += 6f * plan.BullpenAggression;
                if (nextBatter != null && nextBatter.BatSide != "양" && nextBatter.BatSide == p.ThrowHand)
                    score += plan.Platoon * 3.5f;
                if (Math.Abs(lead) >= 5) score += p.Stamina * .09f - quality * .48f; // long relief, preserve leverage arms
                return score;
            }
            var arm = candidates.OrderByDescending(ReliefScore).First();
            active.ExitLead = lead;
            defense.Active = new PitchingLine { Player = arm, SaveOpportunity = inning >= 6 && lead > 0 && (lead <= 3 || lead <= runnersOn + 2) };
            defense.Pitchers.Add(defense.Active);
            defense.ClosingAssignment = closer;
            string reason = closer ? "마무리 투입" : tired ? "투구수·피로" : poor ? "실점 증가" : leverage ? "승부처 매치업" : "점수차·불펜 관리";
            defense.Report?.Add(defense.Club.Id, inning, top, outs, lead, "투수 교체", active.Player.Name + " → " + arm.Name + " (" + reason + ")", active.Player, arm);
        }

        // Substitution replaces only the active batting slot. Previous appearances and runner responsibility remain in the box score.
        private BattingLine ReplaceBatter(TeamGame team, int index, PlayerData incoming, string role, int inning, bool top, int outs, int lead)
        {
            var outgoing = team.Order[index];
            if (!team.Bench.Remove(incoming)) return outgoing;
            var line = new BattingLine { Player = incoming, Position = outgoing.Position, LineupSlot = outgoing.LineupSlot,
                EntryInning = inning, EntryRole = role };
            team.Order[index] = line;
            team.Batters.Add(line);
            team.Report?.Add(team.Club.Id, inning, top, outs, lead, role, outgoing.Player.Name + " → " + incoming.Name + " (" + outgoing.LineupSlot + "번 타순)", outgoing.Player, incoming);
            return line;
        }
        private void TryPinchHit(TeamGame offense, PlayerData pitcher, int index, int inning, bool top, int outs, int lead, DateTime date, bool futures)
        {
            var plan = offense.Plan;
            int start = plan.BenchUse >= 1.25f ? 7 : 8;
            if (inning < start || lead < -3 || lead > 1 || offense.PinchHits >= (plan.BenchUse >= 1.25f ? 3 : 2) ||
                offense.LastPHInning == inning || offense.Bench.Count == 0) return;
            var current = offense.Order[index];
            if (current.EntryRole != "선발") return;
            float Score(PlayerData p) => HitChoice(p, plan, date, futures) + ManagerTactics.PlatoonFit(plan, p, pitcher);
            var candidate = offense.Bench.Where(p => CanCover(p, current.Position)).OrderByDescending(p => Score(p) + PlayerSkillRules.PinchHitRating(p)).FirstOrDefault();
            if (candidate == null) return;
            float minimum = Clamp(6f - (plan.BenchUse - 1f) * 3f - (plan.Tactics - 60) * .025f, 3.5f, 8f);
            if (Score(candidate) + PlayerSkillRules.PinchHitRating(candidate) - Score(current.Player) < minimum) return;
            ReplaceBatter(offense, index, candidate, "대타", inning, top, outs, lead);
            offense.PinchHits++; offense.LastPHInning = inning;
        }
        private void TryPinchRun(TeamGame offense, Runner[] bases, int inning, bool top, int outs, int lead)
        {
            if (inning < 8 || Math.Abs(lead) > 1 || offense.PinchRuns >= (offense.Plan.Steal > 1.25f ? 2 : 1) || offense.Bench.Count == 0) return;
            for (int baseIndex = 1; baseIndex >= 0; baseIndex--)
            {
                var runner = bases[baseIndex];
                if (runner == null || runner.Batter.EntryRole != "선발") continue;
                int index = offense.Order.IndexOf(runner.Batter);
                if (index < 0 || runner.Batter.Player.Athleticism >= 72) continue;
                var candidate = offense.Bench.Where(p => CanCover(p, runner.Batter.Position))
                    .OrderByDescending(p => p.Athleticism - Math.Max(0, HitterValue(runner.Batter.Player) - HitterValue(p)) * .3f).FirstOrDefault();
                if (candidate == null || candidate.Athleticism - runner.Batter.Player.Athleticism < (offense.Plan.Steal > 1.25f ? 11 : 15)) continue;
                runner.Batter = ReplaceBatter(offense, index, candidate, "대주자", inning, top, outs, lead);
                offense.PinchRuns++; return;
            }
        }
        private void TryDefensiveReplacement(TeamGame defense, int inning, bool top, int lead)
        {
            if (inning < 8 || lead < 1 || lead > 3 || defense.DefReplacements > 0 || defense.Bench.Count == 0 || defense.Plan.BenchUse < .85f) return;
            for (int i = 0; i < defense.Order.Count; i++)
            {
                var line = defense.Order[i]; if (line.Position == "DH") continue;
                var candidate = defense.Bench.Where(p => CanCover(p, line.Position) && HitterValue(p) >= HitterValue(line.Player) - 13f)
                    .OrderByDescending(p => DefenseFit(p)).FirstOrDefault();
                if (candidate == null || DefenseFit(candidate) - DefenseFit(line.Player) < 8f) continue;
                float DefenseFit(PlayerData p) => PlateAppearanceModel.IndividualFieldingFit(FieldFit(p, line.Position), DefensiveAthleticism(p)) + PlayerSkillRules.FieldingBonus(p, line.Position) +
                    35f * (PlayerSkillRules.LaserAdvance(p, line.Position) + PlayerSkillRules.LaserSteal(p, line.Position) +
                        PlayerSkillRules.LaserDoublePlay(p, line.Position));
                ReplaceBatter(defense, i, candidate, "대수비", inning, top, 0, lead);
                defense.DefReplacements++; return;
            }
        }

        private void SimulateAndRecord(BallGame game, int maxInnings)
        {
            Injuries?.AdvanceTo(game.Date.AddDays(1));
            Business?.AdvanceTo(game.Date);
            Simulate(game, maxInnings);
            if (!game.Forfeit)
            {
                foreach (var bat in game.AwayBatters.Concat(game.HomeBatters)) _lastGame[bat.Player] = game.Date;
                foreach (var arm in game.AwayPitchers.Concat(game.HomePitchers)) _lastGame[arm.Player] = game.Date;
            }
            if (!game.IsFutures) Business?.RecordGame(game);
            PlayerPopularity.ApplyGame(game);
            ClubhouseData.RecordGame(game, Injuries);
            Injuries?.RecordGame(game, this);
        }

        private void Simulate(BallGame game, int maxInnings)
            => SimulateWithOverrides(game,maxInnings,null,null,null);

        private void SimulateWithOverrides(BallGame game, int maxInnings, GameEnvironment environmentOverride,
            ManagerPlan awayOverride, ManagerPlan homeOverride)
        {
            game.Environment=environmentOverride ?? ParkWeatherModel.Create(game.Home,Facilities,game.Date,game.IsFutures);
            float awayPrep = Facilities?.AnalyticsPreparation(game.Date, game.Away.Id) ?? 0f;
            float homePrep = Facilities?.AnalyticsPreparation(game.Date, game.Home.Id) ?? 0f;
            var awayPlan = awayOverride ?? ManagerTactics.ForClub(game.Away, _staff, game.IsFutures, awayPrep);
            var homePlan = homeOverride ?? ManagerTactics.ForClub(game.Home, _staff, game.IsFutures, homePrep);
            game.TacticalReport = new ManagerGameReport { Away = awayPlan, Home = homePlan };
            var awayStarter = StarterWithRank(game.Away, game.Date, game.IsFutures, awayPlan, out bool awayAce);
            var homeStarter = StarterWithRank(game.Home, game.Date, game.IsFutures, homePlan, out bool homeAce);
            var away = BuildTeam(game.Away, awayStarter, homeStarter, game, game.AwayBatters, game.AwayPitchers, awayPlan);
            var home = BuildTeam(game.Home, homeStarter, awayStarter, game, game.HomeBatters, game.HomePitchers, homePlan);
            if (away.Order.Count != 9 || home.Order.Count != 9 || away.Active == null || home.Active == null)
            {
                game.Forfeit = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                DevBalanceReport.Forfeit(this, game, away.Order.Count, away.Active != null, away.Arms.Count,
                    home.Order.Count, home.Active != null, home.Arms.Count,
                    p => _lastGame.TryGetValue(p, out var last) && last == game.Date);
#endif
                bool a = away.Order.Count == 9 && away.Active != null, h = home.Order.Count == 9 && home.Active != null;
                game.AwayRuns = a && !h ? 9 : 0; game.HomeRuns = h && !a ? 9 : 0;
                game.AwayBatters.Clear(); game.HomeBatters.Clear(); game.AwayPitchers.Clear(); game.HomePitchers.Clear();
                return;
            }
            away.AceStarter = awayAce; home.AceStarter = homeAce;
            away.Postseason = home.Postseason = !game.IsFutures && game.PostseasonStage >= 0;
            float matchSupport = MatchSupport?.Consume(game) ?? 0f;
            if (away.Club.Id == 0) away.MatchPreparation = matchSupport;
            if (home.Club.Id == 0) home.MatchPreparation = matchSupport;
            // Capture pre-game context once (not per plate appearance). Unplayed standings
            // cannot manufacture a higher-ranked opponent on opening day.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Virtual clubs have no SeasonData/RivalryData. Supply explicit context only
            // for the isolated experiment, instead of reading live league standings.
            if (Seasons.Count == 0 && DevDuelContexts.TryGetValue(this, out var devContext))
            {
                away.HigherRankOpponent = devContext.HigherRankOpponentForClub == away.Club.Id;
                home.HigherRankOpponent = devContext.HigherRankOpponentForClub == home.Club.Id;
                away.RivalryMatch = home.RivalryMatch = devContext.Rivalry;
            }
            else
#endif
            {
                bool TeamHas(TeamGame team, PlayerSpecialSkill skill) =>
                    team.Arms.Any(p => PlayerSkillRules.Has(p, skill)) ||
                    team.Bench.Any(p => PlayerSkillRules.Has(p, skill)) ||
                    team.Order.Any(b => PlayerSkillRules.Has(b.Player, skill));
                if (TeamHas(away, PlayerSpecialSkill.GiantKiller) || TeamHas(home, PlayerSpecialSkill.GiantKiller))
                {
                    var ranked = (game.IsFutures ? Futures.Current : Current).Ranked();
                    int a = ranked.FindIndex(x => x.Club.Id == away.Club.Id);
                    int h = ranked.FindIndex(x => x.Club.Id == home.Club.Id);
                    if (a >= 0 && h >= 0 && ranked[a].Games > 0 && ranked[h].Games > 0)
                    {
                        away.HigherRankOpponent = h < a;
                        home.HigherRankOpponent = a < h;
                    }
                }
                if (TeamHas(away, PlayerSpecialSkill.RivalrySpirit) || TeamHas(home, PlayerSpecialSkill.RivalrySpirit))
                    away.RivalryMatch = home.RivalryMatch = RivalryData.Summary(this, away.Club.Id, home.Club.Id, game.Date).Intensity >= 45;
            }
            for (int inning = 1; inning <= maxInnings; inning++)
            {
                int a = away.Runs; PlayHalf(away, home, inning, false, game.Date, game.Environment, game.IsFutures); game.AwayInnings.Add(away.Runs - a);
                if (inning >= 9 && home.Runs > away.Runs) { game.HomeInnings.Add(-1); break; }
                int h = home.Runs; PlayHalf(home, away, inning, true, game.Date, game.Environment, game.IsFutures); game.HomeInnings.Add(home.Runs - h);
                if (inning >= 9 && away.Runs != home.Runs) break;
            }
            game.AwayRuns = away.Runs; game.HomeRuns = home.Runs;
            foreach(var b in game.AwayBatters.Concat(game.HomeBatters)) b.ParkRunDelta=b.PA*(game.Environment.EffectiveRuns-1f);
            foreach(var p in game.AwayPitchers.Concat(game.HomePitchers)) {p.ParkRunOutDelta=p.Outs*(game.Environment.EffectiveRuns-1f);p.ParkHrOutDelta=p.Outs*(game.Environment.EffectiveHR-1f);p.ParkWalkOutDelta=p.Outs*(game.Environment.WalkFactor-1f);}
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
                if (arm.Pitches > 0)
                {
                    _lastPitch[arm.Player] = game.Date; _lastPitches[arm.Player] = arm.Pitches;
                    NotePitchWork(arm.Player, game.Date, arm.Pitches);
                }
                if (arm.Starts > 0) _lastStart[arm.Player] = game.Date;
            }
        }

        // A batted ball is assigned to a specific active position, independently of the outcome.
        private static BattingLine PickFielder(BattingLine[] fielders, GameRandom random, string batSide, PlayerData pitcher)
        {
            float total = 0f;
            foreach (var f in fielders) total += PlateAppearanceModel.FielderWeight(f.Position, batSide) * PlayerSkillRules.GroundBallWeight(pitcher, f.Position);
            double target = random.NextDouble() * total;
            foreach (var f in fielders)
            {
                target -= PlateAppearanceModel.FielderWeight(f.Position, batSide) * PlayerSkillRules.GroundBallWeight(pitcher, f.Position);
                if (target < 0) return f;
            }
            return fielders[fielders.Length - 1];
        }

        private int DefensiveAthleticism(PlayerData p)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Seasons.Count == 0 && DevDuelContexts.TryGetValue(this, out var duel) && duel.FixDefensiveAthleticism)
                return 70;
#endif
            return p.Athleticism;
        }
        private float IndividualFieldingFit(BattingLine f) =>
            PlateAppearanceModel.IndividualFieldingFit(FieldFit(f.Player, f.Position), DefensiveAthleticism(f.Player)) + PlayerSkillRules.FieldingBonus(f.Player, f.Position);
        private float ThrowModifier(BattingLine f) =>
            (FieldFit(f.Player, f.Position) - 20f) * .0025f + (DefensiveAthleticism(f.Player) - 68f) * .002f;

        private static bool ResolveSecondary(BattingLine fielder, GameRandom random, float expected, float actual, float weight)
        {
            bool success = random.NextDouble() < actual;
            fielder.FieldingRecord().RecordSecondary(success, expected, weight);
            return success;
        }
        private bool PreventAdvance(BattingLine outfielder, GameRandom random, float advanceChance)
        {
            float expected = 1f - Clamp(advanceChance, .05f, .95f);
            float actual = 1f - Clamp(advanceChance - ThrowModifier(outfielder) -
                PlayerSkillRules.LaserAdvance(outfielder.Player, outfielder.Position), .05f, .95f);
            return ResolveSecondary(outfielder, random, expected, actual, .45f);
        }

        private void PlayHalf(TeamGame offense, TeamGame defense, int inning, bool home, DateTime date, GameEnvironment environment, bool futures = false)
        {
            var random = futures ? _futuresRandom : _random;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevDuelContext duel = null;
            if (Seasons.Count == 0 && DevDuelContexts.TryGetValue(this, out duel)) random = duel.Random;
#endif
            var bases = new Runner[3];
            bool top = !home;
            TryDefensiveReplacement(defense, inning, top, defense.Runs - offense.Runs);
            // Stable actual defensive lineup after substitutions; DH never receives defensive credit.
            var fielders = defense.Order.Where(x => x.Position != "DH").ToArray();
            var outfield = fielders.Where(x => PlateAppearanceModel.IsOutfield(x.Position)).ToArray();
            var catcher = fielders.First(x => x.Position == "C");
            BattingLine Thrower(BattingLine f) => PlateAppearanceModel.IsOutfield(f.Position) ? f :
                outfield[random.Next(outfield.Length)];
            if (futures && inning >= 10)
            {
                int count = offense.Order.Count;
                int next = offense.BatIndex % count;
                ChooseReliever(defense, inning, defense.Runs - offense.Runs, 0, 2, date, top, offense.Order[next].Player, futures);
                // 선행하는 두 타순을 무사 1·2루에 배치한다. 자동 주자의 득점은 비자책.
                bases[0] = new Runner { Batter = offense.Order[(next + count - 1) % count], Responsible = defense.Active, Unearned = true };
                bases[1] = new Runner { Batter = offense.Order[(next + count - 2) % count], Responsible = defense.Active, Unearned = true };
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
            // Record only decisive actual outcomes in the existing per-game tactical log.
            // No additional random rolls and no persistent schema changes.
            void ScoringHighlight(BattingLine hitter, string outcome, int before, bool grandSlam = false)
            {
                if (futures || offense.Report == null || offense.Runs <= before) return;
                bool ending = home && inning >= 9 && before <= defense.Runs && offense.Runs > defense.Runs;
                bool lateReverse = inning >= 8 && before < defense.Runs && offense.Runs > defense.Runs;
                if (!ending && !grandSlam && !lateReverse) return;
                string kind = ending ? "끝내기 " + (grandSlam ? "만루홈런" : outcome) :
                    grandSlam ? "만루홈런" : "역전 " + outcome;
                string detail = inning + "회" + (top ? "초" : "말") + " " + outs + "아웃, " + hitter.Player.Name + " " + kind +
                    " · " + before + ":" + defense.Runs + " → " + offense.Runs + ":" + defense.Runs + " (공격 팀 기준)";
                offense.Report.Add(offense.Club.Id, inning, top, outs, before - defense.Runs, "주목:" + kind, detail, hitter.Player);
            }
            while (outs < 3 && plate < 100 && (walkOff < 0 || offense.Runs < walkOff))
            {
                int slot = offense.BatIndex % offense.Order.Count;
                int battingLead = offense.Runs - defense.Runs;
                ChooseReliever(defense, inning, -battingLead, outs, bases.Count(b => b != null), date, top, offense.Order[slot].Player, futures);
                var p = defense.Active;
                var pitcher = p.Player;
                TryPinchRun(offense, bases, inning, top, outs, battingLead);
                if (bases[0] != null && bases[1] == null &&
                    random.NextDouble() < ManagerTactics.StealChance(offense.Plan, bases[0].Batter.Player, pitcher, inning, battingLead, outs))
                {
                    var thief = bases[0].Batter;
                    float neutralSteal = ManagerTactics.StealSuccess(thief.Player, pitcher);
                    float expectedCaught = 1f - Clamp(neutralSteal, .35f, .88f);
                    float actualCaught = 1f - Clamp(neutralSteal - ThrowModifier(catcher) -
                        PlayerSkillRules.LaserSteal(catcher.Player, catcher.Position), .35f, .88f);
                    bool caught = ResolveSecondary(catcher, random, expectedCaught, actualCaught, .60f);
                    if (!caught)
                    {
                        thief.SB++; bases[1] = bases[0]; bases[0] = null;
                        offense.Report?.Add(offense.Club.Id, inning, top, outs, battingLead, "도루", thief.Player.Name + " 2루 도루 성공", thief.Player);
                    }
                    else
                    {
                        thief.CS++; bases[0] = null; outs++; p.Outs++;
                        offense.Report?.Add(offense.Club.Id, inning, top, outs, battingLead, "도루 실패", thief.Player.Name + " 도루자", thief.Player);
                        if (outs == 3) break;
                    }
                }
                TryPinchHit(offense, pitcher, slot, inning, top, outs, battingLead, date, futures);
                var b = offense.Order[slot]; offense.BatIndex++;
                var batter = b.Player; b.PA++; plate++;
                int runsBefore = offense.Runs;
                var runner = new Runner { Batter = b, Responsible = p };
                // Late intentional walk: open first base, close score and a much less threatening next hitter.
                var nextHitter = offense.Order[offense.BatIndex % offense.Order.Count].Player;
                if (inning >= 7 && Math.Abs(battingLead) <= 1 && bases[0] == null && (bases[1] != null || bases[2] != null) &&
                    outs >= 1 && defense.IntentionalWalks < 2 && defense.Plan.Tactics >= 65 && HitterValue(batter) - HitterValue(nextHitter) >= 9f &&
                    random.NextDouble() < .30f * defense.Plan.Platoon)
                {
                    b.BB++; p.BB++; bases[0] = runner; defense.IntentionalWalks++;
                    defense.Report?.Add(defense.Club.Id, inning, top, outs, -battingLead, "고의4구", batter.Name + " 승부 회피 → " + nextHitter.Name + " 상대", null, batter);
                    continue;
                }
                // Sacrifice model: no runner on third, zero outs, late/close game; resolved without a fabricated hit.
                if (inning >= 6 && battingLead >= -1 && battingLead <= 1 && outs == 0 && bases[2] == null &&
                    (bases[0] != null || bases[1] != null) && offense.Bunts < 2 && batter.Power <= 67 &&
                    random.NextDouble() < .085f * offense.Plan.Bunt)
                {
                    offense.Bunts++; p.Pitches += random.Next(1, 4);
                    bool success = random.NextDouble() < Clamp(.73f + (batter.Contact - 65) * .003f + (offense.Plan.Tactics - 60) * .002f, .58f, .90f);
                    if (success)
                    {
                        b.SH++; bases[2] = bases[1]; bases[1] = bases[0]; bases[0] = null;
                    }
                    else b.AB++;
                    outs++; p.Outs++;
                    offense.Report?.Add(offense.Club.Id, inning, top, outs - 1, battingLead, "희생번트", batter.Name + (success ? " 주자 진루 성공" : " 번트 실패 · 타자 아웃"), batter);
                    continue;
                }
                float fatigue = PlateAppearanceModel.PitchFatiguePenalty(p.Pitches, p.Starts > 0, pitcher.Stamina,
                    Wear(pitcher, date), PlayerSkillRules.PitchFatigueMultiplier(pitcher), environment.FatigueFactor);
                float pitchForm = GameForm(defense, pitcher, date), batForm = GameForm(offense, batter, date);
                float pitchMood = ClubhouseData.PerformanceModifier(pitcher) + defense.Chemistry + pitchForm;
                float batMood = ClubhouseData.PerformanceModifier(batter) + offense.Chemistry + batForm;
                bool scoringPosition = bases[1] != null || bases[2] != null;
                var battingBoost = PlayerSkillRules.Batting(batter, pitcher, inning, battingLead, offense.HigherRankOpponent,
                    offense.RivalryMatch, defense.AceStarter && p.Starts > 0, scoringPosition, b.EntryRole == "대타" && b.PA == 1, offense.Postseason);
                var pitchingBoost = PlayerSkillRules.Pitching(pitcher, batter, inning, -battingLead, defense.HigherRankOpponent,
                    defense.RivalryMatch, defense.ClosingAssignment && p.Starts == 0, scoringPosition, p.Starts == 0 && !defense.ClosingAssignment, defense.Postseason);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                // Count observed PA with nonzero rating boosts, not estimated skill activations.
                // Direct probability, fatigue and fielding skills have separate box-score metrics.
                if (duel != null)
                {
                    if (battingBoost.Contact != 0 || battingBoost.Power != 0 || battingBoost.Discipline != 0)
                        duel.BattingBoostPA[offense.Club.Id]++;
                    if (pitchingBoost.Stuff != 0 || pitchingBoost.Command != 0)
                        duel.PitchingBoostPA[defense.Club.Id]++;
                }
#endif
                float stuff = PlateAppearanceModel.EffectiveStuff(pitcher.Stuff, pitcher.Velocity) - fatigue - pitcher.TrainingFatigue*.045f + pitchMood + pitchingBoost.Stuff;
                float contact = batter.Contact - batter.TrainingFatigue * 0.055f + offense.Preparation + batMood + battingBoost.Contact;
                float discipline = batter.Discipline + offense.Preparation * 0.5f + batMood * .5f + battingBoost.Discipline;
                float command = pitcher.Control - pitcher.TrainingFatigue*.025f + defense.Preparation + pitchMood * .6f + pitchingBoost.Command;
                int power = batter.Power + battingBoost.Power + (int)Math.Round(batForm * .55f);
                float platoon = batter.BatSide == "양" || batter.BatSide != pitcher.ThrowHand ? 0.012f : -0.006f;
                float k = PlateAppearanceModel.StrikeoutChance(stuff, contact, discipline, batter, pitcher);
                float bb = PlateAppearanceModel.WalkChance(discipline, command - fatigue, environment.WalkFactor, batter, pitcher);
                float singleShift = MatchSupportData.SingleShift(offense.MatchPreparation, defense.MatchPreparation, inning, battingLead, scoringPosition);
                float walkShift = MatchSupportData.WalkShift(offense.MatchPreparation, defense.MatchPreparation, inning, battingLead, scoringPosition);
                if (walkShift != 0f) bb = Clamp(bb + walkShift, .001f, Math.Max(.001f, 1f - k - .12f));
                float hp = 0.008f;
                float hr = PlateAppearanceModel.HomeRunChance(power, stuff, environment.EffectiveHR);
                float triple = Clamp(0.005f + (batter.Athleticism - 68) * 0.00019f, 0.001f, 0.012f)*environment.EffectiveTriples;
                float dbl = PlateAppearanceModel.DoubleWeight(power, contact, environment.EffectiveDoubles);
                // Resolve strikeouts, walks, HBP and HR first. Only remaining balls involve the fielders.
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
                    bases[0] = runner;
                    ScoringHighlight(b, roll < bb ? "볼넷" : "몸에 맞는 공", runsBefore);
                    continue;
                }
                roll -= bb + hp;
                if (roll < hr)
                {
                    bool grandSlam = bases[0] != null && bases[1] != null && bases[2] != null;
                    b.AB++; b.H++; b.HR++; p.H++; p.HR++;
                    for (int i = 2; i >= 0; i--) { Run(bases[i], b, true); bases[i] = null; }
                    Run(runner, b, true);
                    ScoringHighlight(b, "홈런", runsBefore, grandSlam);
                    continue;
                }
                roll -= hr;
                var fielder = PickFielder(fielders, random, batter.BatSide, pitcher);
                float neutralFit = 20f + PlateAppearanceModel.PositionDifficulty(fielder.Position);
                float actualFit = IndividualFieldingFit(fielder) + PlateAppearanceModel.PositionDifficulty(fielder.Position);
                var expectedHits = PlateAppearanceModel.ContactHits(k, bb, hp, hr, contact, stuff, neutralFit,
                    batter.Athleticism, platoon, home, dbl, triple, environment.EffectiveHits);
                var hits = PlateAppearanceModel.ContactHits(k, bb, hp, hr, contact, stuff, actualFit,
                    batter.Athleticism, platoon, home, dbl, triple, environment.EffectiveHits);
                float bip = Math.Max(.0001f, 1f - k - bb - hp - hr);
                float expectedSingle = singleShift == 0f ? expectedHits.Single :
                    Clamp(expectedHits.Single + singleShift, 0f, Math.Max(0f,bip-expectedHits.Double-expectedHits.Triple));
                float single = singleShift == 0f ? hits.Single :
                    Clamp(hits.Single + singleShift, 0f, Math.Max(0f,bip-hits.Double-hits.Triple));
                float expectedOut = Clamp(1f - (expectedSingle + expectedHits.Double + expectedHits.Triple) / bip, 0f, 1f);
                bool converted = roll >= hits.Triple && roll - hits.Triple >= hits.Double && roll - hits.Triple - hits.Double >= single;
                fielder.FieldingRecord().RecordRange(converted, expectedOut);
                dbl = hits.Double; triple = hits.Triple;
                if (roll < triple)
                {
                    b.AB++; b.H++; b.Triples++; p.H++;
                    for (int i = 2; i >= 0; i--) { Run(bases[i], b); bases[i] = null; }
                    bases[2] = runner;
                    ScoringHighlight(b, "3루타", runsBefore);
                    continue;
                }
                roll -= triple;
                if (roll < dbl)
                {
                    b.AB++; b.H++; b.Doubles++; p.H++;
                    Run(bases[2], b); Run(bases[1], b);
                    bases[2] = bases[0]; bases[0] = null;
                    if (bases[2] != null && (walkOff < 0 || offense.Runs < walkOff) &&
                        !PreventAdvance(Thrower(fielder), random, PlateAppearanceModel.ExtraBaseChance(.42f, bases[2].Batter.Player.Athleticism, outs)))
                    { Run(bases[2], b); bases[2] = null; }
                    bases[1] = runner;
                    ScoringHighlight(b, "2루타", runsBefore);
                    continue;
                }
                roll -= dbl;
                if (roll < single)
                {
                    b.AB++; b.H++; p.H++; Run(bases[2], b);
                    bases[2] = bases[1];
                    if (bases[2] != null && (walkOff < 0 || offense.Runs < walkOff) &&
                        !PreventAdvance(Thrower(fielder), random, PlateAppearanceModel.ExtraBaseChance(.60f, bases[2].Batter.Player.Athleticism, outs)))
                    { Run(bases[2], b); bases[2] = null; }
                    bases[1] = bases[0]; bases[0] = runner;
                    ScoringHighlight(b, "안타", runsBefore);
                    continue;
                }
                if (outs < 2 && bases[0] != null && PlateAppearanceModel.IsInfield(fielder.Position))
                {
                    // Only infield balls can become ground-ball double plays. Scale the conditional
                    // opportunity rate so league-wide GIDP remains close to the previous model.
                    float groundBall = PlayerSkillRules.GroundBallDoublePlay(pitcher);
                    float expectedDp = Clamp(1.9f * PlateAppearanceModel.DoublePlayChance(batter.Athleticism, bases[0].Batter.Player.Athleticism, 20f) + groundBall, 0f, .85f);
                    float actualDp = Clamp(1.9f * PlateAppearanceModel.DoublePlayChance(batter.Athleticism, bases[0].Batter.Player.Athleticism, IndividualFieldingFit(fielder)) +
                        PlayerSkillRules.LaserDoublePlay(fielder.Player, fielder.Position) + groundBall, 0f, .85f);
                    if (ResolveSecondary(fielder, random, expectedDp, actualDp, .40f))
                    {
                        b.AB++; b.GIDP++; bases[0] = null; outs += 2; p.Outs += 2; continue;
                    }
                }
                if (outs < 2 && bases[2] != null && PlateAppearanceModel.IsOutfield(fielder.Position) &&
                    !PreventAdvance(fielder, random, Clamp(2.25f * PlateAppearanceModel.SacrificeFlyChance(power, bases[2].Batter.Player.Athleticism), .05f, .90f)))
                {
                    b.SF++; Run(bases[2], b); bases[2] = null;
                    ScoringHighlight(b, "희생플라이", runsBefore);
                }
                else b.AB++;
                outs++; p.Outs++;
            }
            // The players actually defending this half-inning receive the outs, not the entire game's total.
            foreach (var line in defense.Order) if (line.Position != "DH") line.FieldingOuts += outs;
        }
    }
}


