using System;
using System.Collections.Generic;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyOverseasSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Overseas Scouting Smoke Test")]
    public static void Run()
    {
        var first = new ForeignPlayerMarket(12345);
        var same = new ForeignPlayerMarket(12345);
        var other = new ForeignPlayerMarket(54321);
        Check(Snapshot(first) == Snapshot(same), "Seeded markets reproduce exactly");
        Check(Snapshot(first) != Snapshot(other), "Different seeds create different players");
        Check(Snapshot(new ForeignPlayerMarket()) != Snapshot(new ForeignPlayerMarket()), "New unseeded games are different");

        var nationalities = new HashSet<string>();
        var positions = new HashSet<string>();
        for (int seed = 0; seed < 50; seed++)
        {
            var market = new ForeignPlayerMarket(seed);
            Check(market.Candidates.Count == 18 &&
                market.Candidates.Count(c => !c.IsAsianQuota && c.Player.IsPitcher) == 6 &&
                market.Candidates.Count(c => !c.IsAsianQuota && !c.Player.IsPitcher) == 6 &&
                market.Candidates.Count(c => c.IsAsianQuota && c.Player.IsPitcher) == 4 &&
                market.Candidates.Count(c => c.IsAsianQuota && !c.Player.IsPitcher) == 2, "Balanced initial market");
            Audit(market);
            nationalities.UnionWith(market.Candidates.Select(c => c.Player.Nationality));
            positions.UnionWith(market.Candidates.Select(c => c.Player.PrimaryPosition));
        }
        Check(nationalities.Count == 10 && positions.Count == 10, "Nationality and role variety");

        var oldNames = new HashSet<string>(first.Candidates.Select(c => c.Player.Name));
        first.Refresh();
        Check(first.Candidates.Count == 18 && first.Candidates.All(c => !oldNames.Contains(c.Player.Name)), "Refresh generates fresh names");
        var retained = first.Candidates[0];
        retained.ObservationLevel = 2;
        var reserved = new HashSet<string>(other.Candidates.Select(c => c.Player.Name));
        first.Restock(reserved);
        Check(first.Candidates.Contains(retained) && retained.ObservationLevel == 2 &&
            first.Candidates.Count(c => !c.IsAsianQuota) == 20 &&
            first.Candidates.Count(c => c.IsAsianQuota) == 10, "Restock preserves scouted players and quota balance");
        Check(first.Candidates.Skip(18).All(c => !reserved.Contains(c.Player.Name)), "Restock excludes reserved names");
        Audit(first);

        var s = new GameSession();
        var m = s.ForeignMarket;
        int count = m.Candidates.Count;
        Check(m.Dispatch(s, OverseasRegion.EastAsia) == null && m.Candidates.Count == count + 4 &&
            m.Candidates.Skip(count).All(c => c.IsAsianQuota && c.ObservationLevel == 1 &&
                (c.Player.Nationality == "일본" || c.Player.Nationality == "대만")) &&
            m.Dispatch(s, OverseasRegion.EastAsia) != null, "Region dispatch and monthly limit");
        Audit(m);
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(loaded.ForeignMarket.Missions.Count == 1 && Snapshot(loaded.ForeignMarket) == Snapshot(m), "Market and mission save");
        Check(m.Dispatch(s, OverseasRegion.NorthAmerica) == null &&
            loaded.ForeignMarket.Dispatch(loaded, OverseasRegion.NorthAmerica) == null &&
            Snapshot(loaded.ForeignMarket) == Snapshot(m), "Restored dispatch continues same random stream");
        m.Refresh(ForeignPlayerMarket.UnavailableNames(s));
        loaded.ForeignMarket.Refresh(ForeignPlayerMarket.UnavailableNames(loaded));
        Check(Snapshot(loaded.ForeignMarket) == Snapshot(m), "Restored refresh continues same random stream");

        var signed = m.Candidates.First(c => !c.IsAsianQuota);
        Check(PlayerRecruitment.SignForeign(s, signed, out _) == null, "Sign randomized candidate");
        m.Refresh(ForeignPlayerMarket.UnavailableNames(s));
        Check(RosterManagement.Players(s.Roster).Contains(signed.Player) &&
            m.Candidates.All(c => c.Player.Name != signed.Player.Name), "Signed players stay on roster, no duplicate market names");
        Audit(m);
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV17ForTest(s));
        Check(legacy.ForeignMarket.Missions.Count == 0 &&
            Snapshot(legacy.ForeignMarket) == Snapshot(m), "Legacy market save compatibility");
        Debug.Log("Foreign market random generation, quotas, regional scouting and save continuation passed.");
    }

    private static string Snapshot(ForeignPlayerMarket market) => string.Join("|", market.Candidates.Select(c =>
        c.Player.Name + ":" + c.Player.Nationality + ":" + c.SourceLeague + ":" + c.AskingTotalUsd + ":" +
        c.Player.Age + ":" + c.Player.PrimaryPosition + ":" + c.Player.HandednessLabel + ":" +
        c.Player.PitchSkillText + ":" + c.Player.PositionSkillText + ":" +
        string.Join(",", ScoutingStars.CoreValues(c.Player)) + ":" + c.ScoutSeed + ":" + c.ObservationLevel));

    private static void Audit(ForeignPlayerMarket market)
    {
        Check(market.Candidates.Count <= 40 &&
            market.Candidates.Select(c => c.Player.Name).Distinct().Count() == market.Candidates.Count, "Unique market names and capacity");
        foreach (var c in market.Candidates)
        {
            var p = c.Player;
            Check(p.IsForeignPlayer && p.IsAsianQuota == c.IsAsianQuota && p.Age >= 23 && p.Age <= 34 &&
                c.AskingTotalUsd > 0 && c.AskingTotalUsd <= (c.IsAsianQuota ?
                    ForeignPlayerMarket.AsianQuotaNewContractCapUsd : ForeignPlayerMarket.RegularNewContractCapUsd) &&
                ScoutingStars.CoreValues(p).All(v => v >= 35 && v <= 97), "Valid player/contract attributes");
            if (p.IsPitcher)
                Check(p.PitchSkills.Select(x => x.Split(' ')[0]).Distinct().Count() == 3, "Distinct generated pitches");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Foreign market test: " + message);
    }
}
