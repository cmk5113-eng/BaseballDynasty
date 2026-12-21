#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyProgressSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Progress: " + message);
    }

    [MenuItem("Baseball Dynasty/Tests/Match and Calendar Progress")]
    public static void Run()
    {
        var calendar = new SeasonCalendar(2027);
        var jan5 = new DateTime(2027, 1, 5);
        Check(calendar.GetTurnThrough(jan5).Phase == SeasonPhase.GameTurn, "arbitrary date is not a monthly event");
        Check(calendar.AdvanceThrough(jan5).Date == jan5 && calendar.CurrentDate == jan5, "exact date");
        Check(calendar.AdvanceThrough(new DateTime(2027, 10, 1)).Date == new DateTime(2027, 2, 1), "do not skip calendar milestones");
        bool rejected = false;
        try { calendar.GetTurnThrough(calendar.CurrentDate); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "non-future date rejected");
        while (calendar.CurrentDate < DraftMarket.EventDate(2027))
            calendar.AdvanceThrough(new DateTime(2027, 12, 1));
        Check(calendar.CurrentDate == DraftMarket.EventDate(2027), "draft day is a mandatory boundary");

        // Standalone recorded score, specifically test no spoiler, 3/6/9/11,
        // skipped home half, final exact result and no game mutation.
        var g = new BallGame { Played = true, AwayRuns = 5, HomeRuns = 6 };
        g.AwayInnings.AddRange(new[] { 1, 0, 0, 2, 0, 0, 0, 0, 2, 0, 0 });
        g.HomeInnings.AddRange(new[] { 0, 0, 2, 0, 0, 1, 0, 0, 2, 0, 1 });
        var replay = new MatchReplay(g);
        Check(replay.ShownInnings == 3 && !replay.Finished && replay.Score(false) == 1 && replay.Score(true) == 2, "opening three innings");
        Check(replay.Cell(false, 4) == "·" && replay.Cell(true, 11) == "·", "hide future innings");
        replay.Next();
        Check(replay.ShownInnings == 6 && replay.Score(false) == 3 && replay.Score(true) == 3, "six innings");
        replay.Next();
        Check(replay.ShownInnings == 9 && !replay.Finished && replay.Score(false) == 5 && replay.Score(true) == 5, "extend tied game");
        replay.Next();
        Check(replay.ShownInnings == 11 && replay.Finished && replay.Score(false) == 5 && replay.Score(true) == 6, "extra innings");
        replay.Next(); Check(replay.ShownInnings == 11 && g.AwayInnings.Count == 11 && g.HomeInnings.Count == 11, "idempotent completion");
        var skip = new MatchReplay(g); skip.Finish();
        Check(skip.Finished && skip.Score(true) == 6 && skip.Cell(true, 11) == "1", "skip reveal only");
        var homeWin = new BallGame { Played = true, AwayRuns = 0, HomeRuns = 1 };
        homeWin.AwayInnings.AddRange(Enumerable.Repeat(0, 9)); homeWin.HomeInnings.AddRange(new[] { 1, 0, 0, 0, 0, 0, 0, 0, -1 });
        var early = new MatchReplay(homeWin); early.Finish();
        Check(early.Cell(true, 9) == "–" && early.Score(true) == 1, "unplayed home half");
        var forfeit = new MatchReplay(new BallGame { Played = true, Forfeit = true, AwayRuns = 9, HomeRuns = 0 });
        Check(forfeit.Finished && forfeit.TotalInnings == 0 && forfeit.Score(false) == 9, "forfeit no fictional innings");

        // Run the actual calendar and league together through opening and one
        // normal game. Date-boundary and finance/medical/business cursors
        // must stay aligned; rendering the replay must not replay the match.
        var s = new GameSession();
        var t = s.Calendar.CurrentDate.AddDays(3);
        var first = SeasonTurnRunner.Advance(s, t);
        Check(first.Milestone.Date == t && first.LeagueReport.OwnGames == 0, "short first calendar step");
        Check(s.Injuries.Cursor == t && s.Business.Cursor == t && s.Facilities.CurrentDate == t, "save cursors");
        var opening = new DateTime(t.Year, 3, 25);
        while (s.Calendar.CurrentDate < opening)
            SeasonTurnRunner.Advance(s, SeasonTurnRunner.NextQuickStep(s, opening));
        Check(s.Calendar.CurrentDate == opening && s.League.Current.GamesPlayed == 0, "opening date excludes that day's games");
        var game = s.League.Current.OwnGames.Where(x => !x.Played).OrderBy(x => x.Date).First();
        var target = SeasonTurnRunner.NextGameTurnDate(s);
        Check(target == game.Date.AddDays(1), "normal goes through next own game");
        Check(SeasonTurnRunner.NextQuickStep(s, target) == target, "same normal and quick boundary");
        var played = SeasonTurnRunner.Advance(s, target);
        Check(played.LeagueReport.OwnGames == 1 && game.Played && s.Calendar.CurrentDate == target, "one own game recorded");
        int total = s.League.Current.GamesPlayed;
        var actual = new MatchReplay(game); actual.Next(); actual.Finish();
        Check(s.League.Current.GamesPlayed == total && actual.Score(false) == game.AwayRuns && actual.Score(true) == game.HomeRuns, "replay never changes league results");
        Check(s.Injuries.Cursor == target && s.Business.Cursor == target && s.Facilities.CurrentDate == target, "game progress remains saveable");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var restoredGame = restored.League.Current.OwnGames.Single(x => x.Date == game.Date);
        Check(restored.Calendar.CurrentDate == target && restoredGame.Played && restoredGame.AwayRuns == game.AwayRuns &&
            restoredGame.HomeRuns == game.HomeRuns && restoredGame.AwayInnings.SequenceEqual(game.AwayInnings),
            "progress save round trip preserves the computed score");
        Debug.Log("Calendar boundaries and recorded game replay checks passed.");
    }
}
#endif
