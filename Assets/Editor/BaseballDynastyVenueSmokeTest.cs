using System;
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
            restored.Facilities.Management.Rivals.Count==1 && restored.Facilities.LevelAt(ai.Kind,ai.Finish,team.Id)==ai.TargetLevel,"v56 facility round trip");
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
        Debug.Log("Venue and facility management smoke tests passed.");
    }
}
