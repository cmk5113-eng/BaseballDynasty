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
        Check(copy.Facilities.StadiumBusiness.Projects(0).Count()==2&&copy.Facilities.StadiumBusiness.Projects(team.Id).Count()==1,"project save round trip");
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

    private static void VerifyEightLevels()
    {
        var s=new GameSession();var f=s.Facilities;var date=s.Calendar.CurrentDate;
        s.Finance.CashEok=50000f;float cash=s.Finance.CashEok;
        Check(FacilityData.MaxLevel==8,"eight main facility levels");
        foreach(var d in f.Definitions)
        {
            Check(d.Costs.Length==7&&d.Days.Length==7&&d.Maintenance.Length==8,"catalog array dimensions");
            for(int i=1;i<d.Costs.Length;i++)
                Check(Math.Abs(d.Costs[i]/d.Costs[i-1]-FacilityData.UpgradeCostGrowth)<.03f&&d.Maintenance[i+1]>d.Maintenance[i],"geometric construction and upkeep");
            for(int level=2;level<=FacilityData.MaxLevel;level++)
            {
                var q=f.Quote(d.Kind,date);Check(q!=null&&q.TargetLevel==level&&q.CostEok>0,"higher-level quote");
                Check(f.TryStart(d.Kind,date,out var project,out _),"higher-level construction");
                Check(f.LevelAt(d.Kind,date)==level-1,"construction inactive until completion");
                // Complete the fixture without simulating years of games.
                project.Finish=date;
                Check(f.LevelAt(d.Kind,date)==level,"new level effective on completion");
            }
            Check(f.Quote(d.Kind,date)==null,"reject level nine");
        }
        Check(f.StadiumCapacityAt(date)==f.BaseStadiumSeats+34000,"level eight stadium seats");
        Check(f.EffectiveLevelBonus(FacilityKind.Training,date)>4f&&f.EffectiveLevelBonus(FacilityKind.Training,date)<7f,"diminishing elite returns");
        Check(Math.Abs(cash-s.Finance.CashEok-f.YearCapitalSpent(date.Year))<.15f,"all 42 main upgrades paid exactly once");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Facilities.Definitions.All(d=>d.Costs.Length==7)&&restored.Facilities.LevelAt(FacilityKind.Stadium,date)==8,"v58 level eight roundtrip");
        var old=new GameSession();var oldDate=old.Calendar.CurrentDate;
        Check(old.Facilities.TryStart(FacilityKind.Training,oldDate,out var paid,out _),"old facility project");
        // Emulate the actual v57 catalog (four upgrade costs; five upkeep levels).
        old.Facilities.Definitions=old.Facilities.Definitions.Select(d=>new FacilityDefinition(d.Kind,d.Name,d.Description,d.Costs.Take(4).ToArray(),d.Days.Take(4).ToArray(),d.Maintenance.Take(5).ToArray())).ToArray();
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV57ForTest(old),57);
        Check(legacy.Facilities.Definitions.All(d=>d.Costs.Length==7)&&legacy.Facilities.Projects.Single().CostEok==paid.CostEok,
            "v57 migration refreshes catalog but preserves paid construction");
    }

    private static void VerifyExtendedAmenities()
    {
        var s=new GameSession();var f=s.Facilities;var b=f.StadiumBusiness;var date=s.Calendar.CurrentDate;
        s.Finance.CashEok=50000f;float cash=s.Finance.CashEok;
        var youth=new PlayerData { Age=22 };
        float baseFarm=f.DevelopmentMultiplier(youth,false,date),baseRecovery=f.RecoveryBonus(date),basePrep=f.AnalyticsPreparation(date);
        Check(StadiumBusinessData.Definitions.Length==26&&StadiumBusinessData.Definitions.Select(x=>x.Kind).Distinct().Count()==26,"all 19 new amenities and original seven");
        foreach(var d in StadiumBusinessData.Definitions.Skip(7))
        {
            Check(d.Costs.Length==3&&d.Monthly.Length==3&&d.Days.Length==3,"amenity catalog dimensions");
            Check(b.TryBuild(f,s.Finance,d.Kind,date,out _),"new amenity construction "+d.Name);
            var p=b.Active(d.Kind,date);Check(p!=null&&b.LevelAt(d.Kind,date)==0,"uncompleted amenity inactive");
            if(d.Kind==StadiumAmenityKind.TrainingCamp)
            {
                Check(f.SupportAt(p.Finish.AddDays(-1)).CampGrowth==0f&&f.SupportAt(p.Finish).CampGrowth>0f,"support activates on exact completion day");
                Check(f.NextTrainingCompletion(date,p.Finish.AddDays(1))==p.Finish,"split training at support completion");
            }
            p.Finish=date;b.InvalidateSupportCache();
        }
        Check(Math.Abs(cash-s.Finance.CashEok-b.CapitalSpent(date.Year))<.15f,"all 19 amenities paid once");
        Check(b.Projects(0).Count()==19&&b.Maintenance(date)>0f,"amenity maintenance and project count");
        var support=f.SupportAt(date);
        Check(support.CampGrowth>0&&support.FarmGrowth>0&&support.YouthGrowth>0&&support.MentorSpeed>0&&
            support.DisciplineReduction>0&&support.Morale>0&&support.UnrestRelief>0&&support.Recovery>0&&support.DailyRecovery>0&&
            support.InjuryReduction>0&&support.RehabSpeed>0&&support.RecurrenceReduction>0&&support.Preparation>0&&support.Evaluation>0&&
            support.CommunityLoyalty>0&&support.CommunityFans>0,"all noncommercial support pathways active");
        Check(f.DevelopmentMultiplier(youth,false,date)>baseFarm&&f.RecoveryBonus(date)>baseRecovery&&f.AnalyticsPreparation(date)>basePrep,
            "support wired to growth, recovery and match preparation");
        var receipts=StadiumBusinessData.DailyReceipts(b.Effects(date,0,100f),s.Business.Own,date,0);
        Check(receipts.ThemePark>0&&receipts.Mall>0&&receipts.Hotel>0&&receipts.Resort>0&&receipts.Service>0,"four commercial revenue streams");
        var half=StadiumBusinessData.DailyReceipts(b.Effects(date,0,50f),s.Business.Own,date,0);
        Check(half.Total<receipts.Total,"facility wear reduces commercial income");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Facilities.StadiumBusiness.Projects(0).Count()==19&&
            Math.Abs(restored.Facilities.SupportAt(date).InjuryReduction-support.InjuryReduction)<.001f,"support derives from restored projects, not serialized cache");
        var forecast=s.Finance.ForecastReport(date.Year,date.Month,s.Roster,s.Staff);
        Check(forecast.VenueThemeParkEok>0&&forecast.VenueMallEok>0&&forecast.VenueHotelEok>0&&forecast.VenueResortEok>0,"forecast includes new commercial revenue");
        Check(s.Business.ActualMonth(date.Year,date.Month).VenueRevenueEok==0f,"forecast does not settle receipts");
        var next=date.AddMonths(1);
        s.Business.AdvanceTo(next);
        s.Finance.SettleBetween(date,next,s.Roster,s.Staff);
        var actual=s.Finance.GetReport(date.Year,date.Month);
        var m=s.Business.ActualMonth(date.Year,date.Month);
        Check(actual!=null&&Math.Abs(actual.VenueRevenueEok-m.VenueRevenueEok)<.001f&&
            Math.Abs(actual.VenueServiceExpenseEok-m.VenueServiceExpenseEok)<.001f,"settled business revenue and expense reconcile");
        // Check legacy migration before any actual new receipts in an independent session.
        var old=new GameSession();
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV57ForTest(old),57);
        Check(legacy.Business.YearTotals(legacy.Calendar.CurrentDate.Year).VenueThemeParkEok==0f,"v57 lacks new revenue fields");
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
        VerifyEightLevels();
        VerifyExtendedAmenities();
        Debug.Log("Venue and facility management smoke tests passed.");
    }
}
