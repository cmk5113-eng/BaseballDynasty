#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyManagementIntegrationTest
{
    [MenuItem("Baseball Dynasty/Tests/Management Lifecycle")]
    public static void Run()
    {
        var s = DifficultyRules.CreateNewSession(DifficultyRules.Normal);
        var date = s.Calendar.CurrentDate;
        s.Newsroom.Synchronize(s, date);
        s.Board.Ensure(s, date);
        float opening = s.Finance.CashEok;
        float marketing = s.Business.MonthlyMarketingBudget;
        Check(!s.Finance.TrySpend(float.NaN) && !s.Finance.TrySpend(float.PositiveInfinity) &&
            !s.Finance.TrySpend(-1f) && Near(s.Finance.CashEok, opening), "Invalid spending must not change cash");
        Check(!s.Business.SetMarketingBudget(float.NaN) && Near(s.Business.MonthlyMarketingBudget, marketing), "Invalid marketing amount");
        Check(s.Business.SetTicketPrice(15000) && s.Business.SetMarketingBudget(2.5f), "Business changes");
        var gm = s.Staff.GetByRole(StaffRole.GeneralManager);
        Check(gm != null && s.Staff.Reward(gm, s.Finance, date) == null, "Staff reward");
        Check(s.Staff.Reward(gm, s.Finance, date) != null, "Duplicate staff reward");
        var offer = s.Business.GetOffers(SponsorSlot.Regional, date).First();
        Check(s.Business.TrySign(offer, date, out _), "Sign local sponsor");
        Check(!s.Business.TrySign(offer, date, out _), "Reject duplicate sponsor");
        Check(s.Business.SignMedia(true, date) == null, "Media agreement");
        var campaign = s.Business.Campaigns[0];
        Check(s.Business.TryLaunchCampaign(campaign, date, out _), "Marketing campaign");
        Check(s.Facilities.TryStart(FacilityKind.Stadium, date, out var project, out _), "Stadium upgrade");
        Check(!s.Facilities.TryStart(FacilityKind.Stadium, date, out _, out _), "Reject duplicate facility project");

        // One real release, scout observation and re-signing through the same commands the UI uses.
        var player = s.Roster.SecondTeam.First(p => s.RosterManagement.CanRelease(p, date) == null);
        Check(s.RosterManagement.Release(player, date) == null &&
            !s.RosterManagement.Owns(player), "Release player");
        var candidate = s.Tryouts.Candidates.Single(x => ReferenceEquals(x.Player, player));
        Check(s.Scouting.Observe(s, player) == null && s.Scouting.ToggleWatch(player), "Observe and watch candidate");
        Check(PlayerRecruitment.SignTryout(s, candidate, out var domestic) == null &&
            domestic != null && s.RosterManagement.Owns(player) && !s.Tryouts.Candidates.Contains(candidate), "Re-sign domestic player");
        float cash = s.Finance.CashEok;
        Check(PlayerRecruitment.SignTryout(s, candidate, out _) != null && Near(cash, s.Finance.CashEok), "Reject stale tryout candidate");
        var foreign = s.ForeignMarket.Candidates.First(x => s.ForeignMarket.CanSign(x, s.Roster, out _));
        Check(PlayerRecruitment.SignForeign(s, foreign, out var international) == null &&
            international != null && s.RosterManagement.Owns(foreign.Player) && !s.ForeignMarket.Candidates.Contains(foreign), "Sign foreign player");
        cash = s.Finance.CashEok;
        Check(PlayerRecruitment.SignForeign(s, foreign, out _) != null && Near(cash, s.Finance.CashEok), "Reject stale foreign candidate");
        Check(player.SalaryEffectiveSeason == date.Year && player.PriorSeasonSalaryEok == 0f &&
            player.FAAnnualOptionEok == 0f && foreign.Player.SalaryEffectiveSeason == date.Year, "Contract state");
        Check(s.Finance.Budget.Payments.Any(p => p.Category == BudgetCategory.Recruitment) &&
            s.Finance.Budget.Payments.Any(p => p.Category == BudgetCategory.FrontOffice), "Direct budget entries");

        // Real recruitment commands create exactly one ceremony per successful signing, never on a rejected retry.
        var ceremonies = s.Newsroom.Articles.Where(JoiningCeremony.IsCeremony).ToList();
        Check(ceremonies.Count == 2, "Exactly two joining ceremonies");
        var domesticCeremony = ceremonies.Single(a => a.Player == player);
        var foreignCeremony = ceremonies.Single(a => a.Player == foreign.Player);
        Check(domesticCeremony.Headline.Contains("#" + player.JerseyNumber + " " + player.Name) &&
            domesticCeremony.Body.Contains("트라이아웃") && domesticCeremony.Body.Contains(JoiningCeremony.Money(domestic.SalaryEok)),
            "Domestic ceremony snapshot");
        Check(foreignCeremony.Body.Contains(international.TotalUsd.ToString("N0") + "달러") &&
            foreignCeremony.Body.Contains(JoiningCeremony.Money(international.SigningBonusEok)), "Foreign ceremony terms");
        var rival = RosterManagement.Players(s.Trades.Clubs[0].Roster).First();
        Check(JoiningCeremony.Record(s, rival, date, "invalid", "", "") == null, "Rival ceremony rejected");
        Check(ReferenceEquals(JoiningCeremony.Record(s, player, date, "duplicate", "", ""), domesticCeremony) &&
            s.Newsroom.Articles.Count(JoiningCeremony.IsCeremony) == 2, "Ceremony deduplication");

        // Load while the facility is under construction and the campaign is active.
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var restoredPlayer = RosterManagement.Players(loaded.Roster).Single(p => p.Name == player.Name && p.JerseyNumber == player.JerseyNumber);
        var restoredCeremony = JoiningCeremony.Find(loaded, restoredPlayer, date);
        Check(restoredCeremony != null && restoredCeremony.Headline == domesticCeremony.Headline &&
            restoredCeremony.Body == domesticCeremony.Body && ReferenceEquals(restoredCeremony.Player, restoredPlayer),
            "Ceremony snapshot and shared player reference survive save/load");
        Check(ReferenceEquals(loaded.Scouting.Watchlist.Single(), restoredPlayer) &&
            ReferenceEquals(loaded.Scouting.Latest(restoredPlayer).Player, restoredPlayer), "Shared scout/roster references");
        Check(loaded.Staff.GetByRole(StaffRole.GeneralManager).LastRewardYear == date.Year &&
            loaded.Business.ActiveSponsor(SponsorSlot.Regional, date) != null &&
            loaded.Business.Campaign != null && loaded.Facilities.Projects.Count == 1, "Cross-system save");
        Check(Near(loaded.Finance.CashEok, s.Finance.CashEok), "Cash after round trip");

        // Both branches continue with production turn logic; the restored graph must produce the same results.
        int turns = 0;
        while (s.Calendar.CurrentDate < new DateTime(date.Year, 4, 1))
        {
            Check(++turns < 12, "Turn limit");
            SeasonTurnRunner.Advance(s);
            SeasonTurnRunner.Advance(loaded);
            Check(s.Calendar.CurrentDate == loaded.Calendar.CurrentDate &&
                Near(s.Finance.CashEok, loaded.Finance.CashEok) &&
                s.Rivals.Moves.Count == loaded.Rivals.Moves.Count &&
                s.Newsroom.Articles.Count == loaded.Newsroom.Articles.Count, "Restored turn divergence");
        }
        var jan = loaded.Finance.GetReport(date.Year, 1);
        Check(jan != null && Near(jan.CampaignExpenseEok, campaign.CostEok) &&
            Near(jan.FacilityCapitalInvestmentEok, project.CostEok) &&
            Near(jan.NetIncomeEok, jan.TotalRevenueEok - jan.TotalExpenseEok), "Operating vs capital accounting");
        Check(loaded.Finance.Reports.Count == 3 && loaded.Rivals.Reports.Count == 27, "Monthly close counts");
        Check(loaded.Facilities.Level(FacilityKind.Stadium) == project.TargetLevel &&
            loaded.Business.Own.Capacity == loaded.Facilities.StadiumCapacityAt(loaded.Calendar.CurrentDate), "Facility completion and attendance capacity");
        Check(loaded.League.Current.GamesPlayed > 0 && loaded.League.Futures.Current.GamesPlayed > 0 &&
            string.Join("|", loaded.League.Current.Schedule.Where(g => g.Played).Select(g => g.AwayRuns + ":" + g.HomeRuns)) ==
            string.Join("|", s.League.Current.Schedule.Where(g => g.Played).Select(g => g.AwayRuns + ":" + g.HomeRuns)), "Game simulation after load");
        Debug.Log("Baseball Dynasty management lifecycle integration passed.");
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < .005f;
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException("Management integration: " + message);
    }
}
#endif
