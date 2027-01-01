#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyOwnerHallSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Owner Hall of Fame Smoke Test")]
    public static void Run()
    {
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException("Owner Hall of Fame: "+message);}
        var a = new GameSession();
        var b = new GameSession();
        Check(a.OwnerCampaignId != b.OwnerCampaignId,"fresh campaigns have separate IDs");
        var roundTrip = GameSaveStore.Decode(GameSaveStore.Encode(a));
        Check(roundTrip.OwnerCampaignId == a.OwnerCampaignId,"campaign ID survives current format");
        var migrated = GameSaveStore.Decode(GameSaveStore.EncodeV64ForTest(a),64);
        Check(!migrated.IsIronman && Guid.TryParseExact(migrated.OwnerCampaignId,"N",out _),"v64 ordinary save migrates");
        var iron = new GameSession { IronmanRunId = Guid.NewGuid().ToString("N") };
        var oldIron = GameSaveStore.Decode(GameSaveStore.EncodeV64ForTest(iron),64);
        Check(oldIron.IsIronman && oldIron.IronmanRunId == iron.IronmanRunId &&
            Guid.TryParseExact(oldIron.OwnerCampaignId,"N",out _),"v64 ironman identity preserved");
        string dir = Path.Combine(Path.GetTempPath(),"BaseballDynastyOwnerHall-"+Guid.NewGuid().ToString("N"));
        try
        {
            Check(!OwnerHallOfFame.TryRegister(a,dir,out _) && !Directory.Exists(dir),"incomplete save is not registered");
            // Calendar-only completion must not pass. Construct a lightweight
            // boundary fixture with 50 completed schedule/standing records.
            while(iron.Calendar.CurrentDate<DynastyEnding.EndDateFor(iron))iron.Calendar.AdvanceOneDay();
            Check(!OwnerHallOfFame.TryRegister(iron,dir,out _),"completion without seasons is rejected");
            iron.League.Seasons.Clear();
            for(int i=0;i<DynastyEnding.IronmanYears;i++)
            {
                var season = new LeagueSeason(DynastyEnding.StartYear+i,iron.League.Clubs);
                season.Schedule.Clear();
                season.Standings[0].Wins=80;
                season.Standings[0].Losses=64;
                iron.League.Seasons.Add(season);
            }
            Check(OwnerHallOfFame.LegacyCampaignId(iron)==OwnerHallOfFame.LegacyCampaignId(iron),"legacy final fingerprint is stable");
            Check(OwnerHallOfFame.TryRegister(iron,dir,out var error),"finished ironman registration: "+error);
            var records=OwnerHallOfFame.Read(dir,out int damaged,out error);
            Check(records.Count==1 && damaged==0 && records[0].Ironman && records[0].Seasons==50 &&
                records[0].CampaignId==iron.IronmanRunId && records[0].Wins==4000 && records[0].Losses==3200,"actual summary captured");
            iron.OwnerName="changed";
            Check(OwnerHallOfFame.TryRegister(iron,dir,out error),"repeat registration: "+error);
            Check(OwnerHallOfFame.Read(dir,out _,out _).Single().OwnerName!="changed","first finish is immutable");
            OwnerHallRecord Record(bool mode,int titles,int wcc,int wins) => new OwnerHallRecord {
                CampaignId=Guid.NewGuid().ToString("N"), OwnerName="Test", ClubName="Club", Difficulty="보통",
                RegisteredUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),
                Ironman=mode, Seasons=mode?50:100, FirstYear=DynastyEnding.StartYear,
                LastYear=DynastyEnding.StartYear+(mode?50:100)-1, Championships=titles, WorldCupTitles=wcc,Wins=wins,Losses=100
            };
            var n1=Record(false,10,1,100); var n2=Record(false,10,2,90); var n3=Record(false,10,2,110);
            foreach (var record in new[]{n1,n2,n3})
                Check(OwnerHallOfFame.TryWriteRecordForTest(dir,record,out error),"record write: "+error);
            File.WriteAllText(Path.Combine(dir,"corrupt.json"),"not json");
            records=OwnerHallOfFame.Read(dir,out damaged,out error);
            Check(damaged==1 && records.Count==4,"corrupt file does not hide valid records");
            Check(OwnerHallOfFame.Ranked(records,true).Count==1,"ironman leaderboard isolated");
            Check(OwnerHallOfFame.Ranked(records,false).Select(r=>r.CampaignId).SequenceEqual(new[]{n3.CampaignId,n2.CampaignId,n1.CampaignId}),
                "ranking by KS, WCC, then win percentage");
            Check(!Directory.EnumerateFiles(dir,"*.tmp").Any(),"atomic writes leave no temporary files");
        }
        finally {if(Directory.Exists(dir))Directory.Delete(dir,true);}
        Debug.Log("Baseball Dynasty Owner Hall of Fame smoke test passed.");
    }
}
#endif
