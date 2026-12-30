using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyVenueSmokeTest
{
    private static void Check(bool condition,string message)
    {
        if(!condition) throw new Exception("facility management: "+message);
    }

    private static void VerifyMaintenance()
    {
        var s=new GameSession(); var f=s.Facilities; var start=s.Calendar.CurrentDate;
        float normal=f.MonthlyMaintenance(start);
        Check(f.SetMaintenancePolicy(FacilityMaintenancePolicy.Economy,start) && Math.Abs(f.MonthlyMaintenance(start)-normal*.60f)<.001f,"economy maintenance cost");
        Check(f.TryStart(FacilityKind.Training,start,out var upgrade,out _),"training expansion");
        Check(f.LevelAt(FacilityKind.Training,upgrade.Finish.AddDays(-1))==1 && f.LevelAt(FacilityKind.Training,upgrade.Finish)==2,"level activates on completion");
        var team=s.League.Clubs[1]; team.Rival.CashEok=1000;
        float opening=team.Rival.CashEok;
        var ai=f.InvestRival(team,start,.95f);
        Check(ai!=null && Math.Abs(team.Rival.CashEok-(opening-ai.CostEok))<.001f,"AI pays its own capital costs");
        Check(f.InvestRival(team,start,.95f)==null,"one AI decision per year");
        Check(f.LevelAt(ai.Kind,ai.Finish,team.Id)==ai.TargetLevel && f.RivalMaintenance(team.Id,ai.Finish)>0f,"AI effect and maintenance become active");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Facilities.MaintenancePolicyAt(start)==FacilityMaintenancePolicy.Economy &&
            restored.Facilities.Management.Rivals.Count==1 && restored.Facilities.LevelAt(ai.Kind,ai.Finish,team.Id)==ai.TargetLevel,"facility round trip");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV55ForTest(s),55);
        Check(old.Facilities.MaintenancePolicyAt(start)==FacilityMaintenancePolicy.Standard &&
            old.Facilities.Projects.Count==1 && old.Facilities.ConditionAt(FacilityKind.Training,start)==100f,"v55 condition migration");
        DateTime worn=upgrade.Finish.AddYears(10);
        f.AdvanceTo(worn);
        float condition=f.ConditionAt(FacilityKind.Training,worn);
        Check(condition>49f && condition<51f,"five percentage points per year wear");
        float wornEffect=f.EffectiveLevelBonus(FacilityKind.Training,worn);
        Check(wornEffect>.49f && wornEffect<.51f,"actual facility bonus scales with wear");
        Check(f.SetMaintenancePolicy(FacilityMaintenancePolicy.Enhanced,worn),"maintenance policy change");
        Check(Math.Abs(f.ConditionAt(FacilityKind.Training,worn)-condition)<.001f,"policy does not rewrite old wear");
        Check(Math.Abs(f.ConditionAt(FacilityKind.Training,worn.AddYears(1))-(condition-.5f))<.05f,"new policy applies prospectively");
        float cash=s.Finance.CashEok; var q=f.RenovationQuote(FacilityKind.Training,worn);
        Check(f.TryRenovate(FacilityKind.Training,worn,out _) && Math.Abs(s.Finance.CashEok-(cash-q.CostEok))<.001f,"renovation paid once");
        Check(!f.TryRenovate(FacilityKind.Training,worn,out _),"reject simultaneous renovation");
        DateTime finish=worn.AddDays(q.BuildDays);
        Check(f.ConditionAt(FacilityKind.Training,finish.AddDays(-1))<60f && f.ConditionAt(FacilityKind.Training,finish)==100f &&
            f.LevelAt(FacilityKind.Training,finish)==2,"renovation resets condition, not level");
        Check(Math.Abs(f.YearCapitalSpent(worn.Year)-q.CostEok)<.001f,"renovation capital ledger");
    }

    private static void VerifyStadiumBusiness()
    {
        var s=new GameSession();var f=s.Facilities;var b=f.StadiumBusiness;var start=s.Calendar.CurrentDate;
        var scoreboard=b.Quote(StadiumAmenityKind.Scoreboard,start);
        var museum=b.Quote(StadiumAmenityKind.Museum,start);
        float opening=s.Finance.CashEok;
        Check(b.TryBuild(f,s.Finance,scoreboard.Kind,start,out _),"scoreboard construction");
        Check(!b.TryBuild(f,s.Finance,scoreboard.Kind,start,out _),"reject duplicate construction");
        Check(b.TryBuild(f,s.Finance,museum.Kind,start,out _),"museum construction");
        Check(f.ActiveCount(start)==2&&!b.TryBuild(f,s.Finance,StadiumAmenityKind.Comfort,start,out _),"shared construction limit");
        Check(f.StartVenue(s.HomeCity,s.HomeCity,start)!=null,"prevent conflicting venue construction");
        Check(Math.Abs(opening-s.Finance.CashEok-scoreboard.CostEok-museum.CostEok)<.001f,"cash paid exactly once");
        Check(Math.Abs(f.YearCapitalSpent(start.Year)-scoreboard.CostEok-museum.CostEok)<.001f,"capital ledger");
        var breakdown=s.Finance.PeriodBreakdown(s,start,start);
        Check(Math.Abs(breakdown.DirectExpense.Where(x=>x.Label.EndsWith("시설 투자")).Sum(x=>x.AmountEok)-scoreboard.CostEok-museum.CostEok)<.001f,"direct expense classification");
        Check(b.Effects(scoreboard.Finish.AddDays(-1),0,100f).Ads==0f&&b.Effects(scoreboard.Finish,0,100f).Ads==1f,
            "income begins after completion");
        Check(b.Effects(museum.Finish,0,50f).Museum==.5f,"facility condition scales benefits");
        Check(f.StadiumCapacityAt(museum.Finish)==f.StadiumCapacityAt(start),"amenities never add spectator seats");
        Check(f.MonthlyMaintenance(museum.Finish)>f.MonthlyMaintenance(start),"completed amenity maintenance");
        var team=s.League.Clubs[1];team.Rival.CashEok=1000f;
        var previous=new BusinessMonth{HomeGames=72,Attendance=1440000,SeatsOffered=1728000};
        float rivalOpening=team.Rival.CashEok;
        var ai=b.InvestRival(team,start,previous);
        Check(ai!=null&&Math.Abs(rivalOpening-team.Rival.CashEok-ai.CostEok)<.001f&&b.InvestRival(team,start,previous)==null,"AI pays capital and has cooldown");
        Check(f.RivalPeriodMaintenance(team.Id,ai.Finish.Year,ai.Finish.Month)>0f,"AI maintenance without main facility plan");

        var copy=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(copy.Facilities.StadiumBusiness.Projects(0).Count()==2&&copy.Facilities.StadiumBusiness.Projects(team.Id).Count()==1,"v57 project save round trip");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV56ForTest(s),56);
        Check(legacy.Facilities.StadiumBusiness.Portfolios.Count==0&&legacy.Facilities.StadiumBusiness.Memorials.Count==0,"v56 migration");

        // Unit-level receipt validation (zero-attendance and premium segregation),
        // followed by real monthly accounting and forecast idempotence.
        var e=new StadiumAmenityEffects{Premium=3f,Skybox=3f,Shop=3f,Food=3f};
        var r=StadiumBusinessData.MatchReceipts(e,s.Business.Own,20000,24000,start.Year);
        Check(r.Premium>0&&r.Skybox>0&&r.Shop>0&&r.Food>0&&r.Total>r.Service,"positive paid receipts with variable costs");
        Check(StadiumBusinessData.MatchReceipts(e,s.Business.Own,0,24000,start.Year).Total==0f,"no attendance revenue on forfeits");
        Check(b.MemorialProblem(s,MemorialKind.Statue,s.Roster.FirstTeam[0],start)!=null,"reject active player");
        var forecastDate=museum.Finish.AddMonths(1);
        var prior=s.Business.YearTotals(start.Year);
        float cash=s.Finance.CashEok;
        var forecast=s.Finance.ForecastReport(forecastDate.Year,forecastDate.Month,s.Roster,s.Staff);
        Check(forecast.VenueAdsEok>0f&&forecast.VenueMuseumEok>0f&&forecast.VenueServiceExpenseEok>0f,"forecast reflects completed daily income");
        Check(s.Business.YearTotals(start.Year).VenueRevenueEok==prior.VenueRevenueEok&&s.Finance.CashEok==cash,"forecast does not mutate");
        var end=new DateTime(forecastDate.Year,forecastDate.Month,1).AddMonths(1);
        s.Business.AdvanceTo(end);
        var ledger=s.Business.ActualMonth(forecastDate.Year,forecastDate.Month);
        Check(ledger.VenueAdsEok>0f&&ledger.VenueMuseumEok>0f&&ledger.VenueServiceExpenseEok>0f,"daily income accrual");
        s.Business.AdvanceTo(end);
        Check(s.Business.ActualMonth(forecastDate.Year,forecastDate.Month).VenueRevenueEok==ledger.VenueRevenueEok,"same date accrues once");
        s.Finance.SettleBetween(start,end,s.Roster,s.Staff);
        var actual=s.Finance.GetReport(forecastDate.Year,forecastDate.Month);
        Check(actual!=null&&Math.Abs(actual.VenueRevenueEok-ledger.VenueRevenueEok)<.001f&&
            Math.Abs(actual.TotalRevenueEok-(actual.TicketRevenueEok+actual.BroadcastingRevenueEok+actual.SponsorshipRevenueEok+
                actual.MerchandiseRevenueEok+actual.VenueRevenueEok))<.01f,"settlement includes venue income once");
        Check(Math.Abs(actual.TotalExpenseEok-(actual.PlayerPayrollExpenseEok+actual.FrontOfficeExpenseEok+actual.FacilityExpenseEok+
            actual.MarketingExpenseEok+actual.CampaignExpenseEok+actual.MatchdayExpenseEok+actual.TravelExpenseEok+actual.VenueServiceExpenseEok))<.01f,"settlement includes venue operating cost once");
    }

    private static void VerifyMemorial()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;var b=s.Facilities.StadiumBusiness;
        // Completed museum fixture without advancing the game calendar.
        Check(b.TryBuild(s.Facilities,s.Finance,StadiumAmenityKind.Museum,date,out _),"museum fixture");
        b.Projects(0).Single().Finish=date;
        var player=new PlayerData{Name="기념시설 검증",Retired=true,Age=40,PrimaryPosition="1B"};
        s.Career.Retirements.Add(new RetirementRecord{Player=player,Date=date,Age=40,LastClubId=0});
        s.Career.JerseyHonors.Add(new JerseyHonor{Player=player,ClubId=0,Date=date,Number=99});
        float cash=s.Finance.CashEok,loyalty=s.Business.Own.Loyalty;
        Check(b.TryMemorial(s,MemorialKind.Statue,player,date,out _),"qualified retired legend memorial");
        Check(!b.TryMemorial(s,MemorialKind.Statue,player,date,out _),"reject duplicate player");
        Check(Math.Abs(cash-s.Finance.CashEok-StadiumBusinessData.MemorialCost(MemorialKind.Statue,date.Year))<.001f&&s.Business.Own.Loyalty>loyalty,"single cost and loyalty reward");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Facilities.StadiumBusiness.MemorialCount(0)==1&&
            ReferenceEquals(restored.Facilities.StadiumBusiness.Memorials[0].Player,restored.Career.Retirements.Last().Player),"preserve memorial player identity");
    }

    [MenuItem("Baseball Dynasty/Tests/Venue Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;var f=s.Facilities;
        int before=f.StadiumCapacityAt(date);
        if(f.StartVenue(s.HomeCity,s.HomeCity,date)!=null || f.StadiumCapacityAt(date)!=before || f.StadiumCapacityAt(date.AddYears(2))<=before) throw new Exception("venue completion");
        if(f.StartVenue(s.HomeCity,s.HomeCity,date)==null) throw new Exception("duplicate venue");
        if(GameSaveStore.Decode(GameSaveStore.Encode(s)).Facilities.Venues.Count!=1) throw new Exception("venue save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV16ForTest(s)).Facilities.Venues.Count!=0) throw new Exception("venue migration");
        VerifyMaintenance();
        VerifyStadiumBusiness();
        VerifyMemorial();
        Debug.Log("Venue and facility management smoke tests passed.");
    }
}
