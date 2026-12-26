#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyKoreanNamePoolSmokeTest
{
    private static void Check(bool ok,string detail)
    {
        if(!ok)throw new InvalidOperationException("Korean name pool: "+detail);
    }

    [MenuItem("Baseball Dynasty/Tests/Korean Name Pool")]
    public static void Run()
    {
        Check(KoreanNamePool.SurnameCount==50&&KoreanNamePool.GivenNameCount==500,"50 surnames and 500 given names");
        var all=new HashSet<string>(Enumerable.Range(0,KoreanNamePool.CombinationCount).Select(KoreanNamePool.NameAt));
        Check(all.Count==25000&&all.All(n=>n.Length==3&&n.All(c=>c>='가'&&c<='힣')),"unique Korean combinations");
        var first=new HashSet<string>();var second=new HashSet<string>();
        var a=new GameRandom(2031);var b=new GameRandom(2031);
        for(int i=0;i<1000;i++)
        {
            var n=KoreanNamePool.NextUnique(a,first);
            Check(n==KoreanNamePool.NextUnique(b,second)&&all.Contains(n),"deterministic separate name stream");
        }
        Check(first.Count==1000,"no duplicate in a large batch");
        var family=new HashSet<string>{"김민재"};
        for(int i=0;i<499;i++)
        {
            string n=KoreanNamePool.NextUnique(a,family,"김");
            Check(n.StartsWith("김",StringComparison.Ordinal)&&n!="김민재","legacy surname and distinct name");
        }
        Check(family.Count==500,"full fixed-surname pool accessible");

        var s=new GameSession();
        var active=new HashSet<string>(s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster)).Select(p=>p.Name));
        var prospects=s.Draft.Prospects.Select(c=>c.Player.Name).ToList();
        Check(prospects.Count==DraftMarket.ProspectCount&&prospects.Distinct().Count()==prospects.Count,"draft cohort unique");
        Check(!prospects.Any(active.Contains),"draft excludes active player names");
        var excluded=new HashSet<string>(active);
        excluded.UnionWith(prospects);
        excluded.UnionWith(s.Tryouts.Candidates.Select(c=>c.Player.Name));
        int before=s.Tryouts.Candidates.Count;
        s.Tryouts.Restock(excluded,s.Calendar.CurrentDate.Year);
        var added=s.Tryouts.Candidates.Skip(before).Select(c=>c.Player.Name).ToList();
        Check(added.Count==14&&added.Distinct().Count()==14&&!added.Any(excluded.Contains),"restock retains full batch without duplicates");
        var previous=new HashSet<string>(s.Staff.Members.Concat(s.Staff.Candidates).Select(p=>p.Name));
        before=s.Staff.Candidates.Count;
        StaffGenerator.FillCandidates(s.Staff,20301201);
        added=s.Staff.Candidates.Skip(before).Select(p=>p.Name).ToList();
        Check(added.Count>0&&added.Distinct().Count()==added.Count&&!added.Any(previous.Contains),"staff generation avoids existing staff");
        Debug.Log("Baseball Dynasty Korean name pool smoke test passed.");
    }
}
#endif
