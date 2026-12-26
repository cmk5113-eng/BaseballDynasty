using System;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyLegendSuccessionSmokeTest
{
    private static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException(message);
    }
    private static void Record(LeagueSeason season,PlayerData p,int club,int hits,int hr,int games)
    {
        var r=new SeasonPlayerRecord{Player=p,LastClubId=club,BattingGames=games,FirstAge=p.Age};
        var line=new BattingLine{Player=p,PA=hits*3,AB=hits*3,H=hits,HR=hr};
        r.Batting.Player=p;r.Batting.Add(line);
        var split=r.ClubSplit(club);split.Batting.Player=p;split.Batting.Add(line);
        split.BattingGames=games;split.LastJerseyNumber=p.JerseyNumber;
        split.LastGameDate=new DateTime(season.Year,9,30);
        season.Players[p]=r;
    }
    [MenuItem("Baseball Dynasty/Tests/Legend Succession")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;var data=LegendSuccession.Data(s.Career);
        var roster=s.Roster;var club=s.League.Clubs[0];
        var bats=RosterManagement.Players(roster).Where(p=>!p.IsPitcher&&p.ContractYears>0&&p.JerseyNumber>=1&&p.JerseyNumber<=99).Take(2).ToArray();
        Check(bats.Length==2,"Fixture needs two hitters.");
        var legend=bats[0];var pupil=bats[1];int number=legend.JerseyNumber;
        legend.Age=44;legend.ContractYears=1;legend.DraftEntrySeason=0;legend.MilitaryState=MilitaryDuty.Exempt;
        legend.MilitaryStart=legend.MilitaryReturn=default;legend.ClubIdentity.Joined=date.AddYears(-8);
        PlayerPopularity.Ensure(legend).Peak=90;
        pupil.Age=23;pupil.DraftEntrySeason=0;pupil.ContractYears=2;pupil.MilitaryState=MilitaryDuty.Exempt;
        pupil.MilitaryStart=pupil.MilitaryReturn=default;pupil.PrimaryPosition=legend.PrimaryPosition;
        pupil.SpecialSkills=PlayerSpecialSkill.None;legend.SpecialSkills=PlayerSpecialSkill.Slugger;

        for(int y=date.Year-5;y<date.Year;y++)
        {
            var season=new LeagueSeason(y,s.League.Clubs);season.Schedule.Clear();
            Record(season,legend,0,130,20,110);
            s.League.Seasons.Insert(s.League.Seasons.Count-1,season);
            var farm=new LeagueSeason(y,s.League.Clubs,null,true);farm.Schedule.Clear();
            s.League.Futures.Seasons.Insert(s.League.Futures.Seasons.Count-1,farm);
        }
        var culture=TeamCulture.Ensure(roster);
        culture.Relationships.RemoveAll(r=>r.A==legend||r.B==legend);
        culture.Mentors.RemoveAll(m=>m.Mentor==legend||m.Pupil==pupil);
        culture.Relationships.Add(new TeammateRelationship{A=legend,B=pupil,Affinity=90,Since=date.AddYears(-1)});
        culture.Mentors.Add(new MentorPair{Mentor=legend,Pupil=pupil,Months=8,Assigned=date.AddYears(-1)});
        Check(LegendSuccession.LegendEligible(s,legend,0,date),"Five-year record did not qualify legend.");
        Check(LegendSuccession.Candidates(s,legend,0,date).Single().Player==pupil,"Actual teammate/mentor was not selected.");
        var pitcher=RosterManagement.Players(roster).First(p=>p.IsPitcher);
        Check(LegendSuccession.Recommend(s,legend,pitcher,date)!=null,"Invalid player accepted as recommendation.");
        Check(LegendSuccession.Recommend(s,legend,pupil,date)==null,"Valid recommendation rejected.");
        Check(data.Recommendations.Count==1,"Recommendation was not stored.");

        legend.ContractYears=0;
        Check(s.Career.TryRetireFromRoster(legend,roster,0,s.League,date,s),"Legend retirement fixture failed.");
        Check(data.Pending.Count==1,"Retirement was not queued.");
        var resolve=typeof(LegendSuccession).GetMethod("ResolveRetirements",BindingFlags.NonPublic|BindingFlags.Static);
        Check(resolve!=null,"Resolution hook is missing.");
        resolve.Invoke(null,new object[]{s,date});
        var link=data.Records.Single();
        Check(link.Legend==legend&&link.Successor==pupil&&link.Recommended,"Incorrect or missing designation.");
        Check(pupil.Titles.Any(t=>t.Id=="legend-successor:0"),"Successor title missing.");
        Check(PlayerSkillRules.Count(pupil)<=PlayerSkillRules.MaxSkills,"Skill limit exceeded.");
        Check(s.Newsroom.Articles.Any(a=>a.Player==pupil&&NewsFeedQuery.Topic(a)==NewsFeedTopic.Events&&NewsFeedQuery.IsImportant(a)),
            "Designation news missing or wrong filter.");
        resolve.Invoke(null,new object[]{s,date});
        Check(data.Records.Count==1,"Designation was duplicated.");

        Check(roster.ReserveRetiredNumber(number),"Test number should be free after retirement.");
        Check(LegendSuccession.InheritNumber(s,link,date)!=null,"Retired number was incorrectly passed down.");
        roster.RetiredNumbers.Remove(number);
        Check(LegendSuccession.InheritNumber(s,link,date)==null&&pupil.JerseyNumber==number&&link.InheritedNumber==number,"Number inheritance failed.");
        Check(LegendSuccession.InheritNumber(s,link,date)!=null,"Duplicate number handover accepted.");
        Check(!roster.CanRetireNumber(number),"Inherited number was still available for retirement.");

        // Synchronize the ordinary club culture just as the live save preparation does.
        s.Clubhouse.CaptureRosters(s,date);
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var restoredLink=LegendSuccession.Data(restored.Career).Records.Single();
        Check(restoredLink.InheritedNumber==number&&restoredLink.Successor.JerseyNumber==number&&
            restored.Career.Retirement(restoredLink.Legend)!=null&&RosterManagement.Players(restored.Roster).Contains(restoredLink.Successor),
            "Save round-trip lost lineage or player identity.");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV41ForTest(s),41);
        Check(LegendSuccession.Data(old.Career).Records.Count==0,"Legacy save migration should not fabricate past appointments.");

        // Test real career split evaluation and preservation after player movement.
        Record(s.League.Current,pupil,0,link.Benchmark+1,link.Benchmark+1,link.Benchmark+1);
        var reviewDate=new DateTime(date.Year+1,12,1);
        LegendSuccession.Advance(s,date,reviewDate);
        Check(link.SurpassedDate==reviewDate&&link.MetExpectations,"Actual club record did not trigger achievement.");
        Check(pupil.Titles.Any(t=>t.Id=="legacy-surpassed:0"),"Record-breaking title missing.");
        int news=s.Newsroom.Articles.Count;
        LegendSuccession.Advance(s,date,reviewDate);
        Check(s.Newsroom.Articles.Count==news,"Record event was duplicated.");
        roster.FirstTeam.Remove(pupil);roster.SecondTeam.Remove(pupil);
        s.League.Clubs[1].Roster.AddToSecondTeam(pupil);
        LegendSuccession.Advance(s,reviewDate,reviewDate.AddDays(1));
        Check(link.DepartureDate!=default&&LegendSuccession.Status(link)=="타 구단 이적","Departure not tracked.");
        Check(LegendSuccession.Chain(s,link).SequenceEqual(new[]{legend,pupil}),"Lineage was lost on transfer.");
        Debug.Log("Baseball Dynasty legend succession smoke test passed.");
    }
}
