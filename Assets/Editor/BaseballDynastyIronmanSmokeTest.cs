#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyIronmanSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/50-Year Ironman Smoke Test")]
    public static void Run()
    {
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException("Ironman: "+message);}
        var normal=new GameSession();
        var iron=new GameSession { IronmanRunId=Guid.NewGuid().ToString("N") };
        var end=new DateTime(2077,1,1);
        Check(DynastyEnding.SeasonCount(normal)==100&&DynastyEnding.EndDateFor(normal)==new DateTime(2127,1,1),"normal campaign unchanged");
        Check(DynastyEnding.SeasonCount(iron)==50&&DynastyEnding.LastYearFor(iron)==2076&&DynastyEnding.EndDateFor(iron)==end,"50 seasons inclusive");
        Check(DynastyEnding.ClampTarget(iron,end.AddYears(50))==end&&DynastyEnding.ClampTarget(iron,end.AddDays(-1))==end.AddDays(-1),"ironman target cap");
        var another=GameSaveStore.Decode(GameSaveStore.EncodeV63ForTest(normal),63);
        Check(!another.IsIronman&&another.IronmanRevision==0,"legacy v63 starts ordinary");
        string dir=Path.Combine(Path.GetTempPath(),"BaseballDynastyIronman-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string live=Path.Combine(dir,"ironman.bdsv");
        int slot=GameSaveStore.IronmanSlot;
        try
        {
            Check(GameSaveStore.TrySaveForTest(dir,0,normal,out var error),"ordinary checkpoint: "+error);
            string ordinary=Path.Combine(dir,"auto.bdsv");
            byte[] ordinaryBytes=File.ReadAllBytes(ordinary);
            Check(!GameSaveStore.TrySaveForTest(dir,1,iron,out _)&&!File.Exists(Path.Combine(dir,"slot1.bdsv")),"ironman cannot use manual slots");
            Check(!GameSaveStore.TrySaveForTest(dir,0,iron,out _)&&File.ReadAllBytes(ordinary).SequenceEqual(ordinaryBytes),"ironman cannot replace ordinary auto");
            Check(!GameSaveStore.TrySaveForTest(dir,slot,normal,out _),"ordinary cannot use ironman slot");
            Check(!GameSaveStore.TrySaveForTest(dir,slot,iron,out _),"new run requires explicit start");
            Check(GameSaveStore.TryStartIronmanForTest(dir,iron,out error)&&iron.IronmanRevision==1&&File.Exists(live),"first checkpoint: "+error);
            byte[] first=File.ReadAllBytes(live);
            var stale=GameSaveStore.Decode(GameSaveStore.Encode(iron));
            iron.OwnerName="철인 구단주";
            Check(GameSaveStore.TrySaveForTest(dir,slot,iron,out error)&&iron.IronmanRevision==2,"second checkpoint: "+error);
            Check(!File.Exists(live+".bak")&&!File.Exists(live+".replace-pending"),"single current checkpoint only");
            Check(!GameSaveStore.TrySaveForTest(dir,slot,stale,out _)&&stale.IronmanRevision==1,"same-date stale revision rejected");
            byte[] second=File.ReadAllBytes(live);
            File.WriteAllBytes(live,first);
            Check(!GameSaveStore.TrySaveForTest(dir,slot,iron,out _)&&iron.IronmanRevision==2,"externally replaced checkpoint rejected by active session");
            File.WriteAllBytes(live,second);
            Check(GameSaveStore.TryLoadForTest(dir,slot,false,out var resumed,out error)&&resumed.IsIronman&&resumed.IronmanRunId==iron.IronmanRunId&&
                resumed.IronmanRevision==2&&resumed.OwnerName=="철인 구단주","resume current: "+error);
            File.WriteAllBytes(live+".bak",first);
            Check(!GameSaveStore.TryLoadForTest(dir,slot,true,out _,out _),"even a physically present backup is not selectable");
            File.Delete(live+".bak");
            File.Copy(live,Path.Combine(dir,"slot1.bdsv"));
            Check(!GameSaveStore.TryLoadForTest(dir,1,false,out _,out _),"ironman cannot be imported as an ordinary slot");
            File.Delete(Path.Combine(dir,"slot1.bdsv"));
            // A fallback platform may be interrupted between the old and new rename.
            File.Move(live,live+".replace-pending");
            Check(GameSaveStore.TryLoadForTest(dir,slot,false,out resumed,out error)&&resumed.IronmanRevision==2&&File.Exists(live),"recover interrupted commit: "+error);
            File.WriteAllBytes(live+".replace-pending",first);
            Check(GameSaveStore.TryLoadForTest(dir,slot,false,out resumed,out error)&&resumed.IronmanRevision==2&&!File.Exists(live+".replace-pending"),"never prefer previous file over committed file");
            var replacement=new GameSession { IronmanRunId=Guid.NewGuid().ToString("N") };
            Check(GameSaveStore.TryStartIronmanForTest(dir,replacement,out error),"explicit fresh run: "+error);
            Check(!GameSaveStore.TrySaveForTest(dir,slot,resumed,out _),"old run cannot overwrite replacement");
            Check(GameSaveStore.TryLoadForTest(dir,slot,false,out var fresh,out error)&&fresh.IronmanRunId==replacement.IronmanRunId,"resume replacement: "+error);
            Check(File.ReadAllBytes(ordinary).SequenceEqual(ordinaryBytes),"ordinary slot unchanged");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}

        // Isolated boundary fixture: no need to simulate 50 seasons to check ending.
        iron.Finance.Reports.Add(new MonthlyFinanceReport { Year=2076,Month=12,Attendance=100,NetIncomeEok=2f });
        iron.Finance.Reports.Add(new MonthlyFinanceReport { Year=2077,Month=1,Attendance=9999,NetIncomeEok=100f });
        var legacy=DynastyEnding.Summarize(iron);
        Check(legacy.Attendance==100&&legacy.NetIncomeEok==2,"ending aggregate excludes the 51st season");
        while(iron.Calendar.CurrentDate<end.AddDays(-1))iron.Calendar.AdvanceOneDay();
        Check(!DynastyEnding.IsComplete(iron)&&SeasonTurnRunner.NextGameTurnDate(iron)==end&&SeasonTurnRunner.NextQuickStep(iron,end.AddYears(1))==end,"last turn is capped");
        iron.Calendar.AdvanceOneDay();
        Check(DynastyEnding.IsComplete(iron)&&SeasonTurnRunner.NextGameTurnDate(iron)==end,"finish after season 50");
        bool blocked=false;
        try{SeasonTurnRunner.Advance(iron,end.AddDays(1));}catch(InvalidOperationException){blocked=true;}
        Check(blocked&&iron.Calendar.CurrentDate==end&&iron.League.Seasons.Count==1,"no 51st season");
        Debug.Log("Baseball Dynasty 50-year Ironman smoke test passed.");
    }
}
#endif
