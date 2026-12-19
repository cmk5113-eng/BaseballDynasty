using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyFanSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Fan Strategy Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();
        if(s.Business.FanSegments().Sum()!=s.FanCount) throw new Exception("fan segments");
        s.Business.FanPolicy=FanStrategy.Digital;
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        if(restored.Business.FanPolicy!=FanStrategy.Digital) throw new Exception("fan policy save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV14ForTest(s)).Business.FanPolicy!=FanStrategy.Balanced) throw new Exception("fan migration");
        Debug.Log("Fan strategy smoke test passed.");
    }
}
