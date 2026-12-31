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
        public double SaveModelPrepMs, SaveGraphMs, SaveHashMs, SaveBackupCheckMs, SaveCommitMs;
        public double LoadHashMs, LoadGraphMs, LoadMigrationMs, ArchiveWriteMs;
        public int NewArchiveChunks = -1;
        public long NewArchiveBytes = -1, ArchiveFileBytes = -1, ArchiveFolderBytes = -1;
        public long SaveBytes = -1, ManagedBytes = -1, AllocatedBytes = -1;
        public long ManagedBeforeSave = -1, ManagedAfterSave = -1, ManagedAfterLoad = -1, ManagedRetainedBytes = -1;
        public double MemoryCollectionMs = -1;
        public int ArchivedRecordSeasons, ArchivedSeasonRecords;
        public long ArchivedSeasonRecordBytes;
        public int ExpandedRecordCacheSeasons;
        public int RegularGames = -1, FuturesGames = -1, Forfeits = -1, Articles = -1;
        public int SaveObjects = -1, SaveValues = -1, ArchivedGames = -1;
        public long ArchiveBytes = -1, SaveBlobBytes = -1;
        public string BalanceBrief;
        public string Brief => Year + "년 · 진행 " + (Timing.SimulationMs / 1000d).ToString("0.00") +
            "초 / " + (BalanceBrief != null ? BalanceBrief : "뉴스 " + (Timing.Parts.NewsAdvanceMs / 1000d).ToString("0.00") +
            "초 / 저장 " + (SaveMs / 1000d).ToString("0.00") +
            "초 / 불러오기 " + (LoadMs / 1000d).ToString("0.00") +
            "초 / " + ((SaveBytes + Math.Max(0, ArchiveFileBytes)) / 1048576d).ToString("0.00") + " MiB(기록 포함)");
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
        private DevOwnerAutomation _ownerAutomation;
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
        public bool AutoManageOwner { get; }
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

        public DevLongRunBenchmark(int years, bool gameSteps, bool balanceOnly = false, bool autoManageOwner = false)
        {
            if (years < 1 || years > DynastyEnding.Years) throw new ArgumentOutOfRangeException(nameof(years));
            RequestedYears = years;
            BalanceOnly = balanceOnly;
            AutoManageOwner = autoManageOwner;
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
                _summary.WriteLine(AutoManageOwner ?
                    "Policy: automated owner uses normal domestic/foreign renewals, FA bids, trade/tryout and draft recruitment, staff renewal and authorized board support; no synthetic cash or player creation." :
                    "Policy: fresh standard club; delegate draft, sign affordable picks, auto-renew at calendar boundaries; no manual FA/trades/injected cash.");
                _summary.WriteLine("auto_manage_owner=" + AutoManageOwner + " / salary_index_growth=" + N(LeagueEconomy.AnnualSalaryGrowth));
                _summary.WriteLine("Simulation excludes rendering, user input, report IO and annual isolated disk save/load. news_pre_sync is a subset of prep; news_advance and other_post partition news_post.");
                _summary.WriteLine("Dates are start-of-day boundaries. Month attribution uses turn start date. Times in milliseconds; memory is sampled, not peak.");
                if (BalanceOnly)
                {
                    _summary.WriteLine("balance_only=true / annual disk checkpoints=skipped / save, load and archive metrics not measured.");
                    _summary.WriteLine("Balance files: balance_league.csv / balance_players.csv / balance_salary.csv / balance_clubs.csv / balance_rosters.csv / balance_forfeits.csv / balance_fa.csv / ai_finance.csv.");
                    _summary.WriteLine("Rates: last annual contractual rate recorded by contract/payroll ledger; actual salary paid is separate (includes floor distributions; signing bonuses/performance options are not included). Player IDs are unique within this run; salary rates are nominal Eok, base-year rates divide by salary index.");
                    _summary.WriteLine("Salary cohorts: major regular = >=65% of role workload (500 PA / 150 SP IP / 50 RP IP); farm regular = below that major threshold and >=50% farm workload (350 PA / 100 SP IP / 40 RP IP). Other = remaining paid players. Base-year medians divide nominal salary by the annual salary index; minimum rate share is a 0-1 fraction of paid domestic players.");
                    _summary.WriteLine("League: competitive games exclude administrative forfeits; qualification uses official scheduled games per team. Club standings include administrative scores. WAR and player stats use regular-season records; no recorded first-team WAR counts as zero.");
                    _summary.WriteLine("Roster snapshot: start of month after boundary decisions; eligibility excludes retired/military/suspended/future-draft/unsigned/injury. Forfeit rows are per failed side with actual lineup slots, starter and available arms; a player is counted in the first blocking category only.");
                    _summary.WriteLine("Club payroll/revenue/net use completed monthly ledger entries; cap bands and settlements are actual (blank if missing); cash and roster are point-in-time values. FA deals are signed contracts, not offers. Incomplete years retain monthly/forfeit rows only.");
                }
                if (!BalanceOnly) _summary.WriteLine("Speed diagnostics: forfeits.csv / rosters.csv / ai_finance.csv; save_bytes=primary slot; archive_file_bytes=referenced immutable chunks; archive_folder_bytes=all chunks on disk.");
                _summary.WriteLine("Memory: managed_bytes=pre-GC year-end sample; managed_retained_bytes=after DEV-only collection; save/load memory fields are before/after snapshots, not peak. GC time is excluded from simulation/save/load timing. Packed season record bytes exclude reference tables and indices.");
                _summary.WriteLine("save_format=" + GameSaveStore.FormatVersion + " / archive_bytes=uncompressed packed game detail only; save_blob_bytes=inline bulk blobs before outer gzip (excludes external chunks).");
                _summary.Flush();
                _turns = Writer("turns.csv");
                _turns.WriteLine("from,to,phase,select_ms,simulation_ms,decision_ms,prep_ms,league_ms,management_ms,news_post_ms,news_pre_sync_ms,news_advance_ms,other_post_ms");
                _months = Writer("months.csv");
                _months.WriteLine("year,month,status," + TimingHeader);
                _years = Writer("years.csv");
                _years.WriteLine("year,status," + TimingHeader + ",save_prep_ms,save_ms,load_ms,save_bytes,managed_bytes,unity_allocated_bytes,regular_games,futures_games,forfeits,articles,save_objects,save_values,archived_games,archive_bytes,save_blob_bytes,save_model_prep_ms,save_graph_codec_ms,save_hash_ms,save_backup_check_ms,save_commit_ms,load_hash_ms,load_graph_codec_ms,load_migration_ms,archive_write_ms,new_archive_chunks,new_archive_bytes,archive_file_bytes,archive_folder_bytes,managed_before_save_bytes,managed_after_save_bytes,managed_after_load_bytes,managed_retained_bytes,memory_gc_ms,archived_record_seasons,archived_season_records,archived_season_record_bytes,expanded_record_cache_seasons");
                var clock = Stopwatch.StartNew();
                _simulation = DifficultyRules.CreateNewSession(DifficultyRules.Normal);
                Date = _simulation.Calendar.CurrentDate;
                if (Date != new DateTime(DynastyEnding.StartYear, 1, 1)) throw new InvalidOperationException("Unexpected benchmark start date.");
                _year = new DevBenchmarkYear { Year = Date.Year };
                _monthStart = Date;
                _balance = new DevBalanceReport(DirectoryName, _simulation, forfeitsOnly: !BalanceOnly);
                if (AutoManageOwner)
                {
                    _ownerAutomation = new DevOwnerAutomation();
                    _ownerAutomation.Operate(_simulation, Date, false);
                }
                _balance.SnapshotRoster(_simulation, Date);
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
                if (_ownerAutomation != null) _ownerAutomation.Operate(_simulation, Date, drafted);
                else if (Date.Month <= 3 || Date.Month == 12) _simulation.RosterManagement.AutoRenewAll(Date);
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
            if (_balance != null && (Date.Month != from.Month || Date.Year != from.Year))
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
            _year.ManagedBeforeSave = GC.GetTotalMemory(false);
            clock.Restart();
            bool success = GameSaveStore.TrySaveForTest(_checkpoint, 0, _simulation, out string reason);
            _year.SaveMs = clock.Elapsed.TotalMilliseconds;
            _year.ManagedAfterSave = GC.GetTotalMemory(false);
            var io = GameSaveStore.LastSaveTiming;
            if (io != null)
            {
                _year.SaveModelPrepMs = io.PrepareMs; _year.SaveGraphMs = io.GraphMs;
                _year.SaveHashMs = io.HashMs; _year.SaveBackupCheckMs = io.RepairMs; _year.SaveCommitMs = io.CommitMs;
                _year.ArchiveWriteMs = io.ArchiveMs; _year.NewArchiveChunks = io.NewArchiveChunks;
                _year.NewArchiveBytes = io.NewArchiveBytes;
            }
            if (!success) throw new IOException("Isolated autosave failed: " + reason);
            _year.SaveBytes = new FileInfo(Path.Combine(_checkpoint, "auto.bdsv")).Length;
            _year.ArchiveFileBytes = HistoricalArchiveStore.Chunks(_simulation)
                .GroupBy(c => c.Key).Sum(group => (long)group.First().CompressedLength);
            string archiveFolder = HistoricalArchiveChunk.ArchiveDirectory(_checkpoint);
            _year.ArchiveFolderBytes = Directory.Exists(archiveFolder)
                ? Directory.EnumerateFiles(archiveFolder, "*.bdarc").Sum(path => new FileInfo(path).Length) : 0;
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
            _year.ManagedAfterLoad = GC.GetTotalMemory(false);
            var io = GameSaveStore.LastLoadTiming;
            if (io != null)
            { _year.LoadHashMs = io.HashMs; _year.LoadGraphMs = io.GraphMs; _year.LoadMigrationMs = io.MigrationMs; }
            if (!success || restored == null) throw new IOException("Isolated load failed: " + reason);
            if (restored.Calendar.CurrentDate != Date || restored.League.Seasons.Count != _simulation.League.Seasons.Count)
                throw new InvalidDataException("Isolated checkpoint restored a different timeline.");
            _simulation = restored; // keep advancing the restored graph, as a player would
            _balance.RebindAfterCheckpoint(restored);
        }

        private void RecordYear()
        {
            _year.ManagedBytes = GC.GetTotalMemory(false);
            // Only DEV diagnostics force collection; never add a full GC to normal
            // game turns, autosaves or loads. Keep old measurement column intact.
            var gcClock = Stopwatch.StartNew();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            _year.ManagedRetainedBytes = GC.GetTotalMemory(false);
            _year.MemoryCollectionMs = gcClock.Elapsed.TotalMilliseconds;
            _year.AllocatedBytes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            var seasons = _simulation.League.Seasons.Concat(_simulation.League.Futures.Seasons);
            _year.ArchivedRecordSeasons = seasons.Count(s => s.SeasonRecordsArchived);
            _year.ArchivedSeasonRecords = seasons.Sum(s => s.ArchivedRecordCount);
            _year.ArchivedSeasonRecordBytes = seasons.Sum(s => s.ArchivedRecordBytes);
            _year.ExpandedRecordCacheSeasons = HistoricalSeasonRecords.CachedCount;
            WriteYear("COMPLETE");
            Completed.Add(_year);
            _summary.WriteLine(_year.Brief + " / GC 후 관리 힙 " + (_year.ManagedRetainedBytes / 1048576d).ToString("0.0", Inv) + " MiB");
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
                _year.ArchiveBytes.ToString(Inv), _year.SaveBlobBytes.ToString(Inv),
                N(_year.SaveModelPrepMs), N(_year.SaveGraphMs), N(_year.SaveHashMs), N(_year.SaveBackupCheckMs), N(_year.SaveCommitMs),
                N(_year.LoadHashMs), N(_year.LoadGraphMs), N(_year.LoadMigrationMs),
                N(_year.ArchiveWriteMs), _year.NewArchiveChunks.ToString(Inv), _year.NewArchiveBytes.ToString(Inv),
                _year.ArchiveFileBytes.ToString(Inv), _year.ArchiveFolderBytes.ToString(Inv),
                _year.ManagedBeforeSave.ToString(Inv), _year.ManagedAfterSave.ToString(Inv), _year.ManagedAfterLoad.ToString(Inv),
                _year.ManagedRetainedBytes.ToString(Inv), N(_year.MemoryCollectionMs), _year.ArchivedRecordSeasons.ToString(Inv),
                _year.ArchivedSeasonRecords.ToString(Inv), _year.ArchivedSeasonRecordBytes.ToString(Inv), _year.ExpandedRecordCacheSeasons.ToString(Inv)));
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
            _ownerAutomation = null;
            _simulation = null;
            // Keep only the reports; remove the large isolated autosave and its backup.
            // The directory is created with a unique name and never points at Saves.
            foreach (var writer in new[] { _turns, _months, _years, _summary })
                try { writer?.Dispose(); } catch (Exception ex) { UnityEngine.Debug.LogWarning(ex.Message); }
            try { if (Directory.Exists(_checkpoint)) Directory.Delete(_checkpoint, true); }
            catch (Exception ex) { UnityEngine.Debug.LogWarning("Benchmark checkpoint cleanup: " + ex.Message); }
        }
    }

    // DEV-only policy for the owner club, intentionally exercising the same
    // commands as the real owner rather than converting the club to a rival.
    internal sealed class DevOwnerAutomation
    {
        private int _lastMonth;
        private static string Role(PlayerData p) => p.PrimaryPosition == "CP" ? "RP" : p.PrimaryPosition;
        private static IEnumerable<PlayerData> All(GameSession s) => RosterManagement.Players(s.Roster);
        private static bool Available(GameSession s, PlayerData p, DateTime date) => RosterManagement.AvailableForRoster(p,date,s.Injuries);
        private static float Payroll(GameSession s) => All(s).Where(p => p.ContractYears > 0).Sum(p => p.SalaryEok + p.FAAnnualOptionEok);
        private static float Reserve(DateTime date) => 20f * LeagueEconomy.CostIndex(date.Year);
        private static int Negotiation(GameSession s) => s.Owner.EffectiveNegotiation(s.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50);
        private static TradeClub Proxy(GameSession s, DateTime date)
        {
            var history = s.Finance.Reports.AsEnumerable().Reverse().Take(12).ToList();
            float margin = history.Count == 0 ? 105f * LeagueEconomy.RevenueIndex(date.Year) :
                history.Sum(m => m.TotalRevenueEok - m.TotalExpenseEok + m.PlayerPayrollExpenseEok) +
                (12 - history.Count) * 8.75f * LeagueEconomy.RevenueIndex(date.Year);
            var last = s.League.LastCompleted;
            int rank = last == null ? 5 : last.FinalSeasonOrder().FindIndex(x => x.Club.Id == 0) + 1;
            var proxy = new TradeClub { Name = s.ClubName, Roster = s.Roster, CashEok = s.Finance.CashEok,
                Negotiation = Negotiation(s), Strategy = rank >= 8 ? "리빌딩" : rank <= 4 ? "우승 도전" : "균형 운영" };
            var roles = new[] {"SP","RP","C","1B","2B","3B","SS","LF","CF","RF"};
            proxy.PriorityPosition = roles.OrderBy(role =>
            {
                var scores = All(s).Where(p => Available(s,p,date) && Role(p) == role)
                    .Select(p => RivalOperations.Estimate(p,proxy)).OrderByDescending(x => x).Take(role == "SP" ? 5 : role == "RP" ? 7 : 1).ToList();
                int slots = role == "SP" ? 5 : role == "RP" ? 7 : 1;
                return (scores.Sum() + 42f * (slots - scores.Count)) / slots;
            }).First();
            int year = ForeignPlayerMarket.ContractSeason(date);
            proxy.PayrollBudgetEok = RivalOperations.PayrollTarget(proxy, margin,
                history.Count == 0 ? 0f : history.Take(3).Average(x => x.NetIncomeEok), year, s.Finance.GetDomesticCapBand(year));
            return proxy;
        }

        public void Operate(GameSession s, DateTime date, bool drafted)
        {
            if (DynastyEnding.IsComplete(s)) return;
            if (drafted) MakeDraftRoom(s, date);
            int month = date.Year * 12 + date.Month;
            if (_lastMonth == month && !drafted) return;
            _lastMonth = month;
            if (date.Month <= 3 || date.Month == 12) s.RosterManagement.AutoRenewAll(date);
            foreach (var staff in s.Staff.Members.Where(x => x.ContractYears <= 0).ToList())
                if (s.Finance.CashEok > Reserve(date)) s.Staff.Renew(staff, StaffData.RenewalSalary(staff, date.Year), 2);
            if (s.Finance.CashEok < Reserve(date) && s.Board.Current != null && s.Board.Current.RemainingSupportEok > 0f)
                s.Board.RequestSupport(s, Math.Min(s.Board.Current.RemainingSupportEok, Reserve(date) - s.Finance.CashEok));
            var proxy = Proxy(s,date);
            if (FAMarket.IsOpen(date))
            {
                foreach (var p in All(s).Where(p => p.IsForeignPlayer && p.RenewalPendingSeason > 0).ToList())
                {
                    var q = s.RosterManagement.RenewalQuote(p, proxy.Negotiation);
                    if (s.Finance.CashEok - q.CounterBonusEok >= Reserve(date) && Payroll(s) + q.CounterEok <= proxy.PayrollBudgetEok &&
                        s.RosterManagement.Renew(p, q.CounterEok, q.CounterBonusEok, proxy.Negotiation, date) == null) continue;
                    if (date.Month == 3) s.RosterManagement.DeclineForeignRenewal(p, date);
                }
                // Compete for value and positional upgrades; never guarantee a signing.
                var market = s.FreeAgents.Candidates.Where(c => c.Player != null && !c.Player.Retired)
                    .OrderByDescending(c => RivalOperations.Estimate(c.Player,proxy) - c.Asking.SalaryEok / LeagueEconomy.SalaryIndex(date.Year) * 1.8f +
                        (c.Origin == null ? 7f : 0f) + (Role(c.Player) == proxy.PriorityPosition ? 8f : 0f)).Take(10).ToList();
                int signed = 0;
                foreach (var c in market)
                {
                    if (signed >= 2 || s.Finance.CashEok < Reserve(date)) break;
                    if (RivalOperations.FAInterest(proxy,c,c.Asking.Years) <= 0f && c.Origin != null) continue;
                    if (s.FreeAgents.DevOwnerBid(s,c,proxy.PayrollBudgetEok,proxy.Negotiation)) signed++;
                }
                for (int i = 0; i < 4; i++)
                {
                    var choice = s.ForeignMarket.Candidates
                        .Where(c => s.ForeignMarket.CanSign(c,s.Roster,ForeignPlayerMarket.ContractSeason(date),
                           s.ForeignMarket.GetNegotiatedTotalUsd(c,proxy.Negotiation),out _))
                        .OrderByDescending(c => RivalOperations.Estimate(c.Player,proxy)).FirstOrDefault();
                    if (choice == null) break;
                    float cost = ForeignPlayerMarket.UsdToEok(s.ForeignMarket.GetNegotiatedTotalUsd(choice,proxy.Negotiation));
                    if (s.Finance.CashEok - cost * .20f < Reserve(date) || Payroll(s) + cost * .80f > proxy.PayrollBudgetEok) break;
                    if (PlayerRecruitment.SignForeign(s,choice,out _) != null) break;
                }
            }
            if (date.Month <= 9)
            {
                for (int i = 0; i < 4; i++)
                {
                    var active = All(s).Where(p => Available(s,p,date)).ToList();
                    int hitGap = Math.Max(0,25-active.Count(p=>!p.IsPitcher)), armGap = Math.Max(0,22-active.Count(p=>p.IsPitcher));
                    if (RosterManagement.DomesticCount(s.Roster) >= 68 ||
                        (hitGap == 0 && armGap == 0 && (date.Month > 7 || RosterManagement.DomesticCount(s.Roster) >= 57))) break;
                    var choice = s.Tryouts.Candidates.Where(c => !c.Player.Retired && !c.Player.IsForeignPlayer && c.Player.DraftEntrySeason <= date.Year &&
                        !MilitaryRules.IsServing(c.Player,date) && !PlayerLifeEvents.IsSuspended(c.Player,date) &&
                        (s.Injuries == null || !s.Injuries.IsUnavailable(c.Player,date)) &&
                        ((hitGap == 0 && armGap == 0) || (c.Player.IsPitcher ? armGap > 0 : hitGap > 0)))
                        .Select(c => new { Candidate = c, Salary = s.Tryouts.GetNegotiatedSalary(c,proxy.Negotiation,date.Year) })
                        .Where(x => s.Finance.CashEok - x.Salary * .2f >= Reserve(date) && Payroll(s) + x.Salary <= proxy.PayrollBudgetEok)
                        .OrderByDescending(x => RivalOperations.Estimate(x.Candidate.Player,proxy) -
                            x.Salary / LeagueEconomy.SalaryIndex(date.Year) * 4f + (x.Candidate.Player.IsPitcher ? armGap : hitGap)*3f).FirstOrDefault();
                    if (choice == null || PlayerRecruitment.SignTryout(s,choice.Candidate,out _) != null) break;
                }
            }
            if (date.Month == 6 || date.Month == 11) TryTrade(s, proxy, date);
            s.RosterManagement.ReviewOwn(date);
        }

        private static void MakeDraftRoom(GameSession s, DateTime date)
        {
            int needed = Math.Min(8, s.Draft.History.Count(p=>p.IsOwn && p.Status==DraftPickStatus.Pending));
            int excess = RosterManagement.DomesticCount(s.Roster) + needed - RosterManagement.DomesticLimit;
            if (excess <= 0) return;
            var proxy = Proxy(s,date);
            foreach (var p in s.Roster.SecondTeam.Where(p=>!p.IsForeignPlayer && p.Age>=26 && p.ContractYears<=1 &&
                p.DraftEntrySeason<=date.Year-2 && !MilitaryRules.IsServing(p,date) && !p.FACompensationReserved)
                .OrderBy(p=>RivalOperations.Estimate(p,proxy)).ToList())
            {
                if (excess <= 0) break;
                if (All(s).Count(x=>x!=p && x.IsPitcher==p.IsPitcher && Available(s,x,date)) < (p.IsPitcher?22:25)) continue;
                if (s.Finance.CashEok - s.RosterManagement.ReleaseCost(p,date) < Reserve(date)) continue;
                if (s.RosterManagement.Release(p,date)==null) excess--;
            }
        }
        private static void TryTrade(GameSession s, TradeClub proxy, DateTime date)
        {
            if (!TradeMarket.IsOpen(date)) return;
            foreach (var club in s.Trades.Clubs)
            {
                var incoming = RosterManagement.Players(club.Roster).Where(p=>!p.IsForeignPlayer && Role(p)==proxy.PriorityPosition &&
                    Available(s,p,date)).OrderByDescending(p=>RivalOperations.Estimate(p,proxy)).Take(2).ToList();
                var outgoing = s.Roster.SecondTeam.Where(p=>!p.IsForeignPlayer && Role(p)==club.PriorityPosition && Available(s,p,date) &&
                    All(s).Count(x=>x!=p && x.IsPitcher==p.IsPitcher && Available(s,x,date)) >= (p.IsPitcher?22:25))
                    .OrderByDescending(p=>RivalOperations.Estimate(p,club)).Take(2).ToList();
                foreach (var p in outgoing)
                foreach (var q in incoming)
                {
                    if (RivalOperations.Estimate(q,proxy) - RivalOperations.Estimate(p,proxy) < 3f ||
                        Payroll(s)-p.SalaryEok-p.FAAnnualOptionEok+q.SalaryEok+q.FAAnnualOptionEok > proxy.PayrollBudgetEok) continue;
                    if (s.Trades.Execute(date,club,s.Roster,new[]{p},new[]{q},proxy.Negotiation,s.Difficulty,s).Accepted) return;
                }
            }
        }
    }
}
#endif


