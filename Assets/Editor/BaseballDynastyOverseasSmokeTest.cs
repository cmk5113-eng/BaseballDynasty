using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
public static class BaseballDynastyOverseasSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Overseas Scouting Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();var m=s.ForeignMarket;int count=m.Candidates.Count;
        if(m.Dispatch(s,OverseasRegion.EastAsia)!=null || m.Candidates.Count<=count || m.Dispatch(s,OverseasRegion.EastAsia)==null) throw new Exception("dispatch");
        if(GameSaveStore.Decode(GameSaveStore.Encode(s)).ForeignMarket.Missions.Count!=1) throw new Exception("mission save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV17ForTest(s)).ForeignMarket.Missions.Count!=0) throw new Exception("mission migration");
        Debug.Log("Overseas smoke test passed.");
    }
}
