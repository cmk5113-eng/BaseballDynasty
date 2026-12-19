using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
public static class BaseballDynastyRivalrySmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Rivalry Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;
        var r=RivalryData.Summary(s.League,0,1,date);
        if(r.Games!=0||r.Intensity!=0||RivalryData.DemandBonus(s.League,0,1,date)!=0)throw new Exception("initial rivalry");
        Debug.Log("Rivalry smoke test passed.");
    }
}
