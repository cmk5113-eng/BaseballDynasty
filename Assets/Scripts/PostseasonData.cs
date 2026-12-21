using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class PostseasonSeries
    {
        public readonly int Stage;
        public readonly LeagueClub Higher, Lower;
        public readonly List<BallGame> Games = new();
        private readonly Queue<LeagueClub> _replays = new();
        private int _scheduledGames;
        public int HigherWins { get; private set; }
        public int LowerWins { get; private set; }
        public int Ties { get; private set; }
        public LeagueClub Winner { get; private set; }
        public string Resolution { get; private set; } = "";
        public BallGame NextGame { get; private set; }
        public SeasonPlayerRecord Mvp { get; private set; }
        public string Name => Stage == 0 ? "와일드카드" : Stage == 1 ? "준플레이오프" : Stage == 2 ? "플레이오프" : "한국시리즈";
        public bool Complete => Winner != null;
        public int Target => Stage == 3 ? 4 : Stage == 0 ? 2 : 3;
        private int NormalGames => Stage == 0 ? 2 : Stage == 3 ? 7 : 5;
        public string Score => HigherWins + " - " + LowerWins + (Ties > 0 ? " (" + Ties + "무)" : "");

        public PostseasonSeries(int stage, LeagueClub higher, LeagueClub lower, DateTime start)
        {
            Stage = stage; Higher = higher; Lower = lower;
            Schedule(start, null);
        }

        private LeagueClub HomeForGame(int game)
        {
            if (Stage == 0) return Higher;
            if (Stage == 3) return game <= 2 || game >= 6 ? Higher : Lower;
            return game <= 2 || game == 5 ? Higher : Lower;
        }

        private void Schedule(DateTime date, LeagueClub previousHome)
        {
            bool replay = _scheduledGames >= NormalGames;
            LeagueClub home;
            if (!replay)
            {
                home = HomeForGame(++_scheduledGames);
                if (previousHome != null && previousHome != home) date = date.AddDays(1);
            }
            else
            {
                // 무승부 경기의 원래 홈 구장에서 정규 편성 종료 후 다시 경기한다.
                if (_replays.Count == 0) throw new InvalidOperationException("재경기 편성 정보 부족");
                home = _replays.Dequeue();
                if (previousHome != null && previousHome != home) date = date.AddDays(1);
            }
            NextGame = new BallGame { Date = date, Home = home, Away = home == Higher ? Lower : Higher, PostseasonStage = Stage };
        }

        public void AcceptResult()
        {
            if (NextGame == null || !NextGame.Played || Complete) throw new InvalidOperationException("경기 결과가 없습니다.");
            var game = NextGame;
            NextGame = null;
            Games.Add(game);
            int result = game.ResultFor(Higher.Id);
            if (result > 0) HigherWins++;
            else if (result < 0) LowerWins++;
            else Ties++;

            if (Stage == 0)
            {
                // 4위는 한 경기 승리/무승부면 진출, 5위는 두 경기 승리 필요.
                if (result >= 0) Winner = Higher;
                else if (LowerWins == 2) Winner = Lower;
            }
            else if (HigherWins >= Target) Winner = Higher;
            else if (LowerWins >= Target) Winner = Lower;
            else if (result == 0) _replays.Enqueue(game.Home);

            // 두 구단 모두 라인업을 구성하지 못하거나 비정상적인 장기 무승부가 반복된 경우의 안전 장치.
            if (Winner == null && ((game.Forfeit && result == 0) || Games.Count >= 40))
            {
                Winner = HigherWins >= LowerWins ? Higher : Lower;
                Resolution = "경기 진행 불가 예외 판정";
            }
            if (Winner != null)
            {
                Mvp = ChampionshipAwards.BestPlayer(ChampionshipAwards.Collect(Games).Values
                    .Where(s => s.LastClubId == Winner.Id), 0.32f, 4.3f);
                return;
            }

            Schedule(game.Date.AddDays(1), game.Home);
        }
    }

    public sealed class PostseasonBracket
    {
        private readonly LeagueSeason _season;
        private readonly List<LeagueClub> _ranking;
        private readonly Queue<int> _tiebreakSlots = new();
        private int _tieSlot;
        public BallGame NextTiebreaker { get; private set; }
        public readonly List<BallGame> Tiebreakers = new();
        public readonly List<LeagueClub> Seeds;
        public readonly List<PostseasonSeries> Series = new();
        public readonly Dictionary<PlayerData, SeasonPlayerRecord> Players = new();
        public LeagueClub Champion { get; private set; }
        public LeagueClub RunnerUp { get; private set; }
        public bool Complete => Champion != null;
        public bool SeedsConfirmed => NextTiebreaker == null && Series.Count > 0;
        public PostseasonSeries Current => Series.LastOrDefault();
        public DateTime? NextGameDate => Complete ? (DateTime?)null : NextTiebreaker != null ? NextTiebreaker.Date : Current.NextGame.Date;
        public int GamesPlayed => Series.Sum(s => s.Games.Count);
        public PostseasonBracket(LeagueSeason season)
        {
            _season = season;
            var provisional = season.Ranked();
            _ranking = provisional.Select(t => t.Club).ToList();
            Seeds = _ranking.Take(5).ToList();
            foreach (int slot in new[] { 0, 4 })
            {
                float pct = provisional[slot].WinPct;
                if (pct == provisional[slot + 1].WinPct && provisional.Count(s => s.WinPct == pct) == 2)
                    _tiebreakSlots.Enqueue(slot);
            }
            ScheduleTiebreak(new DateTime(season.Year, 10, 1));
        }

        private void ScheduleTiebreak(DateTime day)
        {
            NextTiebreaker = null;
            if (_tiebreakSlots.Count > 0)
            {
                _tieSlot = _tiebreakSlots.Dequeue();
                NextTiebreaker = new BallGame { Date = day, Home = _ranking[_tieSlot], Away = _ranking[_tieSlot + 1], PostseasonStage = _tieSlot == 0 ? -2 : -3 };
                return;
            }
            // 다자 동률은 앞서 정렬한 상대전적/상대득점/직전 연도 순위로 확정.
            _season.LockRank(_ranking);
            Seeds.Clear(); Seeds.AddRange(_ranking.Take(5));
            Series.Add(new PostseasonSeries(0, Seeds[3], Seeds[4], day.AddDays(1)));
        }

        public void AdvanceUntil(DateTime until, Action<BallGame, int> simulate, LeagueAdvanceReport report)
        {
            while (NextTiebreaker != null && NextTiebreaker.Date < until)
            {
                var game = NextTiebreaker;
                // 결정전은 끝장 승부. 100이닝은 비정상 진행 방지 상한이며, 양 팀 몰수 시 홈 우선.
                simulate(game, 100);
                game.Played = true;
                Tiebreakers.Add(game);
                report.TiebreakGames++;
                if (game.AwayRuns > game.HomeRuns)
                {
                    var old = _ranking[_tieSlot]; _ranking[_tieSlot] = _ranking[_tieSlot + 1]; _ranking[_tieSlot + 1] = old;
                }
                ScheduleTiebreak(game.Date);
            }
            if (!SeedsConfirmed) return;
            while (!Complete && Current.NextGame.Date < until)
            {
                var series = Current;
                var game = series.NextGame;
                simulate(game, 15);
                game.Played = true;
                ChampionshipAwards.Accumulate(Players, game);
                series.AcceptResult();
                report.PostseasonGames++;
                if (game.Involves(0))
                {
                    report.OwnPostseasonGames++;
                    int outcome = game.ResultFor(0);
                    if (outcome > 0) report.PostseasonWins++;
                    else if (outcome < 0) report.PostseasonLosses++;
                    else report.PostseasonTies++;
                }
                if (!series.Complete) continue;
                report.LastSeries = series;
                if (series.Stage == 3)
                {
                    Champion = series.Winner;
                    if (series.Mvp?.Player != null) PlayerPopularity.Change(series.Mvp.Player, 7f, game.Date, "한국시리즈 MVP");
                    RunnerUp = series.Winner == series.Higher ? series.Lower : series.Higher;
                    report.Champion = Champion;
                    break;
                }
                int next = series.Stage + 1;
                Series.Add(new PostseasonSeries(next, Seeds[3 - next], series.Winner, game.Date.AddDays(2)));
            }
        }
    }

    public sealed class SeasonAward
    {
        public string Category;
        public readonly List<SeasonPlayerRecord> Winners = new();
        public string Record;
            }

    public sealed class ChampionshipAwards
    {
        public readonly List<SeasonAward> Awards = new();
        public SeasonPlayerRecord Mvp { get; private set; }
        public SeasonPlayerRecord Rookie { get; private set; }
        public const int QualifiedPA = 446;
        public const int QualifiedOuts = 432;

        public static Dictionary<PlayerData, SeasonPlayerRecord> Collect(IEnumerable<BallGame> games)
        {
            var records = new Dictionary<PlayerData, SeasonPlayerRecord>();
            foreach (var game in games) Accumulate(records, game);
            return records;
        }

        public static void Accumulate(Dictionary<PlayerData, SeasonPlayerRecord> records, BallGame game)
        {
            void Add(int club, List<BattingLine> batting, List<PitchingLine> pitching)
            {
                SeasonPlayerRecord Get(PlayerData player)
                {
                    if (!records.TryGetValue(player, out var s))
                    {
                        s = new SeasonPlayerRecord { Player = player };
                        s.Batting.Player = player; s.Pitching.Player = player;
                        records.Add(player, s);
                    }
                    s.LastClubId = club;
                    return s;
                }
                foreach (var b in batting)
                {
                    var s = Get(b.Player);
                    s.BattingGames++; s.Batting.Add(b); s.RecordPosition(b.Position, b.LineupSlot > 0 ? b.FieldingOuts : pitching.Sum(p => p.Outs), b.PA);
                }
                foreach (var p in pitching)
                {
                    var s = Get(p.Player);
                    s.PitchingGames++; s.Pitching.Add(p);
                }
            }
            Add(game.Away.Id, game.AwayBatters, game.AwayPitchers);
            Add(game.Home.Id, game.HomeBatters, game.HomePitchers);
        }

        // 공격 생산력·이닝 소화·리그 평균 대비 실점 억제 기반 게임 내 투표 추정치.
        public static float Value(SeasonPlayerRecord s, float leagueWoba, float leagueEra)
        {
            var b = s.Batting; var p = s.Pitching;
            float attack = (b.WeightedOnBase - leagueWoba + 0.035f) * b.PA / 1.2f + b.SB * 0.18f - b.CS * 0.38f;
            float pitch = (leagueEra + 1.0f - p.ERA) * p.Outs / 27f + p.Saves * 0.22f;
            return attack + pitch;
        }

        public static SeasonPlayerRecord BestPlayer(IEnumerable<SeasonPlayerRecord> candidates, float leagueWoba, float leagueEra)
            => candidates.Where(s => s.Batting.PA > 0 || s.Pitching.Outs > 0)
                .OrderByDescending(s => Value(s, leagueWoba, leagueEra))
                .ThenByDescending(s => s.Batting.PA + s.Pitching.Outs).ThenBy(s => s.Player.Name).FirstOrDefault();

        public static string Summary(SeasonPlayerRecord s) => s.Player.IsPitcher
            ? s.Pitching.W + "승 " + s.Pitching.Saves + "SV / " + s.Pitching.IP + "IP / ERA " + s.Pitching.ERA.ToString("0.00")
            : s.Batting.HR + "HR " + s.Batting.RBI + "RBI / AVG " + s.Batting.AVG.ToString("0.000") + " / OPS " + s.Batting.OPS.ToString("0.000");

        public ChampionshipAwards(LeagueSeason season, IEnumerable<LeagueSeason> history)
        {
            var all = season.Players.Values.ToList();
            int pa = all.Sum(s => s.Batting.PA);
            int outs = all.Sum(s => s.Pitching.Outs);
            float woba = pa > 0 ? all.Sum(s => s.Batting.WeightedOnBase * s.Batting.PA) / pa : 0.32f;
            float era = outs > 0 ? 27f * all.Sum(s => s.Pitching.ER) / outs : 4.3f;
            var bats = all.Where(s => s.Batting.PA > 0).ToList();
            var arms = all.Where(s => s.Pitching.Outs > 0).ToList();
            var qualifiedBats = bats.Where(s => s.Batting.PA >= QualifiedPA).ToList();
            var qualifiedArms = arms.Where(s => s.Pitching.Outs >= QualifiedOuts).ToList();
            var past = history.Where(s => s.Year < season.Year).ToList();

            Mvp = BestPlayer(all, woba, era);
            AddSingle("정규시즌 MVP", Mvp);
            var rookies = all.Where(s =>
            {
                var p = s.Player;
                if (p.IsForeignPlayer) return false;
                // 실제 입단일이 없는 초기 생성 선수는 첫 출전 시 서비스 및 나이로 보수적으로 추정한다.
                bool known = p.DraftEntrySeason > 0;
                if (known && (season.Year < p.DraftEntrySeason || season.Year - p.DraftEntrySeason > 5)) return false;
                if (!known && (s.FirstServiceSeasons != 0 || s.FirstAge > 24)) return false;
                int priorPA = 0, priorOuts = 0;
                foreach (var year in past)
                {
                    var entry = year.Record(p);
                    if (entry == null) continue;
                    priorPA += entry.Batting.PA; priorOuts += entry.Pitching.Outs;
                }
                return priorPA <= 60 && priorOuts <= 90 && (s.Batting.PA >= 60 || s.Pitching.Outs >= 90);
            });
            Rookie = BestPlayer(rookies, woba, era);
            AddSingle("신인상", Rookie);

            // 동률 타이틀은 공동 수상, 수치형 타이틀은 실제 집계 값 기준.
            AddTitle("타율", qualifiedBats, s => s.Batting.AVG, "0.000");
            AddTitle("출루율", qualifiedBats, s => s.Batting.OBP, "0.000");
            AddTitle("장타율", qualifiedBats, s => s.Batting.SLG, "0.000");
            AddTitle("안타", bats, s => s.Batting.H, "0", true, "개");
            AddTitle("홈런", bats, s => s.Batting.HR, "0", true, "개");
            AddTitle("타점", bats, s => s.Batting.RBI, "0", true, "점");
            AddTitle("득점", bats, s => s.Batting.R, "0", true, "점");
            AddTitle("도루", bats, s => s.Batting.SB, "0", true, "개");
            AddTitle("평균자책점", qualifiedArms, s => s.Pitching.ERA, "0.00", false);
            AddTitle("다승", arms, s => s.Pitching.W, "0", true, "승");
            AddTitle("승률", arms.Where(s => s.Pitching.W >= 10).ToList(), s => (float)s.Pitching.W / (s.Pitching.W + s.Pitching.L), "0.000");
            AddTitle("탈삼진", arms, s => s.Pitching.K, "0", true, "K");
            AddTitle("세이브", arms, s => s.Pitching.Saves, "0", true, "SV");
            AddTitle("홀드", arms, s => s.Pitching.Holds, "0", true, "HLD");

            // 포지션별 수비 아웃/지명타자 타석 기준, 타이틀홀더의 자격 예외를 적용한다.
            var titleholders = new HashSet<PlayerData>(Awards.Skip(2).SelectMany(x => x.Winners).Select(x => x.Player));
            AddSingle("골든글러브 · 투수", BestPlayer(arms.Where(s => s.Pitching.Outs >= QualifiedOuts || s.Pitching.W >= 10 || s.Pitching.Saves >= 30 || s.Pitching.Holds >= 30 || titleholders.Contains(s.Player)), woba, era));
            string[] positions = { "C", "1B", "2B", "3B", "SS", "DH", "OF" };
            var byPosition = positions.ToDictionary(pos => pos, pos => new List<SeasonPlayerRecord>());
            foreach (var bat in bats)
            {
                float Ratio(string pos)
                {
                    if (pos == "DH") return bat.DhPA / 297f;
                    if (pos == "OF") return bat.PositionOuts.Where(x => x.Key == "LF" || x.Key == "CF" || x.Key == "RF").Sum(x => x.Value) / 2160f;
                    return (bat.PositionOuts.TryGetValue(pos, out int n) ? n : 0) / 2160f;
                }
                string primary = positions.OrderByDescending(Ratio).First();
                if (Ratio(primary) >= 1f || (Ratio(primary) > 0 && titleholders.Contains(bat.Player))) byPosition[primary].Add(bat);
            }
            foreach (string position in positions.Where(p => p != "OF"))
                AddSingle("골든글러브 · " + position, BestPlayer(byPosition[position], woba, era));
            var outfield = byPosition["OF"].OrderByDescending(s => Value(s, woba, era)).ThenBy(s => s.Player.Name).Take(3).ToList();
            for (int i = 0; i < 3; i++)
                AddSingle("골든글러브 · 외야 " + (i + 1), i < outfield.Count ? outfield[i] : null);
            // In-game defensive award: actual recorded position opportunities, not overall batting ability.
            foreach(var pos in new[]{"C","1B","2B","3B","SS","LF","CF","RF"})
            {
                var eligible=all.Where(r=>r.FieldingByPosition!=null&&r.FieldingByPosition.ContainsKey(pos)&&
                    r.PositionOuts.TryGetValue(pos,out int n)&&n>=900&&r.FieldingByPosition[pos].Chances+r.FieldingByPosition[pos].SecondaryChances>=40);
                var winner=eligible.OrderByDescending(r=>r.FieldingByPosition[pos].RangeRuns+r.FieldingByPosition[pos].SecondaryRuns).
                    ThenByDescending(r=>r.PositionOuts[pos]).ThenBy(r=>r.Player.Name).FirstOrDefault();
                var award=new SeasonAward{Category="수비상 · "+pos,Record=winner==null?"규정 미충족":
                    "수비 기여 "+(winner.FieldingByPosition[pos].RangeRuns+winner.FieldingByPosition[pos].SecondaryRuns).ToString("+0.0;-0.0;0.0")+"점"};
                if(winner!=null)award.Winners.Add(winner);
                Awards.Add(award);
            }
        }

        public void AddSingle(string name, SeasonPlayerRecord winner)
        {
            var award = new SeasonAward { Category = name, Record = winner == null ? "후보 부족" : Summary(winner) };
            if (winner != null) award.Winners.Add(winner);
            Awards.Add(award);
        }

        private void AddTitle(string name, List<SeasonPlayerRecord> list, Func<SeasonPlayerRecord, float> value, string format, bool high = true, string suffix = "")
        {
            var award = new SeasonAward { Category = name };
            if (list.Count == 0) award.Record = "규정 미충족";
            else
            {
                float best = high ? list.Max(value) : list.Min(value);
                award.Winners.AddRange(list.Where(s => Math.Abs(value(s) - best) < 0.0000001f).OrderBy(s => s.Player.Name));
                award.Record = best.ToString(format) + (suffix.Length > 0 ? " " + suffix : "");
            }
            Awards.Add(award);
        }
    }
}
