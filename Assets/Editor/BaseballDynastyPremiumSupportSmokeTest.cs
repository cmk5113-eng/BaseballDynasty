#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyPremiumSupportSmokeTest
{
    private static void Check(bool value,string message)
    {
        if(!value)throw new InvalidOperationException("Premium support: "+message);
    }
    private static bool Near(float a,float b)=>Math.Abs(a-b)<.002f;

    [MenuItem("Baseball Dynasty/Tests/Premium Support")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate.Date;
        var d=s.RosterManagement.Development.Support;
        var p=s.Roster.FirstTeam.First(x=>x.ContractYears>0&&!x.Retired&&!MilitaryRules.IsServing(x,date)&&!s.Injuries.IsUnavailable(x,date));
        s.Finance.CashEok=1000f;p.TrainingFatigue=40f;
        int potential=p.PotentialOverall;
        int payments=s.Finance.Budget.Payments.Count;
        var q=d.QuotePersonal(s,p,SupportService.Recovery,1);
        var highest=d.QuotePersonal(s,p,SupportService.Recovery,5);
        Check(q.Available&&Near(highest.CostEok/q.CostEok,625f),"fivefold price per tier");
        Check(Near(highest.Effect,25f),"maximum recovery is 25");
        var cash=s.Finance.CashEok;
        Check(d.BuyPersonal(s,p,SupportService.Recovery,5,out var recovery)==null&&recovery!=null,"pay for recovery");
        Check(Near(p.TrainingFatigue,15f)&&Near(s.Finance.CashEok,cash-highest.CostEok),"actual fatigue and cash");
        Check(s.Finance.Budget.Payments.Count==payments+1,"direct expense recorded exactly once");
        cash=s.Finance.CashEok;
        Check(d.BuyPersonal(s,p,SupportService.Recovery,1,out _)!=null&&Near(s.Finance.CashEok,cash)&&Near(p.TrainingFatigue,15f),"recovery cooldown rejects without payment");
        Check(d.BuyPersonal(s,s.League.Clubs[1].Roster.FirstTeam[0],SupportService.Training,1,out _)!=null&&Near(s.Finance.CashEok,cash),"rival unavailable");
        s.Finance.CashEok=0f;
        Check(d.BuyPersonal(s,p,SupportService.Training,1,out _)!=null&&!d.HasTraining(p,date)&&s.Finance.CashEok==0f,"insufficient cash is atomic");
        s.Finance.CashEok=cash;
        var training=d.QuotePersonal(s,p,SupportService.Training,5);
        Check(d.BuyPersonal(s,p,SupportService.Training,5,out _)==null&&d.HasTraining(p,date),"training enrollment");
        Check(d.BuyPersonal(s,p,SupportService.Training,1,out _)!=null&&p.PotentialOverall==potential,"no stacking or potential change");
        var full=d.Effect(p,date,date.AddDays(10),10,s.Injuries);
        Check(full.Applied&&Near(full.Growth,1f+training.Effect),"real active training multiplier");
        var partial=d.Effect(p,date.AddDays(25),date.AddDays(35),10,s.Injuries);
        Check(Near(partial.Growth,1f+training.Effect*.5f),"fractional overlap across expiry");
        Check(Near(d.Effect(p,date.AddDays(30),date.AddDays(40),10,s.Injuries).Growth,1f),"no benefit after expiry");
        var oldStart=p.MilitaryStart;var oldReturn=p.MilitaryReturn;
        p.MilitaryStart=date;p.MilitaryReturn=date.AddDays(50);
        Check(Near(d.Effect(p,date,date.AddDays(10),10,s.Injuries).Growth,1f),"military days excluded even with a valid enrollment");
        p.MilitaryStart=oldStart;p.MilitaryReturn=oldReturn;

        var camp=d.QuoteCamp(s,2,CampScope.FirstTeam);
        Check(camp.Available&&camp.Players.Contains(p)&&camp.End==camp.Start.AddDays(30),"camp quote and real participant list");
        Check(Near(d.QuoteCamp(s,6,CampScope.FirstTeam).CostEok,3125f)&&Near(camp.CostEok,5f),"camp exponential prices");
        Check(d.BuyCamp(s,2,CampScope.FirstTeam,out _)==null,"camp booking");
        cash=s.Finance.CashEok;
        Check(d.BuyCamp(s,1,CampScope.All,out _)!=null&&Near(s.Finance.CashEok,cash),"one camp per season");
        Check(!d.Effect(p,date.AddDays(30),camp.Start,0,s.Injuries).Applied,"no camp bonus before camp starts");

        // Both the active personal contract and booked squad survive graph serialization.
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var rp=restored.Roster.FirstTeam.First(x=>x.JerseyNumber==p.JerseyNumber);
        var rd=restored.RosterManagement.Development.Support;
        Check(rd.Camp.Participants.ContainsKey(rp)&&rd.Camp.Tier==2&&rd.HasTraining(rp,date),"roundtrip restores same player references");
        Check(rd.QuotePersonal(restored,rp,SupportService.Recovery,1).Error!=null&&
            rd.QuotePersonal(restored,rp,SupportService.Training,1).Error!=null,"cooldowns persist");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV43ForTest(s),43);
        Check(legacy.RosterManagement.Development.Support!=null&&legacy.RosterManagement.Development.Support.Personal.Count==0&&
            legacy.RosterManagement.Development.Support.Camp==null,"v43 saves migrate to empty support state");

        var campEffect=rd.Effect(rp,rd.Camp.Start,rd.Camp.Start.AddDays(5),5,restored.Injuries);
        Check(Near(campEffect.Growth,1.10f)&&Near(campEffect.Recovery,5f)&&rd.Camp.Participants[rp],"camp gain on eligible days");
        float morale=ClubhouseData.Profile(rp).Morale;
        rd.Effect(rp,rd.Camp.Start.AddDays(5),rd.Camp.Start.AddDays(10),5,restored.Injuries);
        Check(Near(ClubhouseData.Profile(rp).Morale,morale),"camp morale applied once");
        var excluded=restored.Roster.SecondTeam.FirstOrDefault(x=>!rd.Camp.Participants.ContainsKey(x));
        if(excluded!=null)Check(!rd.Effect(excluded,rd.Camp.Start,rd.Camp.End,30,restored.Injuries).Applied,"unbooked player gets no benefit");
        rd.Prune(rd.Camp.End);
        Check(rd.Personal.Count==0&&rd.Camp.Participants.Count==0&&rd.Camp.OriginalCount>0,"expired support releases references but retains season lock");
        Debug.Log("Baseball Dynasty premium support smoke test passed.");
    }
}
#endif
