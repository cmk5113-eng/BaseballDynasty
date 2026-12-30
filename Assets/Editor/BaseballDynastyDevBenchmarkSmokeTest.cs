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

        using var run = new DevLongRunBenchmark(1, true);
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
        Directory.Delete(run.DirectoryName, true);
        Debug.Log("DEV benchmark smoke test passed.");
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

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
#endif
