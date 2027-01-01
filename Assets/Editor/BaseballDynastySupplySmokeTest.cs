using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastySupplySmokeTest
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    private static void VerifyCloserSupply()
    {
        bool ValidCloser(PlayerData p) => p.PrimaryPosition == "CP" && p.IsPitcher &&
            p.PositionSkills.Contains("CP A") && p.PitchSkills.Count >= 2;
        var roster = PlayerGenerator.Generate();
        Check(roster.FirstTeam.Count(ValidCloser) == 1 && roster.SecondTeam.Count(ValidCloser) == 1,
            "Both initial squads have a closer");
        var tryouts = new TryoutMarket();
        Check(tryouts.Candidates.Count(c => ValidCloser(c.Player)) == 1, "Initial tryout closer");
        tryouts.Refresh();
        Check(tryouts.Candidates.Count(c => ValidCloser(c.Player)) == 1, "Refreshed tryout closer");
        var emergency = tryouts.CreateEmergencyPlayer("CP", 1, new DateTime(2027, 1, 1),
            new System.Collections.Generic.HashSet<string>());
        Check(ValidCloser(emergency), "Emergency closer is a pitcher");
        var foreign = new ForeignPlayerMarket(20270101);
        int pitchers = 0, closers = 0;
        for (int batch = 0; batch < 40; batch++)
        {
            foreach (var candidate in foreign.Candidates)
            {
                if (candidate.Player.IsPitcher) pitchers++;
                if (candidate.Player.PrimaryPosition != "CP") continue;
                Check(ValidCloser(candidate.Player), "Foreign closer position and type");
                closers++;
            }
            foreign.Refresh();
        }
        Check(closers >= pitchers * .015 && closers <= pitchers * .10, "Foreign closer supply (target 5% of pitchers)");
    }

    [MenuItem("Baseball Dynasty/Tests/Player Supply")]
    public static void Run()
    {
        VerifyCloserSupply();
        var s = new GameSession();
        s.Draft.Start(DraftMarket.EventDate(2027));
        s.Draft.DelegateRemaining(70);
        Check(s.Draft.Complete, "Draft completion");
        var remaining = s.Draft.Prospects.ToList();
        var own = s.Draft.History.FirstOrDefault(p => p.IsOwn && p.Status == DraftPickStatus.Pending);
        Check(own != null, "Own pending pick");
        s.Draft.DeclineOwn(own);
        var jan = new DateTime(2028, 1, 1);
        s.Draft.Advance(jan, s.Tryouts);
        var supply = s.Tryouts.Supply;
        Check(supply.History.Count(x => x.Source == PlayerSupply.Undrafted) == Math.Min(remaining.Count, PlayerSupply.AnnualUndraftedLimit), "Undrafted intake");
        Check(s.Tryouts.Candidates.Any(c => c.Player == own.Prospect.Player && c.Source == PlayerSupply.Unsigned), "Declined pick intake");
        Check(supply.History.All(x => !s.League.Clubs.SelectMany(c => RosterManagement.Players(c.Roster)).Contains(x.Player)), "No roster duplicates");
        int before = supply.History.Count;
        s.Draft.Advance(jan, s.Tryouts);
        Check(supply.History.Count == before, "No repeated intake");
        s.Tryouts.Refresh();
        Check(supply.ActiveCount(s.Tryouts) == before, "Refresh preserves real prospects");
        var entry = supply.History.First();
        int age = entry.Player.Age;
        supply.Advance(s.Tryouts, new DateTime(2028, 12, 1));
        supply.Advance(s.Tryouts, new DateTime(2028, 12, 15));
        Check(entry.Player.Age == age + 1, "Annual aging exactly once");
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(loaded.Tryouts.Supply.History.Count == before, "Supply save");
        Check(loaded.Tryouts.Candidates.Any(c => c.Player == loaded.Tryouts.Supply.History[0].Player), "Shared player identity");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV20ForTest(new GameSession()));
        Check(legacy.Tryouts.Supply != null && legacy.Tryouts.Supply.History.Count == 0, "v20 migration");
        supply.Advance(s.Tryouts, new DateTime(2029, 12, 1));
        supply.Advance(s.Tryouts, new DateTime(2030, 12, 1));
        Check(supply.ActiveCount(s.Tryouts) == 0, "Expired unsigned prospects leave market");
        // Model a newly available real rookie and sign through the owner command.
        // An immediate release must not erase the fact that the rookie already signed.
        var fresh = new GameSession();
        var date = fresh.Calendar.CurrentDate;
        var rookie = fresh.Tryouts.Candidates.First(x => !x.Player.IsForeignPlayer);
        rookie.Source = PlayerSupply.Undrafted;
        var signedEntry = new SupplyEntry { Player = rookie.Player, ClassYear = date.Year,
            Entered = date, Source = rookie.Source, Outcome = "미계약" };
        fresh.Tryouts.Supply.History.Add(signedEntry);
        Check(PlayerRecruitment.SignTryout(fresh, rookie, out _) == null &&
            signedEntry.Exited == date && signedEntry.Outcome == "구단 계약", "Immediate supply signing history");
        Check(fresh.RosterManagement.Release(rookie.Player, date) == null, "Release signed rookie");
        fresh.Tryouts.Supply.Advance(fresh.Tryouts, date.AddMonths(1));
        Check(signedEntry.Exited == date && signedEntry.Outcome == "구단 계약", "Signing history survives same-turn release");
        Debug.Log("Player supply smoke test passed.");
    }
}
