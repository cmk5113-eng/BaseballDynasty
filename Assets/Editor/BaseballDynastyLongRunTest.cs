#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

// Run from the editor menu or -batchmode -executeMethod BaseballDynastyLongRunTest.RunTenSeasons.
// Fresh sessions only; real save slots are never opened or overwritten.
public static class BaseballDynastyLongRunTest
{
    private const int FirstYear = 2027;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [MenuItem("Baseball Dynasty/Tests/Long Run - 3 Seasons")]
    public static void RunQuick() => Run(DifficultyRules.Normal, 3);

    [MenuItem("Baseball Dynasty/Tests/Long Run - 10 Seasons")]
    public static void RunTenSeasons() => Run(DifficultyRules.Normal, 10);

    [MenuItem("Baseball Dynasty/Tests/Long Run - 100 Seasons (Very Slow)")]
    public static void RunHundredSeasons() => Run(DifficultyRules.Normal, DynastyEnding.Years);

    [MenuItem("Baseball Dynasty/Tests/Long Run - All Difficulties (5 Seasons Each)")]
    public static void RunAllDifficulties()
    {
        foreach (var mode in new[] { DifficultyRules.Normal, DifficultyRules.Hard, DifficultyRules.Hardcore })
            if (!Run(mode, 5)) break;
    }

    // An integrated suite must distinguish a cancelled run from a passed run.
    public static void RunForIntegration()
    {
        if (!Run(DifficultyRules.Normal, 3)) throw new OperationCanceledException("Long-run diagnostic cancelled.");
    }

    private static bool Run(string difficulty, int years)
    {
        var report = new StringBuilder();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var end = new DateTime(FirstYear + years, 1, 1);
        GameSession s = null;
        int turns = 0, warnings = 0, completed = 0;
        string status = "FAIL";
        string path = Path.Combine("Temp", "BaseballDynastyDiagnostics",
            "long-run-" + DifficultyRules.Level(difficulty) + "-" + years + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", Invariant) + ".txt");
        report.AppendLine("Baseball Dynasty " + GameVersion.Display + " long-run diagnostic: " + difficulty + " / " + years + " seasons");
        report.AppendLine("Policy: delegate draft, sign affordable picks at asking bonus, auto-renew salaries. No injected cash, manual FA/trades or sponsor actions.");
        report.AppendLine("Warnings are balance signals, not structural failures. Save round trips are in memory.");
        try
        {
            s = DifficultyRules.CreateNewSession(difficulty);
            Check(s.Calendar.CurrentDate == new DateTime(FirstYear, 1, 1), "Unexpected campaign start");
            AuditLive(s);
            while (s.Calendar.CurrentDate < end)
            {
                var from = s.Calendar.CurrentDate;
                if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar(
                    "Baseball Dynasty long run", difficulty + " / " + from.ToString("yyyy-MM-dd", Invariant),
                    (float)((from - new DateTime(FirstYear, 1, 1)).TotalDays / (end - new DateTime(FirstYear, 1, 1)).TotalDays)))
                    throw new OperationCanceledException("Cancelled by editor user.");
                Check(++turns <= years * 40, "Turn limit exceeded");
                var result = SeasonTurnRunner.Advance(s);
                var date = s.Calendar.CurrentDate;
                Check(result.PreviousDate == from && result.Milestone.Date == date && date > from && date <= end, "Calendar did not advance correctly");
                if (s.Draft.InProgress) s.Draft.DelegateRemaining(65);
                Check(!s.Draft.InProgress, "Delegated draft did not finish");
                if (!DynastyEnding.IsComplete(s))
                {
                if (date.Month <= 3 || date.Month == 12) s.RosterManagement.AutoRenewAll(date);
                // Pending rights can be signed on a later turn if cash or roster capacity improves.
                foreach (var pick in s.Draft.History.Where(p => p.IsOwn && p.Status == DraftPickStatus.Pending).ToList())
                    if (s.Draft.ReviewContract(pick, pick.AskingBonusEok, 50, date) == null)
                        Check(s.Draft.SignOwn(pick, pick.AskingBonusEok, 50, date) == null, "Validated rookie contract was rejected");
                }
                AuditLive(s);

                if (date.Year == from.Year) continue;
                int year = date.Year - 1;
                var regular = s.League.Seasons.Single(x => x.Year == year);
                var futures = s.League.Futures.ForYear(year);
                AuditSeason(regular, LeagueSeason.GamesPerTeam);
                AuditSeason(futures, FuturesLeague.GamesPerTeam);
                Check(regular.Postseason != null && regular.Postseason.Complete && regular.Postseason.Champion != null &&
                    regular.Postseason.RunnerUp != null && regular.Postseason.Champion != regular.Postseason.RunnerUp &&
                    regular.Awards != null, "Missing postseason or season awards for " + year);
                Check(s.Career.LastProcessedSeason == year, "Missing career season close");
                var picks = s.Draft.History.Where(p => p.ClassYear == year + 1).ToList();
                Check(picks.Count == DraftMarket.ClubCount * DraftMarket.Rounds &&
                    picks.Select(p => p.Overall).OrderBy(x => x).SequenceEqual(Enumerable.Range(1, DraftMarket.ClubCount * DraftMarket.Rounds)),
                    "Missing or duplicate draft pick slots for " + year);

                string before = Snapshot(s);
                var bytes = GameSaveStore.Encode(s);
                var loaded = GameSaveStore.Decode(bytes);
                Check(before == Snapshot(loaded), "Annual save round-trip state differs for " + year);
                AuditLive(loaded);
                s = loaded; // next season must continue from the restored graph, not the original session.

                int forfeits = regular.Schedule.Count(g => g.Forfeit);
                int futuresForfeits = futures.Schedule.Count(g => g.Forfeit);
                int minRoster = s.League.Clubs.Min(x => RosterManagement.Players(x.Roster).Count());
                float minCash = s.Trades.Clubs.Min(x => x.CashEok);
                report.AppendLine(string.Format(Invariant,
                    "{0}: regular {1}G, futures {2}G, forfeits {3}/{4}, runs/game {5:F2}, champion {6}, own cash {7:F2}억, rival min cash {8:F2}억, own net {9:F2}억, roster own/min {10}/{11}, draft signed {12}/{13}, retired total {14}, rookie supply {15}, save {16:F2} MiB",
                    year, regular.GamesPlayed, futures.GamesPlayed, forfeits, futuresForfeits,
                    regular.Schedule.Average(g => g.AwayRuns + g.HomeRuns), regular.Postseason.Champion.Name(s.ClubName),
                    s.Finance.CashEok, minCash, s.Finance.GetYearNetIncome(year), RosterManagement.Players(s.Roster).Count(), minRoster,
                    picks.Count(p => p.Status == DraftPickStatus.Signed), picks.Count, s.Career.Retirements.Count,
                    s.Tryouts.Supply.ActiveCount(s.Tryouts), bytes.Length / (1024d * 1024d)));
                if (forfeits + futuresForfeits > 0) Warn(report, ref warnings, year, "Forfeited games: " + (forfeits + futuresForfeits));
                if (minRoster < 35) Warn(report, ref warnings, year, "Roster below 35 players: " + minRoster);
                if (s.Finance.CashEok < 0f || minCash < 0f) Warn(report, ref warnings, year, "Negative club cash");
                if (picks.Count(p => p.Status == DraftPickStatus.Signed) < 30)
                    Warn(report, ref warnings, year, "Fewer than 30 signed rookies league-wide by January 1");
                completed++;
                Debug.Log("Long-run " + difficulty + ": " + year + " audited; " + bytes.Length + " compressed bytes.");
            }
            Check(completed == years, "Not all requested seasons completed");
            if (years == DynastyEnding.Years)
            {
                Check(DynastyEnding.IsComplete(s) && s.League.Seasons.Count == DynastyEnding.Years, "100-year ending did not persist");
                bool blocked = false;
                try { SeasonTurnRunner.Advance(s); } catch (InvalidOperationException) { blocked = true; }
                Check(blocked, "Completed campaign could still advance after load");
            }
            status = warnings == 0 ? "PASS" : "PASS WITH WARNINGS";
        }
        catch (OperationCanceledException)
        {
            status = "CANCELLED";
        }
        catch (Exception ex)
        {
            report.AppendLine("ERROR at " + (s == null ? "initialization" : s.Calendar.CurrentDate.ToString("yyyy-MM-dd", Invariant)));
            report.AppendLine(ex.ToString());
            throw;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            report.AppendLine(string.Format(Invariant, "{0}: {1}/{2} seasons, {3} turns, {4} warnings, {5:F1}s",
                status, completed, years, turns, warnings, watch.Elapsed.TotalSeconds));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report.ToString(), Encoding.UTF8);
            Debug.Log("Baseball Dynasty long-run " + status + " / " + Path.GetFullPath(path) + "\n" + report);
        }
        return status != "CANCELLED";
    }

    private static void AuditLive(GameSession s)
    {
        var date = s.Calendar.CurrentDate;
        Check(s.League.Clubs.Count == 10 && s.Trades.Clubs.Count == 9, "Invalid league size");
        int activeYear = DynastyEnding.IsComplete(s) ? DynastyEnding.LastYear : date.Year;
        Check(s.League.Current.Year == activeYear && s.League.Futures.Current.Year == activeYear &&
            s.League.Seasons.Count == activeYear - FirstYear + 1 && s.League.Futures.Seasons.Count == s.League.Seasons.Count, "Season/calendar mismatch");
        Check(s.Business.Cursor == date && s.Injuries.Cursor == date && s.Facilities.CurrentDate == date, "Subsystem date mismatch");
        Check(ReferenceEquals(s.League.Clubs[0].Roster, s.Roster), "Owner roster reference mismatch");
        var active = new HashSet<PlayerData>();
        foreach (var club in s.League.Clubs)
        {
            if (club.Id != 0)
                Check(ReferenceEquals(club.Rival, s.Trades.Clubs[club.Id - 1]) && ReferenceEquals(club.Roster, club.Rival.Roster), "Rival roster reference mismatch");
            var players = RosterManagement.Players(club.Roster).ToList();
            Check(DraftMarket.DomesticCount(club.Roster) <= DraftMarket.DomesticRosterLimit &&
                club.Roster.GetRegularForeignCount() <= 3 && club.Roster.GetRegularForeignPitcherCount() <= 2 &&
                club.Roster.GetAsianQuotaCount() <= 1, "Roster quota exceeded: " + club.Id);
            Check(club.Roster.FirstTeam.Count <= RosterManagement.FirstTeamLimit(date), "First-team quota exceeded: " + club.Id);
            Check(players.Select(p => p.JerseyNumber).Distinct().Count() == players.Count, "Duplicate jersey number: " + club.Id);
            foreach (var p in players)
                Check(p != null && !p.Retired && p.JerseyNumber >= 1 && p.JerseyNumber <= 99 &&
                    !club.Roster.RetiredNumbers.Contains(p.JerseyNumber) && active.Add(p) && Finite(p.SalaryEok) && p.SalaryEok >= 0f,
                    "Invalid or duplicate active player: club " + club.Id);
        }
        Check(!s.Tryouts.Candidates.Any(x => active.Contains(x.Player)) &&
            !s.ForeignMarket.Candidates.Any(x => active.Contains(x.Player)), "Active player listed on open market");
        Check(s.Tryouts.Supply.ActiveCount(s.Tryouts) <= PlayerSupply.ActiveLimit, "Rookie supply cap exceeded");
        Check(Finite(s.Finance.CashEok) && s.Trades.Clubs.All(x => Finite(x.CashEok)), "Non-finite cash");
        int months = (date.Year - FirstYear) * 12 + date.Month - 1;
        Check(s.Finance.Reports.Count == months && s.Finance.Reports.Select(x => (x.Year, x.Month)).Distinct().Count() == months,
            "Missing or duplicate owner monthly reports");
        Check(s.Rivals.Reports.Count == months * 9 && s.Rivals.Reports.Select(x => (x.ClubId, x.Year, x.Month)).Distinct().Count() == months * 9,
            "Missing or duplicate rival monthly reports");
        foreach (var r in s.Finance.Reports)
            Check(Finite(r.CashAfterEok) && Near(r.TotalRevenueEok - r.TotalExpenseEok, r.NetIncomeEok), "Owner monthly income mismatch");
        foreach (var r in s.Rivals.Reports)
            Check(Finite(r.CashAfterEok) && Near(r.RevenueEok - r.PayrollEok - r.OtherExpenseEok, r.NetEok), "Rival monthly income mismatch");
    }

    private static void AuditSeason(LeagueSeason season, int gamesPerTeam)
    {
        Check(season != null && season.Complete && season.Schedule.Count == 10 * gamesPerTeam / 2 &&
            season.GamesPlayed == season.Schedule.Count && season.Schedule.All(g => g.Played), "Incomplete or invalid season schedule");
        foreach (var t in season.Standings)
        {
            var games = season.Schedule.Where(g => g.Involves(t.Club.Id)).ToList();
            Check(games.Count == gamesPerTeam && t.Games == gamesPerTeam &&
                t.Wins == games.Count(g => g.ResultFor(t.Club.Id) > 0) &&
                t.Losses == games.Count(g => g.ResultFor(t.Club.Id) < 0) &&
                t.Ties == games.Count(g => g.ResultFor(t.Club.Id) == 0) &&
                t.Runs == games.Sum(g => g.Home.Id == t.Club.Id ? g.HomeRuns : g.AwayRuns) &&
                t.RunsAllowed == games.Sum(g => g.Home.Id == t.Club.Id ? g.AwayRuns : g.HomeRuns), "Standings mismatch: " + season.Year + " club " + t.Club.Id);
            Check(!games.GroupBy(g => g.Date).Any(g => g.Count() > 1), "Two scheduled games on same day: club " + t.Club.Id);
        }
        Check(season.Standings.Count == 10 && season.Standings.Select(t => t.Club.Id).Distinct().Count() == 10, "Missing standings");
        foreach (var g in season.Schedule)
        {
            string label = season.Year + "/" + g.Date.ToString("MM-dd", Invariant) + " " + g.Away.Id + "@" + g.Home.Id;
            Check(g.Date.Year == season.Year && g.Away.Id != g.Home.Id && g.HomeRuns >= 0 && g.AwayRuns >= 0, "Invalid game: " + label);
            if (g.Forfeit) continue;
            Check(g.AwayInnings.Sum() == g.AwayRuns && g.HomeInnings.Where(n => n >= 0).Sum() == g.HomeRuns, "Inning score mismatch: " + label);
            Check(g.AwayBatters.Sum(b => b.R) == g.AwayRuns && g.HomeBatters.Sum(b => b.R) == g.HomeRuns,
                "Batter run mismatch: " + label);
            Check(g.AwayPitchers.Sum(p => p.R) == g.HomeRuns && g.HomePitchers.Sum(p => p.R) == g.AwayRuns,
                "Pitcher run mismatch: " + label);
        }
    }

    // Exact text snapshot of selected persisted values; do not depend on object hash codes after loading.
    private static string Snapshot(GameSession s)
    {
        var b = new StringBuilder();
        b.Append(s.Difficulty).Append('|').Append(s.Calendar.CurrentDate.Ticks).Append('|')
            .Append(s.Finance.CashEok.ToString("R", Invariant)).Append('|').Append(s.Career.Retirements.Count)
            .Append('|').Append(s.Career.HallOfFame.Count).Append('|').Append(s.Tryouts.Candidates.Count)
            .Append('|').Append(s.ForeignMarket.Candidates.Count).Append('|').Append(s.FreeAgents.Candidates.Count)
            .Append('|').Append(s.Tryouts.Supply.History.Count).Append('|').Append(s.FanCount);
        foreach (var club in s.League.Clubs)
        {
            b.Append('|').Append(club.Id).Append('|').Append(club.Rival?.CashEok.ToString("R", Invariant));
            foreach (var p in RosterManagement.Players(club.Roster))
                b.Append('|').Append(p.Name).Append(':').Append(p.JerseyNumber).Append(':').Append(p.Age).Append(':')
                    .Append(p.ContractYears).Append(':').Append(p.SalaryEok.ToString("R", Invariant)).Append(':').Append(p.DraftEntrySeason);
            b.Append('|').Append(club.Roster.FirstTeam.Count).Append('|').Append(club.Roster.SecondTeam.Count);
        }
        foreach (var season in s.League.Seasons.Concat(s.League.Futures.Seasons))
        {
            b.Append('|').Append(season.Year).Append(':').Append(season.GamesPlayed).Append(':').Append(season.Players.Count)
                .Append(':').Append(season.Postseason?.Champion?.Id ?? -1);
            foreach (var g in season.Schedule)
                b.Append('|').Append(g.Date.Ticks).Append(':').Append(g.Away.Id).Append(':').Append(g.Home.Id)
                    .Append(':').Append(g.Played).Append(':').Append(g.Forfeit).Append(':').Append(g.AwayRuns).Append(':').Append(g.HomeRuns);
        }
        foreach (var pick in s.Draft.History)
            b.Append('|').Append(pick.ClassYear).Append(':').Append(pick.Overall).Append(':').Append((int)pick.Status)
                .Append(':').Append(pick.Prospect?.Player?.Name);
        foreach (var r in s.Finance.Reports)
            b.Append('|').Append(r.Year).Append(':').Append(r.Month).Append(':').Append(r.CashAfterEok.ToString("R", Invariant));
        foreach (var r in s.Rivals.Reports)
            b.Append('|').Append(r.ClubId).Append(':').Append(r.Year).Append(':').Append(r.Month).Append(':').Append(r.CashAfterEok.ToString("R", Invariant));
        return b.ToString();
    }

    private static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
    private static bool Near(float a, float b) => Finite(a) && Finite(b) && Math.Abs(a - b) <= 0.01f;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Long-run invariant failed: " + message);
    }
    private static void Warn(StringBuilder report, ref int warnings, int year, string message)
    {
        warnings++;
        report.AppendLine("  WARNING " + year + ": " + message);
    }
}
#endif
