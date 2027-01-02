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
        RunUnifiedProfileScouting();
        RunWatchedRecruitment();
        var youth=new ScoutTarget { Player=new PlayerData{Age=23} };
        Check(ScoutingData.MatchesAge(youth,true),"age 23 included");
        youth.Player.Age=24;
        Check(!ScoutingData.MatchesAge(youth,true)&&ScoutingData.MatchesAge(youth,false),"age 24 excluded only with youth filter");
        youth.Retirement=new RetirementRecord { Age=22 };
        Check(ScoutingData.MatchesAge(youth,true),"retired search uses displayed retirement age");
        RunForeignTargetedRefresh();
        RunRetiredPlayerSearch();
        Debug.Log("Baseball Dynasty scouting, retired search and recent games smoke test passed.");
    }
    [MenuItem("Baseball Dynasty/Tests/Unified Profile Scouting")]
    public static void RunUnifiedProfileScouting()
    {
        var s=new GameSession();
        var data=s.Scouting;
        s.Finance.CashEok=100f;
        var own=s.Roster.FirstTeam[0];
        var rival=s.League.Clubs[1].Roster.FirstTeam[0];
        Check(data.ToggleWatch(own)&&data.ToggleWatch(rival)&&
            data.Targets(s,6).Any(t=>t.Player==own&&t.Market==0)&&data.Targets(s,6).Any(t=>t.Player==rival&&t.Market==1),
            "own and rival players share the same watchlist");
        var tryout=s.Tryouts.Candidates.First(c=>c.ObservationLevel==0);
        var foreign=s.ForeignMarket.Candidates.First(c=>c.ObservationLevel<2);
        // Legacy search observation and market observation must not be purchased twice.
        data.Reports.Add(new ScoutReport{Player=tryout.Player,Date=s.Calendar.CurrentDate,Depth=1,Seed=1});
        Check(data.ObservationDepth(s,tryout.Player)==1&&data.TryoutEvaluation(tryout).ObservationLevel==1&&tryout.ObservationLevel==0,
            "legacy paid observation credited without mutating the saved candidate on read");
        int reports=data.Reports.Count;
        float cash=s.Finance.CashEok;
        Check(Math.Abs(data.Price(s,tryout.Player)-.10f)<.0001f&&data.Observe(s,tryout.Player)==null&&
            tryout.ObservationLevel==2&&data.ObservationLabel(s,tryout.Player)=="2/2"&&
            Math.Abs(s.Finance.CashEok-cash+.10f)<.001f&&data.Reports.Count==reports,"single shared tryout observation and charge");
        cash=s.Finance.CashEok;
        Check(data.Observe(s,tryout.Player)!=null&&Math.Abs(s.Finance.CashEok-cash)<.001f,"two-observation cap");
        int foreignDepth=foreign.ObservationLevel;
        Check(Math.Abs(data.Price(s,foreign.Player)-.30f)<.0001f&&data.Observe(s,foreign.Player)==null&&
            foreign.ObservationLevel==foreignDepth+1&&Math.Abs(s.Finance.CashEok-cash+.30f)<.001f&&
            data.Reports.Count==reports,"single shared foreign observation and charge");
        int quality=ScoutingData.FieldEvaluation(s);
        Check(ScoutingStars.Get(s,tryout.Player).Current==s.Tryouts.StarRating(data.TryoutEvaluation(tryout),quality).Current&&
            ScoutingStars.Get(s,foreign.Player).Current==s.ForeignMarket.StarRating(data.ForeignEvaluation(foreign),quality).Current,
            "market and profile use identical rating");
        Check(data.ToggleWatch(tryout.Player)&&data.ToggleWatch(foreign.Player),"candidate favorites");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        var loadedTryout=restored.Tryouts.Candidates.First(c=>c.Player.Name==tryout.Player.Name);
        var loadedForeign=restored.ForeignMarket.Candidates.First(c=>c.Player.Name==foreign.Player.Name);
        Check(restored.Scouting.IsWatched(restored.Roster.FirstTeam[0])&&restored.Scouting.IsWatched(loadedTryout.Player)&&
            restored.Scouting.IsWatched(loadedForeign.Player)&&restored.Scouting.ObservationDepth(restored,loadedTryout.Player)==2&&
            restored.Scouting.ObservationDepth(restored,loadedForeign.Player)==foreignDepth+1,"favorites and observation persist with shared identity");
        Check(data.ToggleWatch(own)&&!data.IsWatched(own),"own player can be unfavorited");
        Debug.Log("Unified profile scouting passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Watched Player Recruitment")]
    public static void RunWatchedRecruitment()
    {
        var s=new GameSession();
        var data=s.Scouting;
        s.Finance.CashEok=100f;
        WatchedPlayerAction ActionFor(PlayerData p)=>ScoutingData.WatchAction(s,data.Targets(s,6).FirstOrDefault(t=>t.Player==p));
        var own=s.Roster.FirstTeam[0];
        var rival=s.League.Clubs[1].Roster.FirstTeam.First(p=>p.ContractYears>0);
        Check(data.ToggleWatch(own)&&data.ToggleWatch(rival),"watch registered players");
        Check(ActionFor(own)==WatchedPlayerAction.None&&ActionFor(rival)==WatchedPlayerAction.Trade,"signed players cannot sign again");
        own.RenewalPendingSeason=s.Calendar.CurrentDate.Year;
        Check(ActionFor(own)==WatchedPlayerAction.Renewal,"own unsigned player uses renewal");
        own.RenewalPendingSeason=0;
        rival.ContractYears=0;
        Check(ActionFor(rival)==WatchedPlayerAction.None,"unsigned rival with club rights is not a free agent");

        var released=s.Roster.SecondTeam.First(p=>s.RosterManagement.CanRelease(p,s.Calendar.CurrentDate)==null);
        Check(s.RosterManagement.Release(released,s.Calendar.CurrentDate)==null,"release fixture");
        var candidate=s.Tryouts.Candidates.Single(c=>c.Player==released);
        Check(data.ToggleWatch(released)&&ActionFor(released)==WatchedPlayerAction.TryoutContract,"released player can be signed directly");
        Check(PlayerRecruitment.SignTryout(s,candidate,out var contract)==null&&contract!=null&&
            data.IsWatched(released)&&ActionFor(released)==WatchedPlayerAction.None,"signed player stays watched with no signing action");
        float cash=s.Finance.CashEok;
        Check(PlayerRecruitment.SignTryout(s,candidate,out _)!=null&&Math.Abs(s.Finance.CashEok-cash)<.001f,"no duplicate signing charge");

        var foreign=s.ForeignMarket.Candidates.First(c=>s.ForeignMarket.CanSign(c,s.Roster,out _));
        Check(data.ToggleWatch(foreign.Player)&&ActionFor(foreign.Player)==WatchedPlayerAction.ForeignContract,"foreign candidate uses foreign contract");
        Check(PlayerRecruitment.SignForeign(s,foreign,out _) == null && data.IsWatched(foreign.Player) &&
            ActionFor(foreign.Player)==WatchedPlayerAction.None,"foreign signing updates action and retains favorite");
        var expired=s.Tryouts.Candidates.First();
        Check(data.ToggleWatch(expired.Player)&&ActionFor(expired.Player)==WatchedPlayerAction.TryoutContract,"active tryout");
        s.Tryouts.Remove(expired);
        Check(ActionFor(expired.Player)==WatchedPlayerAction.None,"departed candidate cannot sign");
        s.FreeAgents.Candidates.Add(new FACandidate{Player=expired.Player,Grade="C",Asking=new FAOffer{Years=1,SalaryEok=1f}});
        Check(ActionFor(expired.Player)==WatchedPlayerAction.FANegotiation,"FA never uses immediate signing");

        var prospect=s.Draft.Prospects.First();
        Check(data.ToggleWatch(prospect.Player)&&ActionFor(prospect.Player)==WatchedPlayerAction.None,"undrafted prospect has no direct signing rights");
        var pick=new DraftPick{ClassYear=s.Draft.ClassYear,Prospect=prospect,Status=DraftPickStatus.Pending};
        s.Draft.History.Add(pick);
        Check(ActionFor(prospect.Player)==WatchedPlayerAction.DraftContract,"own drafted unsigned player uses contract negotiation");
        pick.Club=s.Trades.Clubs[0];
        Check(ActionFor(prospect.Player)==WatchedPlayerAction.None,"cannot bypass another club's draft rights");
        Debug.Log("Watched player recruitment routing passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Foreign Targeted Refresh")]
    public static void RunForeignTargetedRefresh()
    {
        var s = new GameSession();
        var market = s.ForeignMarket;
        s.Finance.CashEok = 100f;
        var watched = market.Candidates[0].Player;
        s.Scouting.ToggleWatch(watched);
        // All 16 checkbox combinations: OR within each group, AND across
        // groups; zero or both checks mean no restriction for that group.
        for (int mask = 0; mask < 16; mask++)
        {
            var selection = (ForeignSearchConditions)mask;
            int quota = mask & 3, role = mask & 12;
            float expected = .8f + (quota == 1 || quota == 2 ? .4f : 0f) +
                (role == 4 || role == 8 ? .4f : 0f);
            var previousNames = market.Candidates.Select(c => c.Player.Name).ToArray();
            float cash = s.Finance.CashEok;
            int payments = s.Finance.Budget.Payments.Count;
            Check(Math.Abs(ForeignPlayerMarket.RefreshCost(selection) - expected) < .0001f,
                "Price matches only restricted search groups: " + mask);
            Check(market.RefreshPaid(s, selection, out int found) == null &&
                found == 18 && market.Candidates.Count == 18, "A complete targeted candidate pool: " + mask);
            Check(market.Candidates.All(c => c.Player.IsForeignPlayer && c.IsAsianQuota == c.Player.IsAsianQuota &&
                (quota != 1 || c.IsAsianQuota) && (quota != 2 || !c.IsAsianQuota) &&
                (role != 4 || !c.Player.IsPitcher) && (role != 8 || c.Player.IsPitcher)),
                "Every candidate matches requested categories: " + mask);
            int asianCount = quota == 1 ? 18 : quota == 2 ? 0 : 6;
            Check(market.Candidates.Count(c => c.IsAsianQuota) == asianCount, "Quota split: " + mask);
            if (role == 0 || role == 12)
            {
                int regular = 18 - asianCount;
                Check(market.Candidates.Count(c => !c.IsAsianQuota && c.Player.IsPitcher) == regular / 2 &&
                    market.Candidates.Count(c => c.IsAsianQuota && c.Player.IsPitcher) == (asianCount * 2 + 2) / 3,
                    "Unrestricted role distribution: " + mask);
            }
            Check(market.Candidates.Select(c => c.Player.Name).Distinct().Count() == 18 &&
                !market.Candidates.Any(c => previousNames.Contains(c.Player.Name) || c.Player.Name == watched.Name),
                "Unique new names, including watched-player exclusion.");
            Check(s.Finance.Budget.Payments.Count == payments + 1 &&
                s.Finance.Budget.Payments.Last().Category == BudgetCategory.Recruitment &&
                Math.Abs(s.Finance.Budget.Payments.Last().AmountEok - expected) < .001f &&
                Math.Abs(s.Finance.CashEok - cash + expected) < .001f,
                "Search fee is debited and recorded exactly once.");
        }

        // A failed payment or invalid selection must not regenerate the roster
        // or consume the stored random generation. Compare against a saved copy.
        var clone = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var oldPool = market.Candidates.ToArray();
        int oldPayments = s.Finance.Budget.Payments.Count;
        s.Finance.CashEok = .1f;
        var target = ForeignSearchConditions.Asian | ForeignSearchConditions.Pitcher;
        Check(market.RefreshPaid(s, target, out int failedFound) != null && failedFound == 0 &&
            market.Candidates.SequenceEqual(oldPool) && s.Finance.Budget.Payments.Count == oldPayments &&
            Math.Abs(s.Finance.CashEok - .1f) < .001f, "Insufficient cash leaves candidates and budget unchanged.");
        s.Finance.CashEok = clone.Finance.CashEok;
        Check(market.RefreshPaid(s, (ForeignSearchConditions)16, out _) != null &&
            market.Candidates.SequenceEqual(oldPool) && s.Finance.Budget.Payments.Count == oldPayments,
            "Invalid option does not mutate the market.");
        Check(market.RefreshPaid(s, target, out _) == null && clone.ForeignMarket.RefreshPaid(clone, target, out _) == null &&
            market.Candidates.Select(c => c.Player.Name + ":" + c.ScoutSeed + ":" + c.AskingTotalUsd)
                .SequenceEqual(clone.ForeignMarket.Candidates.Select(c => c.Player.Name + ":" + c.ScoutSeed + ":" + c.AskingTotalUsd)),
            "Same saved generation produces the same targeted pool after failed searches.");

        // The owner's paid result is exact, but shared AI supply later regains
        // missing types without deleting the purchased candidates.
        var targeted = market.Candidates.ToArray();
        Check(targeted.All(c => c.IsAsianQuota && c.Player.IsPitcher) && market.NeedsRestock(),
            "A specialized pool is recognized by the ordinary market restock.");
        market.Restock(ForeignPlayerMarket.UnavailableNames(s));
        Check(targeted.All(c => market.Candidates.Contains(c)) && !market.NeedsRestock() &&
            market.Candidates.Count <= 40 && market.Candidates.Select(c => c.Player.Name).Distinct().Count() == market.Candidates.Count,
            "Restock restores role diversity without erasing the paid shortlist or duplicating players.");
        Check(s.Scouting.IsWatched(watched), "Market refresh does not erase watchlist entries.");
        Debug.Log("Foreign targeted search: all checkbox combinations, budget, saved generation, failure and AI restock passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Retired Player Search")]
    public static void RunRetiredPlayerSearch()
    {
        var s = new GameSession();
        var data = s.Scouting;
        var date = new DateTime(s.Calendar.CurrentDate.Year, 12, 1);
        var own = s.Roster.FirstTeam[0];
        var rivalClub = s.League.Clubs[1];
        var rival = rivalClub.Roster.SecondTeam[0];
        Check(data.ToggleWatch(own), "watchlist before retirement");
        own.Age = rival.Age = 44;
        own.ContractYears = rival.ContractYears = 0;
        Check(s.Career.TryRetireFromRoster(own, s.Roster, 0, s.League, date) &&
            s.Career.TryRetireFromRoster(rival, rivalClub.Roster, rivalClub.Id, s.League, date),
            "retire real own and rival players");
        var retired = data.Targets(s, ScoutingData.RetiredMarket).ToList();
        Check(retired.Count == 2 && retired.All(t => t.Player.Retired && t.Retirement != null),
            "retired-only tab");
        var match = data.Targets(s, 7).Single(t => t.Player == rival);
        Check(match.Market == ScoutingData.RetiredMarket &&
            ScoutingData.Matches(match, rival.Name) &&
            ScoutingData.Matches(match, rivalClub.Name(s.ClubName)) &&
            ScoutingData.Matches(match, rival.PrimaryPosition) &&
            ScoutingData.Matches(match, date.Year + "년 은퇴"),
            "search retired name, former club, position and retirement year in all players");
        Check(data.Targets(s, 7).Count(t => t.Player == own) == 1 &&
            data.Targets(s, 7).Any(t => !t.Player.Retired),
            "active and retired players coexist without duplicate references");
        Check(!ScoutingData.ActiveTargets(s).Any(t => t.Player == own || t.Player == rival) &&
            !data.Targets(s, 0).Any(t => t.Player == own) && !data.Targets(s, 1).Any(t => t.Player == rival),
            "retired players excluded from active markets");
        Check(data.Targets(s, 6).Single(t => t.Player == own).Market == ScoutingData.RetiredMarket,
            "retired favorite stays searchable");
        float cash = s.Finance.CashEok;
        Check(data.CanObserve(s, rival) != null && data.Observe(s, rival) != null &&
            data.ObservationLabel(s, rival) == "-" && Math.Abs(cash - s.Finance.CashEok) < .0001f,
            "no paid scouting on retired players");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var loaded = restored.Career.Retirements.Single(r => r.LastClubId == rivalClub.Id);
        Check(restored.Scouting.Targets(restored, 7).Single(t => t.Player == loaded.Player).Retirement == loaded &&
            restored.Scouting.Targets(restored, 6).Any(t => t.Player.Retired && t.Market == ScoutingData.RetiredMarket),
            "retired search and favorites survive save/load with shared player reference");
        Debug.Log("Retired search, inactive restrictions and save/load passed.");
    }

    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Scouting test: " + label); }
}
#endif
