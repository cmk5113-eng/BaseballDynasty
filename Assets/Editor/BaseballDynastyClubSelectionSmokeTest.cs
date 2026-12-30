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
        Check(StartingClubCatalog.SelectionOrder.Select(i => StartingClubCatalog.Get(i).Name).SequenceEqual(new[] {
            "서울 로열스", "한강 유니온즈", "인천 파이오니어즈", "부산 마리너즈", "대전 울브스",
            "창원 나이츠", "광주 선더스", "고양 스텔라스", "수원 가디언즈", "대구 피닉스" }), "exact default branding and display order");
        foreach (var identity in StartingClubCatalog.All)
        {
            var crest = ClubEmblems.Get(identity.Index);
            Check(crest != null && crest.name == identity.EmblemKey && crest.texture.width == 384 &&
                crest.texture.height == 384 && ReferenceEquals(crest, ClubEmblems.Get(identity.Index)), "crest texture and cache " + identity.Name);
        }
        Check(StartingClubCatalog.All.Select(c => ClubEmblems.Get(c.Index)).Distinct().Count() == 10,
            "ten different crest graphics");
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
            Check(ReferenceEquals(ClubEmblems.ForClub(session.League.Clubs[0], session.ClubName), ClubEmblems.Get(i)),
                "owner crest follows original identity, not runtime slot " + i);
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
        RunBrandingMigration();
        Debug.Log("Existing club selection, canonical schedules, FA ownership, stadium and save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Club Branding Migration")]
    public static void RunBrandingMigration()
    {
        var legacy = new GameSession(6);
        var oldIdentity = StartingClubCatalog.Get(6);
        legacy.ClubName = oldIdentity.LegacyName;
        legacy.ClubColor = oldIdentity.LegacyColor;
        foreach (var club in legacy.League.Clubs.Skip(1))
            club.Rival.Name = StartingClubCatalog.Get(club.OriginalIndex).LegacyName;
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "BD-branding-" + Guid.NewGuid().ToString("N"));
        try
        {
            Check(GameSaveStore.TrySaveForTest(directory, 0, legacy, out var error), "old-default save fixture " + error);
            Check(GameSaveStore.TryLoadForTest(directory, 0, false, out var updated, out error), "header verified before rebrand " + error);
            Check(updated.ClubName == "수원 가디언즈" && updated.ClubColor == oldIdentity.Color &&
                updated.League.Clubs[0].OriginalIndex == 6 && updated.League.Clubs.Count == 10,
                "old owner default rebranded, identity unchanged");
            Check(updated.League.Clubs.All(c => c.Name(updated.ClubName) == StartingClubCatalog.Get(c.OriginalIndex).Name),
                "old rival defaults rebranded by identity");
            Check(legacy.ClubName == oldIdentity.LegacyName, "original session remains unchanged");
            var custom = new GameSession(0);
            custom.ClubName = "해남 웨이브";
            custom.ClubColor = Color.magenta;
            StartingClubCatalog.RefreshDefaultBranding(custom);
            Check(custom.ClubName == "해남 웨이브" && custom.ClubColor == Color.magenta &&
                ClubEmblems.ForClub(custom.League.Clubs[0], custom.ClubName) == null, "custom name/color preserved without unrelated logo");
        }
        finally
        {
            if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true);
        }
    }
}
#endif
