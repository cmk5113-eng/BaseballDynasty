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

    private static void VerifyCommunityAndDemand()
    {
        var s=new GameSession(); var b=s.Business; var fan=b.Own;
        int total=fan.FanCount;
        float core=fan.Community.Core;
        fan.ChangeFans(4000);
        Check(fan.FanCount==total+4000 && Math.Abs(fan.Community.Core-core)<.1f,"new followers start as light fans");
        float coreShare=fan.CoreShare;
        fan.ChangeFans(-4000);
        Check(fan.CoreShare>coreShare && b.FanSegments().Sum()==fan.FanCount,"core fans resist churn");
        var c=new FanCommunity { Core=30000,Regular=40000,Light=30000,OwnerTrust=90 };
        c.Convert(90,FanStrategy.Core);
        Check(c.Core>30000 && Math.Abs(c.Core+c.Regular+c.Light-100000)<.05f,"conversion conserves total");
        Check(BusinessData.AttendanceFromDemand(24000,.65f)==BusinessData.AttendanceFromDemand(40000,.65f),"empty seat expansion does not create demand");
        Check(BusinessData.AttendanceFromDemand(24000,1.4f)==24000 && BusinessData.AttendanceFromDemand(40000,1.4f)>24000,"expansion captures unmet demand");

        // A completed season fixture, without simulating hundreds of games.
        var season=s.League.Current; var bracket=new PostseasonBracket(season);
        typeof(PostseasonBracket).GetProperty(nameof(PostseasonBracket.Champion)).SetValue(bracket,s.League.Clubs[0]);
        typeof(LeagueSeason).GetProperty(nameof(LeagueSeason.Postseason)).SetValue(season,bracket);
        float loyalty=fan.Loyalty;
        var date=new DateTime(season.Year,11,20);
        b.RecordSeasonHistory(season,date);
        Check(fan.Community.Titles==1 && fan.Loyalty>loyalty && fan.Community.LastMilestone.Contains("첫 한국시리즈"),"first championship history");
        loyalty=fan.Loyalty;
        b.RecordSeasonHistory(season,date);
        Check(fan.Loyalty==loyalty && fan.Community.Titles==1,"history applied exactly once");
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
        VerifyCommunityAndDemand();
        Check(restored.Business.FanSegments().SequenceEqual(s.Business.FanSegments()),"fan cohort save");
        var legacy55=GameSaveStore.Decode(GameSaveStore.EncodeV55ForTest(s),55);
        Check(legacy55.Business.FanSegments().Sum()==s.FanCount && legacy55.Business.Own.Loyalty==s.Business.Own.Loyalty,"v55 preserves fan totals and loyalty");
        Debug.Log("Fan strategy and retention smoke tests passed.");
    }
}

