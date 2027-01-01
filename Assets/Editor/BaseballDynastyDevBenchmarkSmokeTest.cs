#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDevBenchmarkSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/DEV Benchmark Smoke Test")]
    public static void Run()
    {
        var timing = new DevBenchmarkTiming();
        for (int i = 1; i <= 20; i++)
            timing.Add(new DateTime(2027, 1, i), 1, i, 2,
                new ProgressTiming { PreparationMs = 3, NewsMs = 5, NewsPreSyncMs = 1, NewsAdvanceMs = 4 });
        Check(timing.Steps == 20 && timing.SimulationMs == 210 && timing.P95Ms == 19 && timing.MaxMs == 20,
            "Turn timing summary");
        Check(timing.Parts.NewsPreSyncMs == 20 && timing.Parts.NewsAdvanceMs == 80 &&
            timing.Parts.OtherPostMs == 20 && timing.Parts.NewsMs == 100, "News timing partition");

        VerifyShortRosterAllocation();
        using var run = new DevLongRunBenchmark(1, true, false, true);
        Check(run.AutoManageOwner, "Automated owner must be honored in speed mode");
        Check(!Path.GetFullPath(run.DirectoryName).StartsWith(Path.GetFullPath(GameSaveStore.DirectoryPath) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase), "Benchmark must not target a live slot");
        var start = run.Date;
        run.Step();
        Check(run.Date > start && run.TotalTurns == 1, "Actual quick-boundary simulation turn");
        run.Finish("CANCELLED");
        Check(run.Finished && run.Completed.Count == 0 && File.ReadAllText(Path.Combine(run.DirectoryName, "summary.txt")).Contains("status=CANCELLED"),
            "Cancellation report");
        Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "turns.csv")).Length == 2, "One turn CSV");
        Check(File.ReadAllText(Path.Combine(run.DirectoryName, "years.csv")).Contains(",PARTIAL,"), "Partial year CSV");
        Check(!Directory.Exists(Path.Combine(run.DirectoryName, "checkpoint")), "Checkpoint cleanup");
        Check(File.Exists(Path.Combine(run.DirectoryName, "forfeits.csv")) &&
            File.Exists(Path.Combine(run.DirectoryName, "rosters.csv")), "Speed-mode roster and forfeit diagnostics");
        Directory.Delete(run.DirectoryName, true);
        Debug.Log("DEV benchmark smoke test passed.");
    }

    private static void VerifyShortRosterAllocation()
    {
        var s = DifficultyRules.CreateNewSession(DifficultyRules.Normal);
        var date = s.Calendar.CurrentDate;
        var players = RosterManagement.Players(s.Roster).Where(p => RosterManagement.AvailableForRoster(p, date, s.Injuries)).ToList();
        var selected = players.Where(p => !p.IsPitcher).Take(18).Concat(players.Where(p => p.IsPitcher).Take(6)).ToList();
        Check(selected.Count == 24, "Healthy short-roster fixture");
        s.Roster.FirstTeam.Clear(); s.Roster.SecondTeam.Clear(); s.Roster.SecondTeam.AddRange(selected);
        s.RosterManagement.ReviewOwn(date);
        Check(s.Roster.FirstTeam.Count(p => !p.IsPitcher) == 9 && s.Roster.SecondTeam.Count(p => !p.IsPitcher) == 9,
            "18 healthy hitters fill both lineups rather than forcing farm forfeit");
        Check(s.Roster.FirstTeam.Count(p => p.IsPitcher) == 5 && s.Roster.SecondTeam.Count(p => p.IsPitcher) == 1,
            "Six available pitchers preserve a farm starter");
        Check(RosterManagement.Players(s.Roster).Distinct().Count() == selected.Count, "No invented or duplicated athletes");
    }

    [MenuItem("Baseball Dynasty/Tests/DEV Benchmark - 1 Season (Calendar)")]
    public static void RunOneSeason()
    {
        using var run = new DevLongRunBenchmark(1, false);
        try
        {
            while (!run.Finished)
            {
                if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("DEV speed benchmark",
                    run.Date.ToString("yyyy-MM-dd") + " / " + run.StageLabel,
                    (float)((run.Date - new DateTime(DynastyEnding.StartYear, 1, 1)).TotalDays / 365d)))
                {
                    run.Finish("CANCELLED");
                    throw new OperationCanceledException();
                }
                run.Step();
            }
            Check(run.Status == "COMPLETE" && run.Completed.Count == 1 && run.Completed[0].SaveBytes > 0,
                "Annual save and restore benchmark");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "months.csv")).Length == 13, "Twelve completed monthly records");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "years.csv")).Length == 2, "One completed annual record");
            Check(File.ReadLines(Path.Combine(run.DirectoryName, "years.csv")).First().Contains("archive_file_bytes,archive_folder_bytes"),
                "Incremental archive diagnostics");
            var sample = run.Completed[0];
            Check(sample.ManagedBeforeSave > 0 && sample.ManagedAfterSave > 0 && sample.ManagedAfterLoad > 0 &&
                sample.ManagedRetainedBytes > 0 && sample.MemoryCollectionMs >= 0 && sample.ExpandedRecordCacheSeasons <= 3,
                "Separate pre/post checkpoint and post-collection heap measurements");
            var rows = File.ReadAllLines(Path.Combine(run.DirectoryName, "years.csv"));
            Check(rows[0].Contains("managed_retained_bytes,memory_gc_ms,archived_record_seasons") &&
                rows[0].Split(',').Length == rows[1].Split(',').Length, "Heap diagnosis CSV columns");
            Check(File.Exists(Path.Combine(run.DirectoryName, "forfeits.csv")) && File.Exists(Path.Combine(run.DirectoryName,"rosters.csv")),
                "Forfeit and roster diagnostics survive checkpoint replacement");
            Check(!Directory.Exists(Path.Combine(run.DirectoryName, "checkpoint")), "Checkpoint cleanup");
        }
        catch (Exception ex)
        {
            if (!run.Finished) run.Finish("FAIL", ex);
            throw;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Debug.Log("DEV benchmark report: " + run.DirectoryName);
        }
    }

    [MenuItem("Baseball Dynasty/Tests/DEV Balance - 1 Season")]
    public static void RunBalanceSeason()
    {
        using var run = new DevLongRunBenchmark(1, false, true, true);
        try
        {
            while (!run.Finished)
            {
                if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("DEV balance benchmark",
                    run.Date.ToString("yyyy-MM-dd") + " / " + run.StageLabel,
                    (float)((run.Date - new DateTime(DynastyEnding.StartYear, 1, 1)).TotalDays / 365d)))
                {
                    run.Finish("CANCELLED");
                    throw new OperationCanceledException();
                }
                run.Step();
            }
            Check(run.BalanceOnly && run.AutoManageOwner && run.Status == "COMPLETE" && run.Completed.Count == 1 &&
                run.Completed[0].SaveBytes < 0 && !string.IsNullOrEmpty(run.Completed[0].BalanceBrief),
                "Completed balance benchmark without annual checkpoint");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "balance_league.csv")).Length == 3, "Two leagues");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "balance_salary.csv")).Length == 6, "Five salary groups");
            var salaryHeader = File.ReadLines(Path.Combine(run.DirectoryName, "balance_salary.csv")).First();
            Check(salaryHeader.Contains("base_year_median_rate_eok") && salaryHeader.Contains("farm_regular_base_year_median_eok") &&
                salaryHeader.Contains("domestic_minimum_rate_share"), "Real and role-specific salary diagnostics");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "balance_clubs.csv")).Length == 11, "Ten club reports");
            Check(File.ReadLines(Path.Combine(run.DirectoryName, "balance_clubs.csv")).First().Contains("cap_floor_distribution_eok"), "Floor distribution diagnostics");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "balance_rosters.csv")).Length == 121, "Twelve monthly roster snapshots for ten clubs");
            Check(File.ReadAllLines(Path.Combine(run.DirectoryName, "balance_players.csv")).Length > 1, "Player statistics");
            Check(File.ReadAllText(Path.Combine(run.DirectoryName, "balance_forfeits.csv")).Contains("lineup_slots,starter_present"), "Forfeit diagnostics");
            Check(File.ReadAllText(Path.Combine(run.DirectoryName, "balance_fa.csv")).Contains("guaranteed_eok,maximum_eok"), "FA diagnostics");
            Check(!Directory.Exists(Path.Combine(run.DirectoryName, "checkpoint")), "Balance skips checkpoint");
        }
        catch (Exception ex)
        {
            if (!run.Finished) run.Finish("FAIL", ex);
            throw;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Debug.Log("DEV balance report: " + run.DirectoryName);
        }
    }

    [MenuItem("Baseball Dynasty/Tests/Full Auto Progress - 1 Season")]
    public static void RunAutoProgress()
    {
        var s=new GameSession();
        var auto=new OwnerAutoManagement();
        var start=s.Calendar.CurrentDate;
        var target=new DateTime(start.Year+1,1,1);
        auto.Tick(s);
        Check(s.Business.ActiveSponsors(start).Count()==3,"Autopilot signs ordinary sponsorships");
        int turns=0;
        try
        {
            while(s.Calendar.CurrentDate<target)
            {
                if(!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("Full auto progress",
                    s.Calendar.CurrentDate.ToString("yyyy-MM-dd"),(float)((s.Calendar.CurrentDate-start).TotalDays/365d)))
                    throw new OperationCanceledException();
                var from=s.Calendar.CurrentDate;
                auto.AdvanceOne(s);
                Check(s.Calendar.CurrentDate>from && !s.Draft.InProgress,"Auto advances without manual draft confirmation");
                Check(++turns<=367,"Auto-progress turn safety");
            }
            Check(s.Draft.History.Any(p=>p.IsOwn),"Automatic owner draft choices recorded");
            Check(s.Calendar.CurrentDate>=target,"Full season progressed without interaction");
            Debug.Log("Full auto progress regression passed: "+turns+" turns.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
#endif

