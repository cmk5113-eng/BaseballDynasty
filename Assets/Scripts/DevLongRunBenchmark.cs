#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace BaseballDynasty
{
    // All measurements belong to a fresh, disposable session. No live slot or UI
    // session is read or written, even when the benchmark is cancelled or fails.
    public sealed class DevBenchmarkTiming
    {
        public readonly ProgressTiming Parts = new ProgressTiming();
        public readonly List<double> TurnTimes = new List<double>();
        public double SelectMs, SimulationMs, DecisionsMs, MaxMs;
        public DateTime SlowestTurn;
        public int Steps => TurnTimes.Count;
        public double AverageMs => Steps == 0 ? 0 : SimulationMs / Steps;
        public double P95Ms
        {
            get
            {
                if (Steps == 0) return 0;
                var sorted = TurnTimes.OrderBy(x => x).ToArray();
                return sorted[Math.Max(0, (int)Math.Ceiling(sorted.Length * .95) - 1)];
            }
        }
        public void Add(DateTime date, double select, double simulation, double decisions, ProgressTiming parts)
        {
            SelectMs += select; SimulationMs += simulation; DecisionsMs += decisions;
            Parts.Add(parts);
            TurnTimes.Add(simulation);
            if (simulation >= MaxMs) { MaxMs = simulation; SlowestTurn = date; }
        }
    }

    public sealed class DevBenchmarkYear
    {
        public int Year;
        public readonly DevBenchmarkTiming Timing = new DevBenchmarkTiming();
        public double SavePrepMs, SaveMs, LoadMs;
        public long SaveBytes = -1, ManagedBytes = -1, AllocatedBytes = -1;
        public int RegularGames = -1, FuturesGames = -1, Forfeits = -1, Articles = -1;
        public int SaveObjects = -1, SaveValues = -1, ArchivedGames = -1;
        public long ArchiveBytes = -1, SaveBlobBytes = -1;
        public string BalanceBrief;
        public string Brief => Year + "년 · 진행 " + (Timing.SimulationMs / 1000d).ToString("0.00") +
            "초 / " + (BalanceBrief != null ? BalanceBrief : "뉴스 " + (Timing.Parts.NewsAdvanceMs / 1000d).ToString("0.00") +
            "초 / 저장 " + (SaveMs / 1000d).ToString("0.00") +
            "초 / 불러오기 " + (LoadMs / 1000d).ToString("0.00") +
            "초 / " + (SaveBytes / 1048576d).ToString("0.00") + " MiB");
    }

    // A step is either one real simulation turn or one isolated save/load stage.
    // The caller can render and honour cancellation between steps on the Unity thread.
    public sealed class DevLongRunBenchmark : IDisposable
    {
        private enum Stage { Advance, Save, Load, Record }
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string TimingHeader = "steps,select_ms,simulation_ms,decision_ms,prep_ms,league_ms,management_ms,news_post_ms,news_pre_sync_ms,news_advance_ms,other_post_ms,avg_turn_ms,p95_turn_ms,max_turn_ms,slowest_turn";
        private readonly Stopwatch _wall = Stopwatch.StartNew();
        private readonly DateTime _end;
        private readonly bool _gameSteps;
        private readonly string _checkpoint;
        private StreamWriter _turns, _months, _years, _summary;
        private GameSession _simulation;
        private DevBalanceReport _balance;
        private DevBenchmarkYear _year;
        private DevBenchmarkTiming _month = new DevBenchmarkTiming();
        private DateTime _monthStart;
        private Stage _stage;
        private bool _disposed;
        private int _totalTurns;
        public readonly List<DevBenchmarkYear> Completed = new List<DevBenchmarkYear>();
        public string DirectoryName { get; }
        public int RequestedYears { get; }
        public bool BalanceOnly { get; }
        public string Status { get; private set; } = "RUNNING";
        public string Error { get; private set; } = "";
        public bool Finished => Status != "RUNNING";
        public DateTime Date { get; private set; } = new DateTime(DynastyEnding.StartYear, 1, 1);
        public DateTime EndDate => _end;
        public double WallSeconds => _wall.Elapsed.TotalSeconds;
        public double CurrentYearSimulationSeconds => (_year?.Timing.SimulationMs ?? 0) / 1000d;
        public string StageLabel => _stage == Stage.Save ? "연말 자동저장 측정" : _stage == Stage.Load ? "연말 불러오기 측정" :
            _stage == Stage.Record ? (BalanceOnly ? "연간 밸런스 기록" : "연간 결과 기록") : "일정 진행";
        public int TotalTurns => _totalTurns;
        public double LastTurnMs { get; private set; }
        public bool CheckpointStage => _stage != Stage.Advance;

        public DevLongRunBenchmark(int years, bool gameSteps, bool balanceOnly = false)
        {
            if (years < 1 || years > DynastyEnding.Years) throw new ArgumentOutOfRangeException(nameof(years));
            RequestedYears = years;
            BalanceOnly = balanceOnly;
            _gameSteps = gameSteps;
            _end = new DateTime(DynastyEnding.StartYear + years, 1, 1);
            DirectoryName = Path.Combine(Application.persistentDataPath, "BaseballDynasty", "Diagnostics", BalanceOnly ? "Balance" : "LongRun",
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", Inv) + "-" + Guid.NewGuid().ToString("N"));
            _checkpoint = Path.Combine(DirectoryName, "checkpoint");
            Directory.CreateDirectory(DirectoryName);
            try
            {
                _summary = Writer("summary.txt");
                _summary.WriteLine("Baseball Dynasty " + GameVersion.Display + " / DEV " + (BalanceOnly ? "balance benchmark" : "long-run speed benchmark"));
                _summary.WriteLine("device=" + SystemInfo.deviceModel + " / OS=" + SystemInfo.operatingSystem + " / Unity=" + Application.unityVersion);
                _summary.WriteLine("years=" + years + " / mode=" + (gameSteps ? "game-boundary (quick progress)" : "calendar-boundary (monthly/event comparison)") + " / difficulty=normal");
                _summary.WriteLine("Policy: fresh standard club; delegate draft, sign affordable picks, auto-renew at calendar boundaries; no manual FA/trades/injected cash.");
                _summary.WriteLine("Simulation excludes rendering, user input, report IO and annual isolated disk save/load. news_pre_sync is a subset of prep; news_advance and other_post partition news_post.");
                _summary.WriteLine("Dates are start-of-day boundaries. Month attribution uses turn start date. Times in milliseconds; memory is sampled, not peak.");
                if (BalanceOnly)
                {
                    _summary.WriteLine("balance_only=true / annual disk checkpoints=skipped / save, load and archive metrics not measured.");
                    _summary.WriteLine("Balance files: balance_league.csv / balance_players.csv / balance_salary.csv / balance_clubs.csv / balance_rosters.csv / balance_forfeits.csv / balance_fa.csv.");
                    _summary.WriteLine("Rates: last annual contractual rate recorded by contract/payroll ledger; actual base salary paid is separate (bonuses/options are not included). Player IDs are unique within this run; salary rates are nominal Eok, base-year rates divide by salary index.");
                    _summary.WriteLine("League: competitive games exclude administrative forfeits; qualification uses official scheduled games per team. Club standings include administrative scores. WAR and player stats use regular-season records; no recorded first-team WAR counts as zero.");
                    _summary.WriteLine("Roster snapshot: start of month after boundary decisions; eligibility excludes retired/military/suspended/future-draft/unsigned/injury. Forfeit rows are per failed side with actual lineup slots, starter and available arms; a player is counted in the first blocking category only.");
                    _summary.WriteLine("Club payroll/revenue/net use completed monthly ledger entries; cap bands and settlements are actual (blank if missing); cash and roster are point-in-time values. FA deals are signed contracts, not offers. Incomplete years retain monthly/forfeit rows only.");
                }
                _summary.WriteLine("save_format=" + GameSaveStore.FormatVersion + " / archive_bytes=uncompressed packed game detail only; save_blob_bytes=all bulk blobs before outer gzip.");
                _summary.Flush();
                _turns = Writer("turns.csv");
                _turns.WriteLine("from,to,phase,select_ms,simulation_ms,decision_ms,prep_ms,league_ms,management_ms,news_post_ms,news_pre_sync_ms,news_advance_ms,other_post_ms");
                _months = Writer("months.csv");
                _months.WriteLine("year,month,status," + TimingHeader);
                _years = Writer("years.csv");
                _years.WriteLine("year,status," + TimingHeader + ",save_prep_ms,save_ms,load_ms,save_bytes,managed_bytes,unity_allocated_bytes,regular_games,futures_games,forfeits,articles,save_objects,save_values,archived_games,archive_bytes,save_blob_bytes");
                var clock = Stopwatch.StartNew();
                _simulation = DifficultyRules.CreateNewSession(DifficultyRules.Normal);
                Date = _simulation.Calendar.CurrentDate;
                if (Date != new DateTime(DynastyEnding.StartYear, 1, 1)) throw new InvalidOperationException("Unexpected benchmark start date.");
                _year = new DevBenchmarkYear { Year = Date.Year };
                _monthStart = Date;
                if (BalanceOnly)
                {
                    _balance = new DevBalanceReport(DirectoryName, _simulation);
                    _balance.SnapshotRoster(_simulation, Date);
                }
                _summary.WriteLine("initialization_ms=" + N(clock.Elapsed.TotalMilliseconds));
                Flush();
            }
            catch (Exception ex)
            {
                try { Finish("FAIL", ex); } catch { Dispose(); }
                throw;
            }
        }

        private StreamWriter Writer(string name) => new StreamWriter(Path.Combine(DirectoryName, name), false, new UTF8Encoding(true));
        private static string N(double x) => x.ToString("0.000", Inv);
        private static string D(DateTime date) => date == default ? "" : date.ToString("yyyy-MM-dd", Inv);
        private static string PhaseValues(ProgressTiming t) => string.Join(",", new[] {
            t.PreparationMs, t.LeagueMs, t.ManagementMs, t.NewsMs, t.NewsPreSyncMs, t.NewsAdvanceMs, t.OtherPostMs
        }.Select(x => x.ToString(Inv)));
        private static string TimingValues(DevBenchmarkTiming t) => string.Join(",", t.Steps.ToString(Inv),
            N(t.SelectMs), N(t.SimulationMs), N(t.DecisionsMs), PhaseValues(t.Parts), N(t.AverageMs),
            N(t.P95Ms), N(t.MaxMs), D(t.SlowestTurn));

        public void Step()
        {
            if (Finished || _disposed) return;
            switch (_stage)
            {
                case Stage.Save: SaveCheckpoint(); _stage = Stage.Load; return;
                case Stage.Load: LoadCheckpoint(); _stage = Stage.Record; return;
                case Stage.Record: RecordYear(); return;
                default: AdvanceOne(); return;
            }
        }

        private void AdvanceOne()
        {
            var from = Date;
            var clock = Stopwatch.StartNew();
            DateTime next = _gameSteps ? SeasonTurnRunner.NextQuickStep(_simulation, _end) :
                _simulation.Calendar.GetNextTurn().Date;
            if (next > _end) next = _end;
            double select = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var result = SeasonTurnRunner.Advance(_simulation, next);
            double sim = clock.Elapsed.TotalMilliseconds;
            Date = _simulation.Calendar.CurrentDate;
            if (result.PreviousDate != from || result.Milestone.Date != Date || Date <= from || Date > next)
                throw new InvalidOperationException("Benchmark calendar failed to advance: " + D(from) + " -> " + D(Date));
            if (++_totalTurns > RequestedYears * 367) throw new InvalidOperationException("Benchmark turn safety limit exceeded.");

            clock.Restart();
            bool drafted = _simulation.Draft.InProgress;
            if (drafted) _simulation.Draft.DelegateRemaining(65);
            if (_simulation.Draft.InProgress) throw new InvalidOperationException("Delegated draft did not finish.");
            // The benchmark does not perform expensive synthetic recruitment checks
            // after every single match. Use major/calendar boundaries as in the editor test.
            if (!DynastyEnding.IsComplete(_simulation) && (drafted || result.Milestone.Phase != SeasonPhase.GameTurn ||
                from.Month != Date.Month || from.Year != Date.Year))
            {
                if (Date.Month <= 3 || Date.Month == 12) _simulation.RosterManagement.AutoRenewAll(Date);
                foreach (var pick in _simulation.Draft.History.Where(p => p.IsOwn && p.Status == DraftPickStatus.Pending).ToList())
                    if (_simulation.Draft.ReviewContract(pick, pick.AskingBonusEok, 50, Date) == null)
                    {
                        string reason = _simulation.Draft.SignOwn(pick, pick.AskingBonusEok, 50, Date);
                        if (reason != null) throw new InvalidOperationException("Validated benchmark rookie contract rejected: " + reason);
                    }
            }
            double decisions = clock.Elapsed.TotalMilliseconds;
            LastTurnMs = sim;
            _turns.WriteLine(string.Join(",", D(from), D(Date), result.Milestone.Phase.ToString(),
                N(select), N(sim), N(decisions), PhaseValues(result.Timing)));
            _year.Timing.Add(from, select, sim, decisions, result.Timing);
            _month.Add(from, select, sim, decisions, result.Timing);
            if (Date.Month != from.Month || Date.Year != from.Year)
            {
                WriteMonth("COMPLETE");
                _monthStart = Date;
                _month = new DevBenchmarkTiming();
                Flush();
            }
            if (Date.Year != from.Year)
            {
                var regular = _simulation.League.Seasons.Single(x => x.Year == from.Year);
                var futures = _simulation.League.Futures.ForYear(from.Year);
                _year.RegularGames = regular.GamesPlayed;
                _year.FuturesGames = futures.GamesPlayed;
                _year.Forfeits = regular.Schedule.Count(g => g.Forfeit) + futures.Schedule.Count(g => g.Forfeit);
                _year.Articles = _simulation.Newsroom.Articles.Count;
                if (BalanceOnly)
                {
                    _year.BalanceBrief = _balance.RecordSeason(_simulation, from.Year, Date);
                    _stage = Stage.Record;
                }
                else _stage = Stage.Save;
            }
            if (_balance != null && Date < _end && (Date.Month != from.Month || Date.Year != from.Year))
                _balance.SnapshotRoster(_simulation, Date);
        }

        private void SaveCheckpoint()
        {
            var clock = Stopwatch.StartNew();
            // Same save preparation as SaveUI, but on the isolated session only.
            _simulation.Clubhouse.CaptureRosters(_simulation, Date);
            _simulation.Newsroom.Synchronize(_simulation, Date);
            _simulation.Board.Ensure(_simulation, Date);
            _year.SavePrepMs = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            bool success = GameSaveStore.TrySaveForTest(_checkpoint, 0, _simulation, out string reason);
            _year.SaveMs = clock.Elapsed.TotalMilliseconds;
            if (!success) throw new IOException("Isolated autosave failed: " + reason);
            _year.SaveBytes = new FileInfo(Path.Combine(_checkpoint, "auto.bdsv")).Length;
            var stats = SessionGraph.LastWriteStats;
            _year.SaveObjects = stats.Objects; _year.SaveValues = stats.Values; _year.SaveBlobBytes = stats.BlobBytes;
            _year.ArchivedGames = 0; _year.ArchiveBytes = 0;
            foreach (var season in _simulation.League.Seasons.Concat(_simulation.League.Futures.Seasons))
            {
                var games = season.Schedule.AsEnumerable();
                if (season.Postseason != null)
                    games = games.Concat(season.Postseason.Tiebreakers).Concat(season.Postseason.Series.SelectMany(series => series.Games));
                foreach (var game in games)
                    if (game.IsArchived) { _year.ArchivedGames++; _year.ArchiveBytes += game.ArchiveByteCount; }
            }
        }

        private void LoadCheckpoint()
        {
            var clock = Stopwatch.StartNew();
            bool success = GameSaveStore.TryLoadForTest(_checkpoint, 0, false, out var restored, out string reason);
            _year.LoadMs = clock.Elapsed.TotalMilliseconds;
            if (!success || restored == null) throw new IOException("Isolated load failed: " + reason);
            if (restored.Calendar.CurrentDate != Date || restored.League.Seasons.Count != _simulation.League.Seasons.Count)
                throw new InvalidDataException("Isolated checkpoint restored a different timeline.");
            _simulation = restored; // keep advancing the restored graph, as a player would
        }

        private void RecordYear()
        {
            _year.ManagedBytes = GC.GetTotalMemory(false);
            _year.AllocatedBytes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            WriteYear("COMPLETE");
            Completed.Add(_year);
            _summary.WriteLine(_year.Brief);
            Flush();
            if (Date >= _end)
            {
                if (Completed.Count != RequestedYears ||
                    (RequestedYears == DynastyEnding.Years && !DynastyEnding.IsComplete(_simulation)))
                    throw new InvalidOperationException("Requested benchmark horizon not reached.");
                _year = null;
                Finish("COMPLETE");
            }
            else
            {
                _year = new DevBenchmarkYear { Year = Date.Year };
                _stage = Stage.Advance;
            }
        }

        private void WriteMonth(string status)
        {
            if (_month == null || _month.Steps == 0 || _months == null) return;
            _months.WriteLine(_monthStart.Year.ToString(Inv) + "," + _monthStart.Month.ToString(Inv) + "," + status + "," + TimingValues(_month));
        }
        private void WriteYear(string status)
        {
            if (_year == null || _year.Timing.Steps == 0 || _years == null) return;
            _years.WriteLine(string.Join(",", _year.Year.ToString(Inv), status, TimingValues(_year.Timing),
                N(_year.SavePrepMs), N(_year.SaveMs), N(_year.LoadMs), _year.SaveBytes.ToString(Inv),
                _year.ManagedBytes.ToString(Inv), _year.AllocatedBytes.ToString(Inv), _year.RegularGames.ToString(Inv),
                _year.FuturesGames.ToString(Inv), _year.Forfeits.ToString(Inv), _year.Articles.ToString(Inv),
                _year.SaveObjects.ToString(Inv), _year.SaveValues.ToString(Inv), _year.ArchivedGames.ToString(Inv),
                _year.ArchiveBytes.ToString(Inv), _year.SaveBlobBytes.ToString(Inv)));
        }
        private void Flush()
        {
            _turns?.Flush(); _months?.Flush(); _years?.Flush(); _summary?.Flush(); _balance?.Flush();
        }

        public void Finish(string status, Exception error = null)
        {
            if (Finished) return;
            Status = status;
            Error = error?.Message ?? "";
            _wall.Stop();
            try
            {
                if (status != "COMPLETE") { WriteMonth("PARTIAL"); WriteYear("PARTIAL"); }
                _summary?.WriteLine("status=" + status + " / completed=" + Completed.Count + "/" + RequestedYears +
                    " / date=" + D(Date) + " / turns=" + _totalTurns + " / wall_seconds=" + N(WallSeconds));
                if (error != null) _summary?.WriteLine(error.ToString());
                Flush();
            }
            finally { Dispose(); }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _balance?.Dispose(); _balance = null;
            _simulation = null;
            // Keep only the reports; remove the large isolated autosave and its backup.
            // The directory is created with a unique name and never points at Saves.
            foreach (var writer in new[] { _turns, _months, _years, _summary })
                try { writer?.Dispose(); } catch (Exception ex) { UnityEngine.Debug.LogWarning(ex.Message); }
            try { if (Directory.Exists(_checkpoint)) Directory.Delete(_checkpoint, true); }
            catch (Exception ex) { UnityEngine.Debug.LogWarning("Benchmark checkpoint cleanup: " + ex.Message); }
        }
    }
}
#endif
