using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyVenueSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Venue Smoke Test")]
    public static void Run()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate;var f=s.Facilities;
        int before=f.StadiumCapacityAt(date);
        if(f.StartVenue(s.HomeCity,s.HomeCity,date)!=null || f.StadiumCapacityAt(date)!=before || f.StadiumCapacityAt(date.AddYears(2))<=before) throw new Exception("venue completion");
        if(f.StartVenue(s.HomeCity,s.HomeCity,date)==null) throw new Exception("duplicate venue");
        if(GameSaveStore.Decode(GameSaveStore.Encode(s)).Facilities.Venues.Count!=1) throw new Exception("venue save");
        if(GameSaveStore.Decode(GameSaveStore.EncodeV16ForTest(s)).Facilities.Venues.Count!=0) throw new Exception("venue migration");
        Debug.Log("Venue smoke test passed.");
    }
}
