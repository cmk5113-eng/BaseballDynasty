#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDraftCombineSmokeTest
{
    private static void Check(bool ok,string description)
    {
        if(!ok)throw new InvalidOperationException("Draft combine: "+description);
    }
    private static string Signature(DraftCombineReport r) =>
        r.Year+"|"+r.Body+"|"+r.Running+"|"+r.Strength+"|"+r.Throwing+"|"+r.PreviousSeason+"|"+r.Anecdote;

    [MenuItem("Baseball Dynasty/Tests/Draft Combine")]
    public static void Run()
    {
        var s=new GameSession();var draft=s.Draft;
        var c=draft.Prospects.First();var p=c.Player;
        Check(draft.Prospects.Count==200&&draft.Prospects.All(x=>x.Combine!=null),"complete combine cohort");
        Check(draft.Prospects.Select(x=>x.Combine.HundredSeconds).Distinct().Count()>30,"varied running records");
        Check(draft.Prospects.Select(x=>x.Combine.Anecdote).Distinct().Count()>4,"varied anecdotes");
        foreach(var prospect in draft.Prospects)
        {
            var r=prospect.Combine;
            Check(r.Year==draft.ClassYear-1&&r.HeightCm>=166&&r.HeightCm<=199&&r.WeightKg>=56&&r.WeightKg<=112,"dated body metrics");
            Check(r.HundredSeconds>=10.65f&&r.HundredSeconds<=14.5f&&r.ThirtySeconds>=3.85f&&r.ThirtySeconds<=5.35f,"running range");
            Check(r.RunUpThrowKmh>=r.StandingThrowKmh&&r.BenchKg>0&&r.GripKg>0,"strength and distinct throws");
            Check(prospect.Player.IsPitcher?r.MaxPitchKmh>0&&r.MaxExitKmh==0:r.MaxExitKmh>0&&r.MaxPitchKmh==0,"role-specific ball speed");
            if(prospect.Player.PrimaryPosition=="C")Check(r.CatcherPopSeconds>0&&r.PositionThrowKmh>0,"catcher pop and throw");
            Check(draft.StarRating(prospect,100).Potential==0&&ScoutingStars.Get(s,prospect.Player).Potential==0,"potential withheld");
        }
        string snapshot=Signature(c.Combine);int potential=p.PotentialOverall,growth=p.Growth;
        p.PotentialOverall=potential==98?52:98;p.Growth=growth==96?35:96;
        Check(snapshot==Signature(DraftCombine.Generate(c,c.Combine.Year)),"measurements independent of hidden ceiling and growth");
        p.PotentialOverall=potential;p.Growth=growth;
        var ai=typeof(DraftMarket).GetMethod("SelectAI",BindingFlags.Instance|BindingFlags.NonPublic);
        Check(ai!=null,"AI selection method");
        var original=(DraftProspect)ai.Invoke(draft,new object[]{null,80,true});
        var originalPot=draft.Prospects.Select(x=>x.Player.PotentialOverall).ToArray();
        for(int i=0;i<draft.Prospects.Count;i++)draft.Prospects[i].Player.PotentialOverall=i%2==0?99:35;
        Check(ReferenceEquals(original,ai.Invoke(draft,new object[]{null,80,true})),"AI does not use hidden potential");
        for(int i=0;i<draft.Prospects.Count;i++)draft.Prospects[i].Player.PotentialOverall=originalPot[i];

        // A cached pre-change professional-style scout report must not reveal an
        // unsigned prospect's ceiling even before the migration sanitizes it.
        s.Scouting.Reports.Add(new ScoutReport{Player=p,Date=s.Calendar.CurrentDate,Current="A",Potential="S",
            Traits="성장성: 강점 추정",Depth=2,Seed=c.ScoutSeed});
        Check(ScoutingStars.Get(s,p).Potential==0,"cached report bypass blocked");
        Check(draft.RemainingClassReport(80).Contains("현재 기량 추정")&&!draft.RemainingClassReport(80).Contains("잠재력 추정"),
            "class analysis no future rating distribution");
        float cash=s.Finance.CashEok;
        Check(s.Scouting.Observe(s,p)==null&&c.ObservationLevel==1,"search shares draft observation");
        Check(draft.Observe(c)==null&&c.ObservationLevel==2,"second observation");
        Check(s.Scouting.Observe(s,p)!=null&&s.Scouting.Reports.Count==1,"no third observation or hidden report");
        Check(Math.Abs(cash-s.Finance.CashEok-2*draft.ObservationPriceEok)<.002f,"observation charges");
        Check(snapshot==Signature(c.Combine),"observations do not reroll measurements");

        var loaded=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var restored=loaded.Draft.Prospects.Single(x=>x.ScoutSeed==c.ScoutSeed);
        Check(Signature(restored.Combine)==snapshot&&restored.ObservationLevel==2&&ScoutingStars.Get(loaded,restored.Player).Potential==0,
            "v43 snapshot and hidden status restored");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV42ForTest(s),42);
        var migrated=legacy.Draft.Prospects.Single(x=>x.ScoutSeed==c.ScoutSeed);
        Check(Signature(migrated.Combine)==snapshot&&migrated.PublicRank==c.PublicRank&&migrated.AmateurStats==c.AmateurStats,
            "legacy generation preserves public ranking and existing stats");
        Check(legacy.Scouting.Latest(migrated.Player).Potential=="비공개"&&
            ScoutingStars.Get(legacy,migrated.Player).Potential==0,"legacy reports redacted");

        // Remove the intentionally injected legacy fixture from the live game;
        // after signing, the normal professional estimator must be used.
        s.Scouting.Reports.Clear();
        // Guarantee the own pick occurs before any rival can remove the fixture.
        draft.ApplyLeagueOrder(draft.Order.OrderBy(x=>x==null?0:1).ToList());
        var eventDate=DraftMarket.EventDate(draft.ClassYear-1);
        draft.Start(eventDate);
        Check(draft.IsOwnTurn&&draft.SelectOwn(c)==null,"own selection");
        var pick=draft.History.Single(x=>x.Prospect==c);
        Check(pick.Status==DraftPickStatus.Pending&&draft.UncontractedProspect(p)==c&&ScoutingStars.Get(s,p).Potential==0,
            "still hidden after selection, before signing");
        Check(s.Scouting.Targets(s,2).Any(t=>t.Player==p),"pending player searchable");
        if(DraftMarket.DomesticCount(s.Roster)>=DraftMarket.DomesticRosterLimit)
        {
            var excess=s.Roster.SecondTeam.First(x=>!x.IsForeignPlayer);
            s.Roster.SecondTeam.Remove(excess);
        }
        Check(draft.ReviewContract(pick,pick.AskingBonusEok,50,eventDate)==null,"fixture contract is valid");
        Check(draft.SignOwn(pick,pick.AskingBonusEok,50,eventDate)==null,"contract signs");
        Check(draft.UncontractedProspect(p)==null&&ScoutingStars.Get(s,p).Potential>0,"normal professional estimate after signing");
        p.Contact+=3;p.Velocity+=3;p.Age++;
        Check(Signature(c.Combine)==snapshot,"original measurements immutable as player develops");
        Debug.Log("Baseball Dynasty draft combine smoke test passed.");
    }
}
#endif
