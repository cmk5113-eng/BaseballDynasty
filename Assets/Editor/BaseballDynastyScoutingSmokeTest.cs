#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyScoutingSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Scouting Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        s.Board.Ensure(s, s.Calendar.CurrentDate);
        var p = s.League.Clubs[1].Roster.FirstTeam[0];
        var data = s.Scouting; var date = s.Calendar.CurrentDate;
        Check(data.Targets(s, 1).Any(t => t.Player == p), "rival target");
        Check(data.Targets(s, 2).Any(), "draft targets");
        Check(data.ToggleWatch(p) && data.IsWatched(p), "watch");
        float cash = s.Finance.CashEok, cost = data.Price(s, p);
        var basic = ScoutingStars.Get(s, p);
        var again = ScoutingStars.Get(s, p);
        Check(basic.Current == again.Current && basic.Potential == again.Potential, "stable initial estimate");
        Check(ScoutingStars.Error(70, 3) < ScoutingStars.Error(70, 0), "observation reduces uncertainty");
        int[] floors = { 1, 48, 53, 58, 63, 68, 73, 78, 83, 88 };
        string[] grades = { "E+", "D", "D+", "C", "C+", "B", "B+", "A", "A+", "S" };
        for (int tier = 1; tier <= 10; tier++)
        {
            Check(ScoutingStars.Tier(floors[tier - 1]) == tier &&
                ScoutingStars.GradeLabel(tier) == grades[tier - 1] &&
                ScoutingStars.ReadTier(grades[tier - 1]) == tier, "grade-aligned half-star tier " + tier);
            if (tier > 1) Check(ScoutingStars.Tier(floors[tier - 1] - 1) == tier - 1, "boundary below tier " + tier);
        }
        Check(ScoutingStars.Tier(100) == 10 && ScoutingStars.Tier(0) == 1, "extreme scores");
        Check(ScoutingStars.ReadTier("3.0") == 3 && ScoutingStars.ReadTier("3.5") == 5 &&
            ScoutingStars.ReadTier("4.0") == 7 && ScoutingStars.ReadTier("5.0") == 10 &&
            ScoutingStars.ReadTier("E") == 1, "legacy numeric midpoint conversion");
        var ratings = s.League.Clubs.SelectMany(c => c.Roster.FirstTeam.Concat(c.Roster.SecondTeam))
            .Select(player => ScoutingStars.Get(s, player).Current).ToList();
        Check(ratings.Count(r => r < 6) * 3 >= ratings.Count, "ordinary players are not all three stars or higher");
        Check(ratings.Distinct().Count() >= 4, "initial league uses varied rating tiers");
        Check(data.Observe(s, p) == null, "first observation");
        var report = data.Latest(p);
        var rating = ScoutingStars.Get(s, p);
        Check(report.Depth == 1 && rating.Current >= 1 && rating.Potential >= rating.Current && rating.Potential <= 10 &&
            ScoutingStars.ReadTier(report.Current) == rating.Current && ScoutingStars.ReadTier(report.Potential) == rating.Potential, "estimated half-star ratings");
        Check(Math.Abs(s.Finance.CashEok - cash + cost) < .001f, "cash charged");
        Check(s.Finance.Budget.Payments.Last().Category == BudgetCategory.Recruitment, "budget charged");
        Check(data.Observe(s, p) != null && data.Reports.Count == 1, "cooldown");
        Check(data.Used(date) == 1, "monthly usage");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var loaded = restored.League.Clubs[1].Roster.FirstTeam[0];
        Check(restored.Scouting.IsWatched(loaded) && restored.Scouting.Latest(loaded).Current == report.Current, "shared reference and report");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV8ForTest(s), 8);
        Check(old.Scouting.Reports.Count == 0 && old.Scouting.Watchlist.Count == 0, "v8 migration");
        Check(ScoutingData.Performance(s.League.Current, p).Contains("없음"), "no fabricated stats");
        var restoredReport = restored.Scouting.Latest(loaded);
        restoredReport.Current = "C"; restoredReport.Potential = "A";
        var legacy = ScoutingStars.Get(restored, loaded);
        Check(legacy.Current == 4 && legacy.Potential == 8, "legacy report grade conversion");
        Check(RecentPlayerGames.Find(s.League, p, date).Count == 0, "no fabricated appearances");
        var game = s.League.Current.Schedule.First(g => g.Involves(1));
        game.Played = true;
        game.HomeRuns = 2; game.AwayRuns = 3;
        bool home = game.Home.Id == 1;
        var lines = home ? game.HomePitchers : game.AwayPitchers;
        lines.Add(new PitchingLine { Player = p, Outs = 3, K = 2, ER = 0 });
        lines.Add(new PitchingLine { Player = p, Outs = 2, K = 1, ER = 1 });
        var recent = RecentPlayerGames.Find(s.League, p, game.Date, 1);
        Check(recent.Count == 1 && recent[0].Club.Id == 1 && recent[0].Pitching.Outs == 5 && recent[0].Pitching.K == 3 &&
            recent[0].Pitching.ER == 1, "appearance aggregates actual game lines");
        Check(RecentPlayerGames.Find(s.League, p, game.Date, 2).Count == 0, "futures scope");
        Check(RecentPlayerGames.Find(s.League, p, game.Date.AddDays(-1), 1).Count == 0, "exclude future dates");
        Debug.Log("Baseball Dynasty scouting and recent games smoke test passed.");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Scouting test: " + label); }
}
#endif
