using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyRookieSmokeTest
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    private static float Ability(PlayerData p) => p.IsPitcher ?
        (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f :
        (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;

    private static string Signature(DraftMarket market) => string.Join("|", market.Prospects.Select(c =>
    {
        var p = c.Player;
        return string.Join(":", c.PublicRank, p.Name, p.Age, p.PrimaryPosition, p.PotentialOverall,
            p.Contact, p.Power, p.Discipline, p.Athleticism, p.Stuff, p.Control, p.Velocity, p.Stamina,
            c.ScoutSeed, c.AmateurStats, p.PitchSkillText);
    }));

    [MenuItem("Baseball Dynasty/Tests/Rookie Generation")]
    public static void Run()
    {
        var s = new GameSession();
        var repeat = new DraftMarket(s.Roster, s.Trades, s.Finance, s.Calendar.CurrentDate);
        Check(Signature(s.Draft) == Signature(repeat), "Same-year deterministic generation");
        var strengths = new System.Collections.Generic.HashSet<int>();
        var pitcherCounts = new System.Collections.Generic.HashSet<int>();
        int elite = 0, total = 0;
        for (int year = 2027; year < 2047; year++)
        {
            var market = new DraftMarket(s.Roster, s.Trades, s.Finance, new DateTime(year, 1, 1));
            var list = market.Prospects;
            Check(list.Count == DraftMarket.ProspectCount, "Class size");
            Check(list.Select(c => c.Player.Name).Distinct().Count() == list.Count, "Unique names");
            Check(list.Select(c => c.PublicRank).SequenceEqual(Enumerable.Range(1, list.Count)), "Ranks");
            Check(list.All(c => c.Player.PotentialOverall >= Ability(c.Player) &&
                c.Player.PotentialOverall <= 98 && c.Player.PotentialOverall >= 52), "Ceiling bounds");
            Check(list.All(c => c.Player.IsCollegeGraduate ? c.Player.Age >= 21 && c.Player.Age <= 23 : c.Player.Age == 19), "Age");
            Check(list.Where(c => c.Player.IsPitcher).All(c => c.Player.PitchSkills.Count >= 2 &&
                c.Player.PitchSkills.Select(x => x.Split(' ')[0]).Distinct().Count() == c.Player.PitchSkills.Count), "Unique repertoire");
            Check(list.Any(c => c.Player.PotentialOverall >= 78 && Ability(c.Player) < 65), "Raw upside");
            Check(list.Any(c => c.Player.IsCollegeGraduate && c.Player.PotentialOverall < 68), "College depth");
            int stars = list.Count(c => c.Player.PotentialOverall >= 88);
            strengths.Add(stars); pitcherCounts.Add(list.Count(c => c.Player.IsPitcher));
            elite += stars; total += list.Count;
        }
        Check(strengths.Count > 1 && pitcherCounts.Count > 1, "Annual class variation");
        Check(elite > total * .015 && elite < total * .09, "Rare elite distribution");
        Check(s.Draft.RemainingClassReport(70).Contains("잠재력 추정"), "Scouting report");
        var prospect = s.Draft.Prospects[0];
        Check(s.Draft.Observe(prospect) == null && prospect.ObservationLevel == 1, "Observation");
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(Signature(loaded.Draft) == Signature(s.Draft), "Save preserves generated players");
        Check(loaded.Draft.Prospects[0].ObservationLevel == 1, "Save preserves observation");
        Debug.Log("Rookie generation smoke test passed.");
    }
}
