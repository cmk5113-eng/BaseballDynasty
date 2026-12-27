#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDevelopmentSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Development Smoke Test")]
    public static void Run()
    {
        var s = new GameSession(); var roster = s.RosterManagement; var d = roster.Development;
        var p = RosterManagement.Players(s.Roster).First(); var date = s.Calendar.CurrentDate;
        Check(d.Set(roster, p, TrainingIntensity.Intensive, date) == null, "request");
        p.TrainingFatigue = 80f;
        Check(d.Effective(p) == TrainingIntensity.Recovery, "safety override");
        p.TrainingFatigue = 10f;
        Check(d.Effective(p) == TrainingIntensity.Intensive, "intensity");
        Check(DevelopmentData.GrowthFactor(TrainingIntensity.Intensive) > 1f && DevelopmentData.LoadDelta(TrainingIntensity.Recovery) < 0f, "effects");
        d.Record(p, date, date.AddDays(1), 1, d.Effective(p), p.GetVisibleSummary());
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var rp = RosterManagement.Players(restored.Roster).First();
        Check(restored.RosterManagement.Development.Requested(rp) == TrainingIntensity.Intensive && restored.RosterManagement.Development.Reports.Count == 1, "round trip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV9ForTest(s), 9);
        Check(legacy.RosterManagement.Development.Programs.Count == 0, "legacy");
        VerifyFieldingTraining();
        Debug.Log("Development smoke test passed.");
    }
    private static void VerifyFieldingTraining()
    {
        var s=new GameSession();var roster=s.RosterManagement;var date=s.Calendar.CurrentDate;
        var p=RosterManagement.Players(s.Roster).First(x=>!x.IsPitcher);
        p.PrimaryPosition="LF";p.PositionSkills.Clear();p.PositionSkills.Add("LF A");
        p.Age=22;p.Growth=80;p.Adaptability=80;p.TrainingFatigue=0;p.ContractYears=2;p.DraftEntrySeason=0;
        Check(roster.SetFieldingTraining(p,"CF",date)==null&&FieldingAptitude.Grade(p,"CF")==3,"start compatible position training");
        FieldingAptitude.Advance(p,1f,75);
        int progress=FieldingAptitude.ProgressPercent(p,"CF");
        Check(progress>0&&FieldingAptitude.Grade(p,"CF")==3,"partial training progress");
        FieldingAptitude.Advance(p,0f,75);
        p.TrainingFatigue=80f;FieldingAptitude.Advance(p,1f,75);
        Check(FieldingAptitude.ProgressPercent(p,"CF")==progress,"no injured/zero-day or high-fatigue progress");
        p.TrainingFatigue=0;
        Check(roster.SetFieldingTraining(p,"RF",date)==null&&roster.SetFieldingTraining(p,"CF",date)==null&&
            FieldingAptitude.ProgressPercent(p,"CF")==progress,"switch retains progress");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        var saved=RosterManagement.Players(restored.Roster).First(x=>x.Name==p.Name&&x.JerseyNumber==p.JerseyNumber);
        Check(saved.FieldingTrainingPosition=="CF"&&FieldingAptitude.ProgressPercent(saved,"CF")==progress,"round-trip position plan and progress");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV44ForTest(s),44);
        var old=RosterManagement.Players(legacy.Roster).First(x=>x.Name==p.Name&&x.JerseyNumber==p.JerseyNumber);
        Check(old.FieldingTrainingPosition==null&&FieldingAptitude.Grade(old,"CF")==3,"v44 save remains compatible");
        FieldingAptitude.Advance(p,3f,75);
        Check(FieldingAptitude.Grade(p,"CF")>=4&&!FieldingAptitude.Derived(p,"CF"),"training earns explicit fielding grade");
        Check(roster.SetFieldingTraining(p,"C",date)==null,"learn unrelated position");
        FieldingAptitude.Advance(p,2f,75);
        Check(FieldingAptitude.Grade(p,"C")>=1&&FieldingAptitude.Grade(p,"C")<5,"catcher takes longer than related positions");
        int before=FieldingAptitude.Grade(p,"C");
        Check(roster.SetFieldingTraining(p,null,date)==null,"stop plan");
        FieldingAptitude.Advance(p,12f,75);
        Check(FieldingAptitude.Grade(p,"C")==before,"stopped plan does not improve");

        // Exercise the actual time-advance hook and development reporting.
        Check(roster.SetFieldingTraining(p,"SS",date)==null,"new position plan");
        roster.AdvanceBetween(date,date.AddDays(15));
        Check(FieldingAptitude.Grade(p,"SS")>0||FieldingAptitude.ProgressPercent(p,"SS")>0,"actual roster development advances defensive practice");
        Check(roster.Development.Reports.Any(x=>x.Player==p&&x.Focus.Contains("수비 SS")),"defensive focus captured in development record");
    }

    private static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); }
}
#endif
