using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyPlayerLifeSmokeTest
{
    private static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }

    [MenuItem("Baseball Dynasty/Tests/Player Life Events")]
    public static void Run()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var club=s.League.Clubs[0];
        var players=RosterManagement.Players(club.Roster)
            .Where(p=>!p.Retired && p.ContractYears>0 && !MilitaryRules.IsServing(p,date)).Take(5).ToArray();
        Check(players.Length==5,"Need five active players for the event test.");
        var kinds=new[]{PlayerLifeEventKind.Doping,PlayerLifeEventKind.MatchFixing,PlayerLifeEventKind.Drugs,
            PlayerLifeEventKind.Gambling,PlayerLifeEventKind.DrunkDriving};
        var apply=typeof(PlayerLifeEvents).GetMethod("ApplyDiscipline",BindingFlags.Static|BindingFlags.NonPublic);
        var available=typeof(LeagueSimulation).GetMethod("Available",BindingFlags.Instance|BindingFlags.NonPublic);
        Check(apply!=null && available!=null,"Discipline/availability test hooks missing.");
        float startApproval=s.Newsroom.PublicApproval;
        for(int i=0;i<players.Length;i++)
        {
            var p=players[i]; float before=PlayerLifeEvents.Reputation(p);
            Check((bool)apply.Invoke(null,new object[]{s,club,p,date,kinds[i]}),"Discipline not applied: "+kinds[i]);
            Check(PlayerLifeEvents.IsSuspended(p,date),"Missing active suspension.");
            Check(!PlayerLifeEvents.IsSuspended(p,date.AddDays(-1)) && !PlayerLifeEvents.IsSuspended(p,p.Life.SuspensionEnd),"Suspension boundary is incorrect.");
            Check(PlayerLifeEvents.Reputation(p)<before,"Reputation did not decrease.");
            Check(!((bool)apply.Invoke(null,new object[]{s,club,p,date,kinds[i]})),"Duplicate discipline applied.");
            var article=s.Newsroom.Articles.Last(a=>a.Player==p);
            Check(NewsFeedQuery.IsImportant(article) && NewsFeedQuery.Topic(article)==NewsFeedTopic.Events,"Discipline news not visible in events/important.");
            foreach(bool futures in new[]{false,true})
            {
                var selectable=(List<PlayerData>)available.Invoke(s.League,new object[]{club,p.IsPitcher,date,futures});
                Check(!selectable.Contains(p),"Suspended player entered a lineup.");
            }
        }
        Check(s.Newsroom.PublicApproval<startApproval,"Own club approval did not decrease.");
        var national=InternationalData.SelectRoster(s,InternationalKind.WBC,date,s.League.Current);
        Check(!national.Any(x=>players.Contains(x.Player)),"Suspended player entered national selection.");
        s.RosterManagement.ReviewAll(date);
        Check(!club.Roster.FirstTeam.Any(players.Contains),"Suspended player remained on first team.");
        Check(players.All(p=>!string.IsNullOrEmpty(s.RosterManagement.RequestPlayerMove(p,date))),"Suspended player could be promoted.");

        s.LastPlayerEventMonth=date.Year*100+date.Month;
        var saved=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        Check(saved.LastPlayerEventMonth==s.LastPlayerEventMonth,"Monthly event cursor was not saved.");
        foreach(var p in players)
        {
            var restored=RosterManagement.Players(saved.Roster).Single(x=>x.JerseyNumber==p.JerseyNumber);
            Check(PlayerLifeEvents.IsSuspended(restored,date) && restored.Life.History.Count==1 &&
                restored.Life.Reputation==p.Life.Reputation,"Life-event history or penalty failed save round trip.");
        }

        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV40ForTest(s),40);
        Check(legacy.LastPlayerEventMonth==0 && RosterManagement.Players(legacy.Roster).All(p=>p.Life==null),
            "v40 save should load without new fields.");

        var monthSession=new GameSession();
        var from=monthSession.Calendar.CurrentDate;
        var to=new DateTime(from.Year,from.Month,1).AddMonths(1);
        PlayerLifeEvents.Advance(monthSession,from,to);
        int news=monthSession.Newsroom.Articles.Count;
        Check(monthSession.LastPlayerEventMonth==to.Year*100+to.Month,"Month gate did not advance.");
        PlayerLifeEvents.Advance(monthSession,from,to);
        Check(news==monthSession.Newsroom.Articles.Count,"Monthly event was duplicated.");
        Debug.Log("Baseball Dynasty player life events smoke test passed.");
    }
}
