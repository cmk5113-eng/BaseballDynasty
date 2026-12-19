#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyAnalyticsSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Analytics test: " + message);
    }
    private static bool Near(float a, float b) => Math.Abs(a - b) < .0001f;

    [MenuItem("Baseball Dynasty/Tests/Advanced Analytics")]
    public static void Run()
    {
        var b = new BattingLine { PA = 115, AB = 100, H = 30, Doubles = 6, Triples = 1, HR = 3, K = 20, BB = 12, HBP = 1, SF = 2 };
        Check(Near(LeagueAnalytics.Iso(b), .17f), "ISO");
        Check(Near(LeagueAnalytics.Babip(b), 27f / 79f), "BABIP");
        Check(Near(LeagueAnalytics.PerNine(10, 30), 9f), "K/9");
        Check(LeagueAnalytics.Babip(new BattingLine()) == 0f, "empty denominator");
        var neutral = PlateAppearanceModel.ContactHits(.184f, .082f, .008f, .027f, 68, 68, 13, 68, 0, false, .044f, .005f);
        Check(Near(neutral.Single + neutral.Double + neutral.Triple, .699f * .298f), "conditional contact baseline");
        var strong = PlateAppearanceModel.ContactHits(.075f, .035f, .008f, .007f, 99, 30, -18, 99, .012f, true, .085f, .012f);
        Check(strong.Single >= 0 && strong.Double >= 0 && strong.Triple >= 0 &&
            strong.Single + strong.Double + strong.Triple <= .875f, "probability bound");
        Check(PlateAppearanceModel.ExtraBaseChance(.42f, 90, 2) > PlateAppearanceModel.ExtraBaseChance(.42f, 50, 0) &&
            PlateAppearanceModel.DoublePlayChance(90, 90, 13) < PlateAppearanceModel.DoublePlayChance(50, 50, 13), "runner speed");
        var session = new GameSession();
        var season = session.League.Current;
        var empty = new LeagueAnalytics(season);
        Check(empty.Fip(new PitchingLine()) == 0f && empty.WrcPlus(new BattingLine()) == 0, "empty season");
        var simulate = typeof(LeagueSimulation).GetMethod("Simulate", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var game in season.Schedule.Where(g => g.Involves(0)).Take(12))
        {
            simulate.Invoke(session.League, new object[] { game, 11 });
            season.ApplyResult(game);
            Check(!game.Forfeit, "initial roster playable");
            void Side(System.Collections.Generic.List<BattingLine> bats, System.Collections.Generic.List<PitchingLine> opponents, int runs)
            {
                Check(bats.Sum(x => x.R) == runs && opponents.Sum(x => x.R) == runs, "run conservation");
                Check(bats.Sum(x => x.H) == opponents.Sum(x => x.H) && bats.Sum(x => x.HR) == opponents.Sum(x => x.HR)
                    && bats.Sum(x => x.K) == opponents.Sum(x => x.K) && bats.Sum(x => x.BB) == opponents.Sum(x => x.BB)
                    && bats.Sum(x => x.HBP) == opponents.Sum(x => x.HBP), "opposing totals");
                Check(bats.All(x => x.PA == x.AB + x.BB + x.HBP + x.SF + x.SH && x.Singles >= 0), "plate appearances");
            }
            Side(game.AwayBatters, game.HomePitchers, game.AwayRuns);
            Side(game.HomeBatters, game.AwayPitchers, game.HomeRuns);
        }
        var analytics = new LeagueAnalytics(season);
        var total = new PitchingLine();
        foreach (var record in season.Players.Values) total.Add(record.Pitching);
        Check(total.Outs > 0 && Near(analytics.Fip(total), total.ERA), "league FIP calibration");
        var aggregate = new BattingLine();
        foreach (var record in season.Players.Values) aggregate.Add(record.Batting);
        Check(analytics.WrcPlus(aggregate) == 100, "league wRC+ baseline");
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        var restored = new LeagueAnalytics(loaded.League.Current);
        Check(Near(restored.FipConstant, analytics.FipConstant) && Near(restored.LeagueWoba, analytics.LeagueWoba), "derived statistics after load");
        Debug.Log("Advanced analytics, contact probabilities, runner speed, box scores and save round trip passed.");
    }
}
#endif
