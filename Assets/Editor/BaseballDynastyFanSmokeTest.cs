using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyFanSmokeTest
{
    private static void Check(bool condition,string message)
    {
        if(!condition)throw new Exception("fan retention: "+message);
    }

    private static GameSession HighFanClub(string difficulty,float budget,FanStrategy policy=FanStrategy.Balanced)
    {
        var s=DifficultyRules.CreateNewSession(difficulty);
        s.Business.Own.Fans=650000f;s.Business.Own.Popularity=100f;s.Business.Own.Loyalty=100f;
        Check(s.Business.SetMarketingBudget(budget),"fixture marketing budget");
        s.Business.FanPolicy=policy;
        return s;
    }

    private static void VerifyRetention()
    {
        var neglected=HighFanClub(DifficultyRules.Normal,.5f);
        var harder=HighFanClub(DifficultyRules.Hardcore,.5f);
        var managed=HighFanClub(DifficultyRules.Normal,5f,FanStrategy.Digital);
        var stepped=HighFanClub(DifficultyRules.Normal,.5f);
        var start=neglected.Calendar.CurrentDate;
        var end=start.AddDays(30);
        Check(managed.Business.TryLaunchCampaign(managed.Business.Campaigns[2],start,out _),"launch retention campaign");
        neglected.Business.AdvanceTo(end);
        harder.Business.AdvanceTo(end);
        managed.Business.AdvanceTo(end);
        for(var day=start.AddDays(1);day<=end;day=day.AddDays(1))stepped.Business.AdvanceTo(day);
        var a=neglected.Business.Own;var b=harder.Business.Own;var c=managed.Business.Own;var d=stepped.Business.Own;
        Check(a.Fans<650000f&&a.Popularity<100f&&a.Loyalty<100f,"maximum popularity is not permanent");
        Check(b.Fans<a.Fans&&b.Popularity<a.Popularity&&b.Loyalty<a.Loyalty,"hard difficulty retention pressure");
        Check(c.Fans>a.Fans&&c.Popularity>a.Popularity&&c.Loyalty>a.Loyalty,"budget, policy and campaign retain fans");
        Check(a.Fans==d.Fans&&a.Popularity==d.Popularity&&a.Loyalty==d.Loyalty,"daily and bulk progress agree");
        float previous=a.Fans;
        neglected.Business.AdvanceTo(end);
        Check(a.Fans==previous,"same date does not apply churn twice");
        var ledger=neglected.Business.ActualMonth(start.Year,start.Month);
        Check(ledger.FansEnd==a.FanCount&&ledger.PopularityEnd==a.Popularity&&ledger.LoyaltyEnd==a.Loyalty,"monthly snapshot includes decay");
        a.Fans=30000f;a.Popularity=10f;a.Loyalty=10f;
        neglected.Business.AdvanceTo(end.AddDays(1));
        Check(a.Fans>=30000f&&a.Popularity>=10f&&a.Loyalty>=10f,"retention floor");
    }

    [MenuItem("Baseball Dynasty/Tests/Fan Strategy Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();
        if(s.Business.FanSegments().Sum()!=s.FanCount) throw new Exception("fan segments");
        s.Business.FanPolicy=FanStrategy.Digital;
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        if(restored.Business.FanPolicy!=FanStrategy.Digital) throw new Exception("fan policy save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV14ForTest(s)).Business.FanPolicy!=FanStrategy.Balanced) throw new Exception("fan migration");
        VerifyRetention();
        Debug.Log("Fan strategy and retention smoke tests passed.");
    }
}

