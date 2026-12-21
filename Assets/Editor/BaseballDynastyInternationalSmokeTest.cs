using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
public static class BaseballDynastyInternationalSmokeTest
{
    private static void Require(bool condition,string message)
    {
        if(!condition)throw new Exception(message);
    }
    [MenuItem("Baseball Dynasty/Tests/International Smoke Test")]
    public static void Run()
    {
        var kinds=new[]{InternationalKind.Premier12,InternationalKind.Olympics,InternationalKind.WBC,InternationalKind.AsianGames};
        var months=new[]{11,7,3,7};
        for(int year=2027;year<=2042;year++)
        {
            int index=(year-2027)%4;
            Require(InternationalData.KindForYear(year)==kinds[index],"tournament cycle");
            var date=InternationalData.EventDate(year).Value;
            Require(date.Month==months[index],"tournament month");
            Require(new SeasonCalendar(year).GetSchedule(year).Count(x=>x.Date==date&&x.Title.Contains(InternationalData.Name(kinds[index])))==1,"calendar milestone");
        }
        Require(!InternationalData.EventDate(2026).HasValue,"before start");
        Require(InternationalData.RewardPoints(InternationalKind.WBC,1)==60&&InternationalData.RewardPoints(InternationalKind.WBC,8)==20&&InternationalData.RewardPoints(InternationalKind.WBC,9)==10,"WBC awards");
        Require(InternationalData.RewardPoints(InternationalKind.Premier12,1)==50&&InternationalData.RewardPoints(InternationalKind.Premier12,4)==20,"Premier12 awards");
        Require(InternationalData.RewardPoints(InternationalKind.Olympics,3)==30&&InternationalData.RewardPoints(InternationalKind.Olympics,2)==40,"Olympic awards");
        Require(InternationalData.RewardPoints(InternationalKind.AsianGames,1)==25&&InternationalData.RewardPoints(InternationalKind.AsianGames,3)==10,"Asian Games awards");
        Require(InternationalData.MedalEligible(InternationalKind.AsianGames,3)&&!InternationalData.MedalEligible(InternationalKind.AsianGames,4),"Asian Games exemption");
        Require(InternationalData.MedalEligible(InternationalKind.Olympics,1)&&!InternationalData.MedalEligible(InternationalKind.Olympics,2),"Olympic exemption");
        Require(!InternationalData.MedalEligible(InternationalKind.WBC,1)&&!InternationalData.MedalEligible(InternationalKind.Premier12,1),"no exemption");
        var s=new GameSession();
        Require(s.International.Advance(s,new DateTime(2027,3,1),new DateTime(2027,4,1))=="","off date");
        var players=s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster)).Where(p=>!p.IsForeignPlayer&&!p.Retired).Distinct().ToList();
        Require(players.Count>26,"roster population");
        for(int i=0;i<players.Count;i++) {players[i].Age=i%2==0?22:29;players[i].MilitaryState=MilitaryDuty.Waiting;}
        var youth=InternationalData.SelectRoster(s,InternationalKind.Olympics,new DateTime(2028,7,15),null);
        Require(youth.Count<=26&&youth.Count(x=>x.Wildcard)==3&&youth.Where(x=>!x.Wildcard).All(x=>x.AgeAtSelection<=23),"youth / wildcard roster");
        var p=players[0];p.MilitaryState=MilitaryDuty.Waiting;p.NationalFAPoints=0;
        var selected=new NationalSelection{Player=p};
        InternationalData.AwardSelection(selected,InternationalKind.AsianGames,3,new DateTime(2030,7,15));
        Require(selected.ExemptionGranted&&p.MilitaryState==MilitaryDuty.Exempt&&p.NationalFAPoints==0,"new exemption excludes FA award");
        var second=new NationalSelection{Player=p};
        InternationalData.AwardSelection(second,InternationalKind.WBC,1,new DateTime(2033,3,10));
        Require(!second.ExemptionGranted&&p.NationalFAPoints==60,"previously exempt gets award");
        p.RegistrationSeason=2033;p.RegistrationDays=120;p.ServiceCarryDays=0;int previous=p.ServiceSeasons;
        RosterManagement.CreditRegistrationSeason(p,2033);
        Require(p.ServiceSeasons==previous+1&&p.NationalFAPoints==35&&p.ServiceCarryDays==0,"consume only FA shortage");
        p.RegistrationDays=145;
        RosterManagement.CreditRegistrationSeason(p,2034);
        Require(p.ServiceSeasons==previous+2&&p.NationalFAPoints==35,"full year preserves FA bank");

        var actual=new GameSession();
        foreach(int year in new[]{2027,2028,2029,2030})
        {
            var date=InternationalData.EventDate(year).Value;
            actual.International.Advance(actual,date.AddDays(-1),date);
            var t=actual.International.History.Last();
            Require(t.Year==year&&t.FinalOrder.Length==InternationalData.NationsFor(t.Kind).Length&&t.FinalOrder.Distinct().Count()==t.FinalOrder.Length,"complete bracket");
            Require(t.Rank==Array.IndexOf(t.FinalOrder,0)+1,"rank");
            Require(actual.International.Advance(actual,date.AddDays(-1),date)=="","one event per year");
        }
        var save=new GameSession();
        var own=RosterManagement.Players(save.League.Clubs[0].Roster).First(x=>!x.IsForeignPlayer);
        own.NationalFAPoints=40;
        var fixture=new InternationalTournament{Year=2027,Rank=2,Date=new DateTime(2027,11,25),Kind=InternationalKind.Premier12,FinalOrder=new[]{1,0,2,3}};
        fixture.Roster.Add(new NationalSelection{Player=own,Name=own.Name,ClubId=0,AgeAtSelection=own.Age,FAPoints=30});
        save.International.History.Add(fixture);
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(save)).International.History.Single();
        Require(restored.Kind==InternationalKind.Premier12&&restored.FinalOrder[1]==0&&restored.Roster[0].FAPoints==30&&restored.Roster[0].Player.NationalFAPoints==40,"international save");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV27ForTest(save)).International.History.Single();
        Require(legacy.Kind==InternationalKind.Legacy&&legacy.Roster[0].FAPoints==0&&legacy.Roster[0].Player.NationalFAPoints==0,"v27 migration");
        Require(GameSaveStore.Decode(GameSaveStore.EncodeV18ForTest(save)).International.History.Count==0,"v18 migration");
        Debug.Log("International smoke test passed.");
    }
}
