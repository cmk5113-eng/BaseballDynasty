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

        VerifyQualifiedLineup();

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
        var timing = new ProgressTiming();
        timing.Add(first.Timing);
        timing.Add(played.Timing);
        Check(timing.PreparationMs == first.Timing.PreparationMs + played.Timing.PreparationMs &&
            timing.LeagueMs == first.Timing.LeagueMs + played.Timing.LeagueMs &&
            timing.ManagementMs == first.Timing.ManagementMs + played.Timing.ManagementMs &&
            timing.NewsMs == first.Timing.NewsMs + played.Timing.NewsMs &&
            !string.IsNullOrEmpty(timing.Describe(0)), "Progress timings aggregate without changing game state");
        int total = s.League.Current.GamesPlayed;
        var actual = new MatchReplay(game); actual.Next(); actual.Finish();
        Check(s.League.Current.GamesPlayed == total && actual.Score(false) == game.AwayRuns && actual.Score(true) == game.HomeRuns, "replay never changes league results");
        Check(s.Injuries.Cursor == target && s.Business.Cursor == target && s.Facilities.CurrentDate == target, "game progress remains saveable");
        // Compare the decompressed representation, not gzip metadata. The new
        // direct box-score writer must be byte-for-byte compatible with reflection.
        var optimized = GameSaveStore.Encode(s);
        Check(Uncompressed(optimized).SequenceEqual(Uncompressed(GameSaveStore.EncodeReflectionForTest(s))),
            "Direct save writer preserves every serialized field and object reference");
        var restored = GameSaveStore.Decode(optimized);
        var restoredGame = restored.League.Current.OwnGames.Single(x => x.Date == game.Date);
        Check(restored.Calendar.CurrentDate == target && restoredGame.Played && restoredGame.AwayRuns == game.AwayRuns &&
            restoredGame.HomeRuns == game.HomeRuns && restoredGame.AwayInnings.SequenceEqual(game.AwayInnings),
            "progress save round trip preserves the computed score");
        VerifyNormalProgressCheckpoint(s, restored, target);
        Debug.Log("Calendar boundaries, recorded game replay and normal autosave checkpoint checks passed.");
    }

    private static void VerifyQualifiedLineup()
    {
        var session = new GameSession();
        var club = session.League.Clubs[0];
        var roster = club.Roster;
        roster.FirstTeam.RemoveAll(p => !p.IsPitcher);
        roster.SecondTeam.RemoveAll(p => !p.IsPitcher);
        PlayerData Hitter(string position, int ability)
        {
            var p = new PlayerData { Name = "Lineup test " + position, Type = PlayerType.Batter,
                PrimaryPosition = position, Age = 27, ContractYears = 2, Contact = ability,
                Power = ability, Discipline = ability, Athleticism = ability, ThrowHand = "우", BatSide = "우" };
            if (position != "DH") p.PositionSkills.Add(position + " A");
            return p;
        }
        var catcher = Hitter("C", 30);
        var shortstop = Hitter("SS", 35);
        var second = Hitter("2B", 100);
        second.PositionSkills.Add("SS S");
        var dh = Hitter("DH", 98);
        roster.FirstTeam.AddRange(new[] { catcher, shortstop, second, Hitter("CF", 90),
            Hitter("3B", 90), Hitter("RF", 95), Hitter("LF", 95), Hitter("1B", 99), dh });
        var date = session.Calendar.CurrentDate;
        var lineup = session.League.PreviewLineup(club, date);
        Check(lineup.Batters.Count == 9 && lineup.Batters.Select(b => b.Player).Distinct().Count() == 9 &&
            lineup.Batters.All(b => FieldingAptitude.CanCover(b.Player,b.Position)),
            "Select nine unique qualified starters even when much stronger hitters are available at the wrong position");
        Check(lineup.At("C")?.Player == catcher && lineup.At("SS")?.Player == shortstop &&
            lineup.At("2B")?.Player == second, "Avoid greedy assignment of the only qualified second baseman to shortstop");

        // Eight defenders without a DH: do not invent a hitter or leave a
        // defensive position empty just to fill the DH slot.
        roster.FirstTeam.Remove(dh);
        lineup = session.League.PreviewLineup(club, date);
        Check(lineup.Batters.Count == 8 && lineup.At("DH") == null, "Eight eligible batters leave DH vacant");
        roster.FirstTeam.Add(dh);

        // Only farm catcher is a necessary reinforcement; an unrelated star
        // from 2군 must not become an extra bench player or displace a healthy starter.
        roster.FirstTeam.Remove(catcher);
        roster.SecondTeam.Add(catcher);
        var farmStar = Hitter("1B", 100);
        roster.SecondTeam.Add(farmStar);
        lineup = session.League.PreviewLineup(club, date);
        Check(lineup.Batters.Count == 9 && lineup.At("C")?.Player == catcher &&
            lineup.Batters.All(b => FieldingAptitude.CanCover(b.Player,b.Position)) &&
            !lineup.Batters.Any(b => b.Player == farmStar) && !lineup.Bench.Contains(farmStar),
            "Necessary farm reinforcement preserves first-team preference and does not open the entire farm bench");
        Check(roster.SecondTeam.Contains(catcher) && !roster.FirstTeam.Contains(catcher),
            "Read-only projection does not mutate roster registration");
    }

    private static byte[] Uncompressed(byte[] payload)
    {
        using var input = new System.IO.MemoryStream(payload);
        using var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new System.IO.MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static void VerifyNormalProgressCheckpoint(GameSession session, GameSession other, DateTime date)
    {
        var checkpoint = new NormalProgressSaveBatch();
        Check(checkpoint.Queue(session, date, false), "first normal turn without saved baseline is checkpointed");
        checkpoint.Acknowledge(session, date);
        Check(!checkpoint.Pending(session), "successful auto-slot checkpoint clears pending");
        for (int day = 1; day < NormalProgressSaveBatch.IntervalDays; day++)
        {
            Check(!checkpoint.Queue(session, date.AddDays(day), false) && checkpoint.Pending(session),
                "normal game days batched without full autosave: " + day);
        }
        Check(checkpoint.Queue(session, date.AddDays(7), false), "seventh day triggers checkpoint");
        Check(checkpoint.Queue(session, date.AddDays(8), false) && checkpoint.Pending(session), "failed checkpoint remains due");
        checkpoint.Acknowledge(session, date.AddDays(8));
        Check(checkpoint.Queue(session, date.AddDays(9), true), "important event forces immediate checkpoint");
        checkpoint.Acknowledge(session, date.AddDays(9));
        Check(!checkpoint.Queue(session, date.AddDays(10), false), "successful checkpoint resets interval");
        checkpoint.Acknowledge(session, date.AddDays(10)); // manual auto-slot or quick-completion save
        Check(!checkpoint.Pending(session) && !checkpoint.Queue(session, date.AddDays(11), false),
            "external autosave acknowledges pending normal progress");
        Check(checkpoint.Queue(other, date, false) && !checkpoint.Pending(session) && checkpoint.Pending(other),
            "loading another session never reuses prior checkpoint");
        checkpoint.Reset();
        Check(!checkpoint.Pending(other) && !checkpoint.Pending(session), "discard or failure reset clears pending");
    }
}
#endif
