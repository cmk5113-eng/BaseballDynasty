#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

// Explicit test list: compilation fails if an existing test is renamed or removed rather than silently skipping it.
public static class BaseballDynastyIntegrationSuite
{
    [MenuItem("Baseball Dynasty/Tests/Integration Suite")]
    public static void Run() => RunSuite(false);

    [MenuItem("Baseball Dynasty/Tests/Integration Suite + 3 Seasons")]
    public static void RunWithLongRun() => RunSuite(true);

    public static void RunForRelease() => RunSuite(true, true);

    private static void RunSuite(bool longRun, bool requireCompletion = false)
    {
        var tests = new List<(string Name, Action Execute)>
        {
            ("Aging", BaseballDynastyAgingSmokeTest.Run),
            ("Analytics", BaseballDynastyAnalyticsSmokeTest.Run),
            ("Match and calendar progress", BaseballDynastyProgressSmokeTest.Run),
            ("Existing club selection", BaseballDynastyClubSelectionSmokeTest.Run),
            ("Board", BaseballDynastyBoardSmokeTest.Run),
            ("Budget", BaseballDynastyBudgetSmokeTest.Run),
            ("Career", BaseballDynastyCareerSmokeTest.Run),
            ("Clubhouse", BaseballDynastyClubhouseSmokeTest.Run),
            ("Player thoughts", BaseballDynastyPlayerThoughtSmokeTest.Run),
            ("Coaching", BaseballDynastyCoachingSmokeTest.Run),
            ("Delegation", BaseballDynastyDelegationSmokeTest.Run),
            ("Development", BaseballDynastyDevelopmentSmokeTest.Run),
            ("Premium support", BaseballDynastyPremiumSupportSmokeTest.Run),
            ("Difficulty", BaseballDynastyDifficultySmokeTest.Run),
            ("Economy", BaseballDynastyEconomySmokeTest.Run),
            ("Fan", BaseballDynastyFanSmokeTest.Run),
            ("International", BaseballDynastyInternationalSmokeTest.Run),
            ("Manager", BaseballDynastyManagerSmokeTest.Run),
            ("Media", BaseballDynastyMediaSmokeTest.Run),
            ("News", BaseballDynastyNewsSmokeTest.Run),
            ("Overseas", BaseballDynastyOverseasSmokeTest.Run),
            ("OwnerProfile", BaseballDynastyOwnerProfileSmokeTest.Run),
            ("Personnel", BaseballDynastyPersonnelSmokeTest.Run),
            ("Rival", BaseballDynastyRivalSmokeTest.Run),
            ("Rivalry", BaseballDynastyRivalrySmokeTest.Run),
            ("Rookie", BaseballDynastyRookieSmokeTest.Run),
            ("Draft Combine", BaseballDynastyDraftCombineSmokeTest.Run),
            ("Korean name pool", BaseballDynastyKoreanNamePoolSmokeTest.Run),
            ("Salary", BaseballDynastySalarySmokeTest.Run),
            ("Save", BaseballDynastySaveSmokeTest.Run),
            ("Scouting", BaseballDynastyScoutingSmokeTest.Run),
            ("Supply", BaseballDynastySupplySmokeTest.Run),
            ("Tutorial", BaseballDynastyTutorialSmokeTest.Run),
            ("Venue", BaseballDynastyVenueSmokeTest.Run),
            ("Management lifecycle", BaseballDynastyManagementIntegrationTest.Run),
            ("Uniform design and save migration", BaseballDynastyUniformSmokeTest.Run),
            ("Player appearance and historical portraits", BaseballDynastyAppearanceSmokeTest.Run),
            ("Portrait image assets and layering", BaseballDynastyPortraitImageSmokeTest.Run),
            ("Save file integrity", BaseballDynastySaveFileIntegrityTest.Run),
            ("Alpha UI and resume", BaseballDynastyAlphaSmokeTest.Run),
            ("DEV benchmark", BaseballDynastyDevBenchmarkSmokeTest.Run),
            ("DEV two-club duel", BaseballDynastyDuelLabSmokeTest.Run),
            ("World Champions Cup", BaseballDynastyWorldCupSmokeTest.Run),
            ("50-year ironman", BaseballDynastyIronmanSmokeTest.Run),
            ("Owner Hall of Fame", BaseballDynastyOwnerHallSmokeTest.Run),
        };
        if (longRun) tests.Add(("3-season long run", BaseballDynastyLongRunTest.RunForIntegration));
        var report = new StringBuilder("Baseball Dynasty " + GameVersion.Display + " integration suite\n");
        var total = System.Diagnostics.Stopwatch.StartNew();
        int passed = 0, failed = 0, attempted = 0;
        bool cancelled = false;
        string path = Path.Combine("Temp", "BaseballDynastyDiagnostics",
            "integration-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture) + ".txt");
        try
        {
            foreach (var test in tests)
            {
                if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar(
                    "Baseball Dynasty integration suite", test.Name, (float)attempted / tests.Count))
                { cancelled = true; break; }
                var clock = System.Diagnostics.Stopwatch.StartNew();
                attempted++;
                try
                {
                    test.Execute();
                    passed++;
                    report.AppendLine("PASS | " + test.Name + " | " + clock.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + "s");
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                    report.AppendLine("CANCELLED | " + test.Name);
                    break;
                }
                catch (Exception error)
                {
                    failed++;
                    report.AppendLine("FAIL | " + test.Name + " | " + clock.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + "s");
                    report.AppendLine(error.ToString());
                    // Keep running independent tests after a failure; the final result still fails.
                }
            }
        }
        finally
        {
            if (!Application.isBatchMode) EditorUtility.ClearProgressBar();
            string status = failed > 0 ? "FAIL" : cancelled ? "CANCELLED" : "PASS";
            report.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0} | passed {1}, failed {2}, attempted {3}/{4}, {5:F2}s", status, passed, failed, attempted, tests.Count, total.Elapsed.TotalSeconds));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString() + "\nReport: " + Path.GetFullPath(path));
        }
        if (failed > 0) throw new InvalidOperationException("Integration failures: " + failed + ". See " + path);
        if (cancelled && (requireCompletion || Application.isBatchMode)) throw new OperationCanceledException("Integration cancelled. See " + path);
    }
}
#endif
