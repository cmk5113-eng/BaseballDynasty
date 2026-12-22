#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

// Fast boundary and aggregation diagnostic, without touching any real save slot.
public static class BaseballDynastyEndingSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/100-Year Ending Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        Check(s.Calendar.CurrentDate == new DateTime(2027, 1, 1), "Campaign start");
        var end = new DateTime(2127, 1, 1);
        Check(DynastyEnding.EndDate == end && DynastyEnding.LastYear == 2126, "100 seasons inclusive");
        Check(!DynastyEnding.IsComplete(end.AddDays(-1)), "Ending should not fire prematurely");
        Check(DynastyEnding.IsComplete(end) && DynastyEnding.IsComplete(end.AddYears(1)), "Ending and older over-limit saves");
        Check(DynastyEnding.ClampTarget(end.AddYears(1)) == end, "Quick target cap");
        Check(DynastyEnding.ClampTarget(end.AddDays(-1)) == end.AddDays(-1), "Earlier targets unchanged");

        var season = s.League.Current;
        season.Standings[0].Wins = 90;
        season.Standings[0].Losses = 50;
        season.Standings[0].Ties = 4;
        var player = s.Roster.FirstTeam.First();
        var record = new SeasonPlayerRecord { Player = player, LastClubId = 1 };
        record.ClubSplit(0).Batting.H = 120;
        record.ClubSplit(0).Batting.HR = 25;
        record.ClubSplit(1).Batting.H = 1000;
        record.ClubSplit(1).Batting.HR = 500;
        season.Players.Add(player, record);
        s.Finance.Reports.Add(new MonthlyFinanceReport { Year = 2027, Month = 5, Attendance = 53000, NetIncomeEok = 12f });
        s.Finance.Reports.Add(new MonthlyFinanceReport { Year = 2127, Month = 1, Attendance = 9999, NetIncomeEok = 200f });
        var summary = DynastyEnding.Summarize(s);
        Check(summary.Wins == 90 && summary.Losses == 50 && summary.Ties == 4, "Own regular season record");
        Check(summary.HitLeader.EndsWith("120안타") && summary.HomeRunLeader.EndsWith("25홈런"), "Only own club splits count");
        Check(summary.Attendance == 53000 && summary.NetIncomeEok == 12, "Exclude the 101st year");
        while (s.Calendar.CurrentDate < end.AddDays(-1)) s.Calendar.AdvanceOneDay();
        Check(SeasonTurnRunner.NextGameTurnDate(s) == end && SeasonTurnRunner.NextQuickStep(s,end.AddYears(1)) == end, "Final turn target");
        s.Calendar.AdvanceOneDay(); // Isolate the domain guard; do not simulate 100 seasons in this fixture.
        Check(SeasonTurnRunner.NextGameTurnDate(s) == end && SeasonTurnRunner.NextQuickStep(s,end.AddYears(1)) == end, "No next turn");
        bool blocked = false;
        try { SeasonTurnRunner.Advance(s, end.AddDays(1)); }
        catch (InvalidOperationException) { blocked = true; }
        Check(blocked && s.Calendar.CurrentDate == end && s.League.Seasons.Count == 1, "Completed campaign cannot progress");
        Debug.Log("100-year ending smoke test passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("100-year ending: " + message);
    }
}
#endif
