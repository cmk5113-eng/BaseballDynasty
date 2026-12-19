using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
public static class BaseballDynastyInternationalSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/International Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();
        if(s.International.Advance(s,new DateTime(2027,11,20),new DateTime(2027,12,1))!="") throw new Exception("off year");
        if(GameSaveStore.Decode(GameSaveStore.Encode(s)).International.History.Count!=0) throw new Exception("international save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV18ForTest(s)).International.History.Count!=0) throw new Exception("international migration");
        Debug.Log("International smoke test passed.");
    }
}
