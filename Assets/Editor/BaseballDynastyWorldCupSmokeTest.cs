#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyWorldCupSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/World Champions Cup Smoke Test")]
    public static void Run()
    {
        void Check(bool ok, string message) { if(!ok)throw new InvalidOperationException("WCC: "+message); }
        var s=new GameSession();
        var cup=s.WorldCup;
        Check(cup.Ordered().Take(4).Select(x=>x.Code).SequenceEqual(new[]{"US","MX","TW","JP"}),"first automatic qualifiers");
        for(int year=2027;year<=2126;year++)
        {
            var calendar=s.Calendar.GetSchedule(year);
            Check(calendar.Count(x=>x.Phase==SeasonPhase.WorldCup)==(WorldChampionsCup.IsCupYear(year)?1:0),"calendar cadence "+year);
            Check(calendar.Count(x=>x.Date==WorldChampionsCup.EventDate(year))==(WorldChampionsCup.IsCupYear(year)?1:0),"calendar date collision "+year);
        }
        var domestic=new WorldCupEntry { Code="KR",ClubName=s.ClubName,DomesticClubId=0,Batting=75,Fielding=75,Bullpen=75,
            Starters=new List<float>{80,77,75,73} };
        WorldCupEdition Verify(WorldChampionsCup c,int year)
        {
            var ranked=c.Ordered();
            var e=c.RunEdition(year,domestic);
            Check(e.Entries.Count==12&&e.Entries.Select(x=>x.Code).Distinct().Count()==12,"12 unique entries");
            Check(OverseasData.MajorClubs.Contains(e.Entry("US").ClubName)&&OverseasData.JapanClubs.Contains(e.Entry("JP").ClubName),"use shared overseas club identities");
            Check(e.Entries.All(x=>x.OverseasPlayers!=null),"participant snapshot collection");
            Check(e.Series.Count==11&&e.Series.Take(4).All(x=>x.Stage=="플레이오프")&&e.Series.Skip(4).Take(4).All(x=>x.Stage=="8강")&&e.Series.Skip(8).Take(2).All(x=>x.Stage=="4강")&&e.Series.Last().Stage=="결승","bracket shape");
            Check(e.Series.Take(4).SelectMany(x=>new[]{x.A,x.B}).OrderBy(x=>x).SequenceEqual(ranked.Skip(4).Select(r=>r.Code).OrderBy(x=>x)),"playoffs use ranks 5-12");
            Check(e.Series.Skip(4).Take(4).SelectMany(x=>new[]{x.A,x.B}).OrderBy(x=>x).SequenceEqual(ranked.Take(4).Select(x=>x.Code).Concat(e.Series.Take(4).Select(x=>x.Winner)).OrderBy(x=>x)),"quarter finalists");
            Check(e.Series.Skip(8).Take(2).SelectMany(x=>new[]{x.A,x.B}).OrderBy(x=>x).SequenceEqual(e.Series.Skip(4).Take(4).Select(x=>x.Winner).OrderBy(x=>x)),"semi finalists");
            Check(new[]{e.Series.Last().A,e.Series.Last().B}.OrderBy(x=>x).SequenceEqual(e.Series.Skip(8).Take(2).Select(x=>x.Winner).OrderBy(x=>x)),"finalists");
            Check(e.Champion==e.Series.Last().Winner&&e.RunnerUp!=e.Champion,"champion");
            foreach(var series in e.Series)
            {
                int wins=series.Stage=="결승"?3:2;
                Check(series.Games.All(g=>g.A!=g.B&&g.A>=0&&g.B>=0),"valid scores");
                Check(series.WinsA==series.Games.Count(g=>g.A>g.B)&&series.WinsB==series.Games.Count(g=>g.A<g.B)&&Math.Max(series.WinsA,series.WinsB)==wins&&series.Games.Count<=wins*2-1,"series wins");
            }
            Check(ReferenceEquals(e,c.RunEdition(year,domestic)),"idempotent record");
            return e;
        }
        var first=Verify(cup,2030);
        Check(first.Series.Take(4).Select(x=>x.A+"/"+x.B).SequenceEqual(new[]{"KR/AU","VE/CU","PR/DO","IT/IL"}),"initial regional playoff pairing");
        var deterministic=Verify(new WorldChampionsCup(),2030);
        Check(first.Series.SelectMany(x=>x.Games.Select(g=>g.A+":"+g.B)).SequenceEqual(deterministic.Series.SelectMany(x=>x.Games.Select(g=>g.A+":"+g.B))),"deterministic score");
        for(int year=2034;year<=2126;year+=4) Verify(cup,year);
        Check(cup.History.Count==25,"100-year edition count");
        Check(Math.Abs(cup.Rankings.Sum(x=>x.Points)-new WorldChampionsCup().Rankings.Sum(x=>x.Points))<.00001,"rating points conserved");
        Check(cup.Ordered().Any(r=>Math.Abs(r.Points-new WorldChampionsCup().Rankings.First(t=>t.Code==r.Code).Points)>1),"rating evolves");
        // Separately exercise the production foreign strength provider on active,
        // detached overseas contracts rather than adding fake players to a domestic roster.
        var linkSession=new GameSession();
        Check(OverseasData.MajorClubs.Count==10&&OverseasData.JapanClubs.Count==6,"shared club pool");
        string us=first.Entry("US").ClubName,jp=first.Entry("JP").ClubName;
        var emptyUS=WorldChampionsCup.PreviewSharedClub(linkSession,"US",us,2030);
        var emptyJP=WorldChampionsCup.PreviewSharedClub(linkSession,"JP",jp,2030);
        OverseasCase Add(string name,string pos,string club,OverseasLeague league,MajorSeasonOutcome? outcome=null,int origin=0)
        {
            bool pitch=pos=="SP"||pos=="RP"||pos=="CP";
            var player=new PlayerData { Name=name,PrimaryPosition=pos,Type=pitch?PlayerType.Pitcher:PlayerType.Batter,
                Age=27,Contact=99,Power=99,Discipline=99,Athleticism=99,Stuff=99,Control=99,Velocity=99,Stamina=99,
                Clutch=99,ContractYears=0 };
            var c=new OverseasCase { Player=player,OriginClubId=origin,Offseason=2028,LastAgedSeason=2029,
                Status=OverseasStatus.Abroad,Resolved=new DateTime(2028,12,12),ContractEnd=new DateTime(2032,12,1),
                Accepted=new OverseasOffer{Club=club,League=league},Merit=99 };
            if(outcome.HasValue)c.MajorSeasons.Add(new OverseasSeasonResult { Season=2029,Outcome=outcome.Value });
            linkSession.Overseas.Cases.Add(c);return c;
        }
        var star=Add("WCC 스타","SS",us,OverseasLeague.Major,MajorSeasonOutcome.Star);
        Add("WCC 선발","SP",us,OverseasLeague.Major,MajorSeasonOutcome.Regular);
        Add("WCC 불펜","RP",us,OverseasLeague.Minor,MajorSeasonOutcome.Regular);
        Add("WCC 마이너","1B",us,OverseasLeague.Minor,MajorSeasonOutcome.MinorOnly);
        Add("WCC 콜업","2B",us,OverseasLeague.Major,MajorSeasonOutcome.BriefCallUp);
        Add("WCC 복귀대기","CF",us,OverseasLeague.Major,MajorSeasonOutcome.Star).Status=OverseasStatus.AwaitingReturn;
        var incoming=Add("WCC 다음시즌","3B",us,OverseasLeague.Major);
        incoming.Offseason=2030;incoming.Resolved=new DateTime(2030,11,25);
        Add("WCC 계약만료","LF",us,OverseasLeague.Major,MajorSeasonOutcome.Star).ContractEnd=new DateTime(2030,11,1);
        Add("WCC 은퇴","RF",us,OverseasLeague.Major,MajorSeasonOutcome.Star).Player.Retired=true;
        string otherClub=OverseasData.MajorClubs.First(x=>x!=us);
        Add("WCC 다른구단","C",otherClub,OverseasLeague.Major,MajorSeasonOutcome.Regular,1);
        Add("WCC 일본","CF",jp,OverseasLeague.Japan);
        var boosted=WorldChampionsCup.PreviewSharedClub(linkSession,"US",us,2030);
        var japan=WorldChampionsCup.PreviewSharedClub(linkSession,"JP",jp,2030);
        Check(boosted.OverseasPlayers.Select(p=>p.Name).OrderBy(x=>x).SequenceEqual(new[]{"WCC 스타","WCC 선발","WCC 불펜"}.OrderBy(x=>x)),"eligible active overseas players only, including promoted minor");
        Check(boosted.Batting>emptyUS.Batting&&boosted.Starters.Sum()>emptyUS.Starters.Sum()&&boosted.Bullpen>emptyUS.Bullpen,"actual players strengthen batting, rotation and bullpen");
        Check(japan.OverseasPlayers.Count==1&&japan.Batting>emptyJP.Batting,"Japanese signing strengthens its club");
        var integrated=new WorldChampionsCup().RunEdition(2030,domestic,linkSession);
        Check(integrated.Entry("US").ClubName==us&&integrated.Entry("US").OverseasPlayers.Count==3,"production selection and roster integration");
        Check(integrated.Entry("JP").ClubName==jp&&integrated.Entry("JP").OverseasPlayers.Count==1,"Japanese champion integration");
        Check(star.Player.Contact==99&&star.MajorSeasons.Count==1&&star.Status==OverseasStatus.Abroad,"WCC does not mutate overseas players or seasons");
        var reunionFixture=new WorldCupEdition { Year=2030, Entries=new List<WorldCupEntry>{domestic,boosted} };
        var duel=new WorldCupSeries { A="KR",B="US",Stage="8강",Winner="KR" };
        var historicalStar=boosted.OverseasPlayers.First(x=>x.Name=="WCC 스타");
        Check(reunionFixture.ReunionSeries(boosted,historicalStar)==null,"no reunion without an actual matchup");
        reunionFixture.Series.Add(duel);
        Check(reunionFixture.ReunionSeries(boosted,historicalStar)==duel,"actual former-club reunion");
        domestic.DomesticClubId=3;
        Check(reunionFixture.ReunionSeries(boosted,historicalStar)==null,"another Korean club is not a reunion");
        domestic.DomesticClubId=0;
        star.Player.Name="WCC 개명";
        Check(historicalStar.Name=="WCC 스타","immutable historical player name");
        first.Entry("US").OverseasPlayers.AddRange(boosted.OverseasPlayers);
        var loaded=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(loaded.WorldCup.History.Count==25&&loaded.WorldCup.History[0].Champion==first.Champion,"v63 round trip");
        Check(loaded.WorldCup.History[0].Series[0].Games.Count==first.Series[0].Games.Count,"score round trip");
        Check(loaded.WorldCup.History[0].Entry("US").OverseasPlayers.Count==3&&loaded.WorldCup.History[0].Entry("US").OverseasPlayers.Any(p=>p.Name=="WCC 스타"&&p.OriginClubId==0&&p.BattingDelta>0),"v63 historical overseas player round trip");
        var oldCup=GameSaveStore.Decode(GameSaveStore.EncodeV62ForTest(s),62);
        Check(oldCup.WorldCup.History.Count==25&&oldCup.WorldCup.History[0].Entry("US").ClubName==us&&oldCup.WorldCup.History[0].Entry("US").OverseasPlayers.Count==0,"v62 migration preserves tournament history");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV61ForTest(s),61);
        Check(legacy.WorldCup!=null&&legacy.WorldCup.History.Count==0&&legacy.WorldCup.Rankings.Count==12,"legacy v61 migration");
        Debug.Log("Baseball Dynasty WCC smoke test passed.");
    }
}
#endif
