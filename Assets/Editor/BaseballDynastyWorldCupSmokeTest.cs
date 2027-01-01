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
        var loaded=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(loaded.WorldCup.History.Count==25&&loaded.WorldCup.History[0].Champion==first.Champion,"v62 round trip");
        Check(loaded.WorldCup.History[0].Series[0].Games.Count==first.Series[0].Games.Count,"score round trip");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV61ForTest(s),61);
        Check(legacy.WorldCup!=null&&legacy.WorldCup.History.Count==0&&legacy.WorldCup.Rankings.Count==12,"legacy v61 migration");
        Debug.Log("Baseball Dynasty WCC smoke test passed.");
    }
}
#endif
