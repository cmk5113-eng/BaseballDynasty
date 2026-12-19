using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyMediaSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Media Rights Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;var b=s.Business;
        if(b.SignMedia(true,date)!=null || b.LocalMediaMonthly(date.Year)!=0 || b.LocalMediaMonthly(date.Year+1)<=0 || b.SignMedia(false,date)==null) throw new Exception("media term");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        if(restored.Business.LocalMediaMonthly(date.Year+1)!=b.LocalMediaMonthly(date.Year+1)) throw new Exception("media save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV15ForTest(s)).Business.MediaRights.Count!=0) throw new Exception("media migration");
        Debug.Log("Media rights smoke test passed.");
    }
}
