#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyPlayerThoughtSmokeTest
{
    private static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException("Player thoughts: "+message);
    }

    [MenuItem("Baseball Dynasty/Tests/Player Thoughts")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;
        var p=s.Roster.FirstTeam.First(x=>!x.IsPitcher);
        var m=ClubhouseData.Profile(p);
        var savedAmbition=p.Ambition;var savedLife=p.Life;
        p.Psychology=null;p.Ambition=null;p.Life=null;
        var read=PlayerThoughts.ForOwned(s,p);
        Check(read!=null&&p.Psychology==null&&p.Ambition==null&&p.Life==null,"preview does not write missing player data");
        p.Psychology=m;p.Ambition=savedAmbition;p.Life=savedLife;
        Check(PlayerThoughts.ForOwned(s,s.League.Clubs[1].Roster.FirstTeam[0])==null,"rival private thoughts not disclosed");
        Check(PlayerThoughts.ForOwned(s,s.Draft.Prospects[0].Player)==null,"unsigned prospect private thoughts not disclosed");

        p.MilitaryState=MilitaryDuty.Exempt;p.ContractYears=2;p.DraftEntrySeason=0;
        m.TradeRequest=true;m.Unrest=90;m.Morale=28;m.ManagerTrust=20;m.Concern="출전 역할 불만";
        var before=PlayerThoughts.ForOwned(s,p);
        Check(before.Primary.Mood==ThoughtMood.Urgent&&before.Primary.Topic=="이적","actual transfer request takes priority");
        string summary=before.Summary;int events=s.Clubhouse.History.Count;
        Check(PlayerThoughts.ForOwned(s,p).Summary==summary&&m.Unrest==90&&m.Morale==28&&s.Clubhouse.History.Count==events,"stable read-only evaluation");
        var loaded=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var restored=loaded.Roster.FirstTeam.First(x=>x.JerseyNumber==p.JerseyNumber);
        Check(PlayerThoughts.ForOwned(loaded,restored).Primary.Topic=="이적","derived state restored without a new save field");

        m.TradeRequest=false;m.Unrest=0;m.Morale=65;m.ManagerTrust=65;m.Concern="";
        p.RenewalPendingSeason=date.Year+1;
        Check(PlayerThoughts.ForOwned(s,p).Primary.Topic=="계약","renewal is a visible concern");
        p.RenewalPendingSeason=0;
        p.MilitaryState=MilitaryDuty.Serving;p.MilitaryStart=date;p.MilitaryReturn=date.AddMonths(18);
        Check(PlayerThoughts.ForOwned(s,p).Primary.Topic=="병역","military service state");
        p.MilitaryState=MilitaryDuty.Exempt;p.MilitaryStart=p.MilitaryReturn=default;
        p.DraftEntrySeason=date.Year+1;
        Check(PlayerThoughts.ForOwned(s,p).Primary.Topic=="입단","future rookie not assessed as missing games");
        p.DraftEntrySeason=0;

        // Render-time calendar fixture: no league games are simulated, and no
        // save is written after the synthetic date is introduced.
        while(s.Calendar.CurrentDate.Month<4||s.Calendar.CurrentDate.Day<20)s.Calendar.AdvanceOneDay();
        date=s.Calendar.CurrentDate;
        m.Role=RoleExpectation.Core;m.ExpectationSeason=date.Year;m.HealthyFirstGames=10;m.FirstAppearances=0;
        Check(PlayerThoughts.ForOwned(s,p).Items.Any(x=>x.Topic=="출전"&&x.Mood==ThoughtMood.Concern),"healthy sample shows unmet role");
        m.FirstAppearances=10;
        Check(PlayerThoughts.ForOwned(s,p).Items.Any(x=>x.Topic=="출전"&&x.Mood==ThoughtMood.Positive),"real playing time improves status");
        m.FirstAppearances=0;m.HealthyFirstGames=1;m.LastFirstGames=0;
        Check(!PlayerThoughts.ForOwned(s,p).Items.Any(x=>x.Topic=="출전"),"small or unavailable sample does not imply dissent");

        var field=typeof(InjuryData).GetField("_byPlayer",BindingFlags.Instance|BindingFlags.NonPublic);
        Check(field!=null,"injury index fixture");
        var index=(Dictionary<PlayerData,List<InjuryEpisode>>)field.GetValue(s.Injuries);
        var episode=new InjuryEpisode{Player=p,Start=date,ClubIdAtInjury=0,Diagnosis="test",Severity=InjurySeverity.Major,
            ExpectedMedicalReturn=date.AddDays(20),OriginalWork=30,RemainingWork=20};
        index[p]=new List<InjuryEpisode>{episode};s.Injuries.History.Add(episode);
        m.HealthyFirstGames=10;
        var rehab=PlayerThoughts.ForOwned(s,p);
        Check(rehab.Primary.Topic=="몸 상태"&&!rehab.Items.Any(x=>x.Topic=="출전"),"injury is not mistaken for playing-time dissatisfaction");
        index.Remove(p);s.Injuries.History.Remove(episode);
        m.HealthyFirstGames=0;m.LastFirstGames=0;
        m.Personality=PlayerPersonality.Competitive;
        var games=s.League.Current.Schedule.Where(g=>g.Involves(0)&&g.Date<date).OrderByDescending(g=>g.Date).Take(5).ToList();
        Check(games.Count==5,"five-game team-form fixture");
        foreach(var g in games)
        {
            g.Played=true;g.HomeRuns=g.Home.Id==0?5:1;g.AwayRuns=g.Away.Id==0?5:1;
        }
        Check(PlayerThoughts.ForOwned(s,p).Items.Any(x=>x.Topic=="팀 성적"&&x.Mood==ThoughtMood.Positive),"actual winning form improves thought");
        foreach(var g in games){g.HomeRuns=g.Home.Id==0?1:5;g.AwayRuns=g.Away.Id==0?1:5;}
        Check(PlayerThoughts.ForOwned(s,p).Items.Any(x=>x.Topic=="팀 성적"&&x.Mood==ThoughtMood.Concern),"actual losing form changes thought");

        var all=PlayerThoughts.ForRoster(s,RosterManagement.Players(s.Roster));
        Check(all.Count==RosterManagement.Players(s.Roster).Distinct().Count()&&all.Values.All(x=>x.Items.Count>0),"every own roster player has a status");
        Debug.Log("Baseball Dynasty player thought smoke test passed.");
    }
}
#endif
