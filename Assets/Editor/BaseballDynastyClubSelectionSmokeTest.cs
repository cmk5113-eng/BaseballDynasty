#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyClubSelectionSmokeTest
{
    private static void Check(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("Club selection: " + detail);
    }
    private static string PlayerKey(PlayerData p) => p.Name + "/" + p.Age + "/" + p.PrimaryPosition + "/" +
        p.JerseyNumber + "/" + p.SalaryEok + "/" + p.ContractYears + "/" + p.ServiceSeasons + "/" + p.PotentialOverall;
    private static string FAKey(GameSession session, FACandidate entry) =>
        session.FreeAgents.OriginName(entry, session.ClubName) + "/" + entry.Player.Name + "/" + entry.Grade + "/" +
        entry.PreviousSalaryEok + "/" + entry.PreviousContractEnd;
    private static string MatchKey(BallGame g) => g.Date.ToString("yyyyMMdd") + "/" + g.Away.OriginalIndex + "/" + g.Home.OriginalIndex;

    [MenuItem("Baseball Dynasty/Tests/Existing Club Selection")]
    public static void Run()
    {
        var baseline = DifficultyRules.CreateNewSession(DifficultyRules.Normal);
        var expectedNames = baseline.League.Clubs.Select(c => c.Name(baseline.ClubName)).OrderBy(x => x).ToArray();
        var expectedFA = baseline.FreeAgents.Candidates.Select(c => FAKey(baseline, c)).OrderBy(x => x).ToArray();
        var expectedGames = baseline.League.Current.Schedule.Select(MatchKey).ToArray();
        var expectedFarm = baseline.League.Futures.Current.Schedule.Select(MatchKey).ToArray();
        Check(StartingClubCatalog.All.Count == 10, "ten selectable clubs");
        GameSession selected = null;
        for (int i = 0; i < StartingClubCatalog.All.Count; i++)
        {
            var session = DifficultyRules.CreateNewSession(DifficultyRules.Normal, i);
            var identity = StartingClubCatalog.Get(i);
            Check(session.ClubName == identity.Name && session.HomeCity == identity.City && session.ClubColor == identity.Color, "selected identity " + i);
            Check(session.League.Clubs.Count == 10 && session.Trades.Clubs.Count == 9 &&
                session.League.Clubs[0].Rival == null && session.League.Clubs[0].OriginalIndex == i &&
                ReferenceEquals(session.Roster, session.League.Clubs[0].Roster), "human slot/roster " + i);
            Check(session.League.Clubs.Select(c => c.Name(session.ClubName)).OrderBy(x => x).SequenceEqual(expectedNames), "no duplicate/missing team " + i);
            Check(session.League.Clubs.Select(c => c.Roster).Distinct().Count() == 10 &&
                session.League.Clubs.SelectMany(c => RosterManagement.Players(c.Roster)).GroupBy(p => p).All(g => g.Count() == 1), "unique rosters and players " + i);
            foreach (var club in session.League.Clubs)
            {
                var expected = baseline.League.Clubs[club.OriginalIndex];
                Check(RosterManagement.Players(club.Roster).Select(PlayerKey).SequenceEqual(RosterManagement.Players(expected.Roster).Select(PlayerKey)),
                    "unchanged original roster/contract " + club.OriginalIndex);
                Check(FuturesLeague.Division(club) == FuturesLeague.Division(expected), "permanent farm division " + club.OriginalIndex);
                var b = session.Business.Clubs[club.Id];
                var expectedBusiness = baseline.Business.Clubs[club.OriginalIndex];
                Check(b.ClubId == club.Id && b.Capacity == expectedBusiness.Capacity && b.FanCount == expectedBusiness.FanCount &&
                    b.Popularity == expectedBusiness.Popularity && b.Loyalty == expectedBusiness.Loyalty &&
                    b.TicketPriceWon == expectedBusiness.TicketPriceWon, "business profile " + club.OriginalIndex);
                if (club.Id != 0) Check(ReferenceEquals(club.Rival, session.Trades.Clubs[club.Id - 1]), "rival reference");
            }
            Check(session.FreeAgents.Candidates.Select(c => FAKey(session, c)).OrderBy(x => x).SequenceEqual(expectedFA), "same initial FA origin and contracts " + i);
            Check(session.Draft.Order.Count == 10 && session.Draft.Order.Count(c => c == null) == 1 &&
                session.Draft.Order.Where(c => c != null).All(c => session.Trades.Clubs.Contains(c)), "draft ownership " + i);
            Check(session.League.Current.Schedule.Select(MatchKey).SequenceEqual(expectedGames), "canonical regular schedule " + i);
            Check(session.League.Futures.Current.Schedule.Select(MatchKey).SequenceEqual(expectedFarm), "canonical farm schedule " + i);
            Check(session.Facilities.BaseStadiumSeats == identity.StadiumSeats &&
                session.Facilities.StadiumCapacityAt(session.Calendar.CurrentDate) == session.Business.Own.Capacity, "initial stadium " + i);
            Check(session.Finance.CashEok == DifficultyRules.OpeningCash(DifficultyRules.Normal), "difficulty opening finance");
            if (i == 1) selected = session;
        }

        // Busan is a southern team with a non-default stadium size. Advance
        // through an event and round-trip to ensure neither reverts to club 0.
        SeasonTurnRunner.Advance(selected);
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(selected));
        Check(restored.ClubName == StartingClubCatalog.Get(1).Name && restored.League.Clubs[0].OriginalIndex == 1 &&
            FuturesLeague.Division(restored.League.Clubs[0]) == 1 && restored.Facilities.BaseStadiumSeats == 25000 &&
            restored.Business.Own.Capacity == restored.Facilities.StadiumCapacityAt(restored.Calendar.CurrentDate),
            "selected club save/advance round trip");
        Check(restored.League.Current.Schedule.Select(MatchKey).SequenceEqual(expectedGames), "restored original schedule");

        // v25 and all earlier versions contained only the original slot map.
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV25ForTest(baseline), 25);
        Check(old.League.Clubs.All(c => c.OriginalIndex == c.Id) && old.Facilities.BaseStadiumSeats == 24000 &&
            old.ClubName == baseline.ClubName, "v25 migration");
        var hard = DifficultyRules.CreateNewSession(DifficultyRules.Hard, 4);
        Check(hard.ClubName == StartingClubCatalog.Get(4).Name && hard.Finance.CashEok == DifficultyRules.OpeningCash(DifficultyRules.Hard),
            "existing team respects difficulty");
        Debug.Log("Existing club selection, canonical schedules, FA ownership, stadium and save migration passed.");
    }
}
#endif
