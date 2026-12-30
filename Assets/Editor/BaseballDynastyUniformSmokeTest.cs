#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using BaseballDynasty;
using UnityEngine;
using UnityEditor;

public static class BaseballDynastyUniformSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Uniform Design")]
    public static void Run()
    {
        // Owner slot zero must use selected original club identity, not original index zero.
        var s = new GameSession(6);
        var homeMarks = new HashSet<string>();
        var awayMarks = new HashSet<string>();
        for (int i=0;i<s.League.Clubs.Count;i++)
        {
            var uniforms=UniformCatalog.ForClub(s,i);
            Check(uniforms.IsValid() && !uniforms.Home.SameAs(uniforms.Away),"Valid home and away uniforms");
            Check(homeMarks.Add(uniforms.Home.Wordmark) && awayMarks.Add(uniforms.Away.Wordmark),"Ten distinct club identities");
            foreach (var d in new[]{uniforms.Home,uniforms.Away})
                Check(UniformCatalog.Contrast(UniformCatalog.ColorOf(d.FabricRgb),
                    UniformCatalog.Ink(d.FabricRgb,d.TrimRgb))>=4.49f,"Readable lettering");
        }
        Check(UniformCatalog.ForClub(s,0).Home.Wordmark=="GUARDIANS","Existing club mapping");
        Check(UniformCatalog.ForClub(s,6).Home.Wordmark=="UNIONS","Swapped rival mapping");
        string originalName=s.ClubName,originalCity=s.HomeCity; Color originalColor=s.ClubColor;
        s.ClubName="해남 웨이브"; s.HomeCity="해남"; s.ClubColor=new Color(.12f,.55f,.30f);
        var founded=UniformCatalog.ForClub(s,0);
        Check(founded.Home.Wordmark=="해남 웨이브" && founded.Away.Wordmark=="해남" &&
            founded.Home.TrimRgb==UniformCatalog.Pack(s.ClubColor),"Custom founding defaults");
        s.ClubName=originalName; s.HomeCity=originalCity; s.ClubColor=originalColor;
        var baseline=UniformCatalog.ForClub(s,0);
        var player=RosterManagement.Players(s.Roster).First(p=>!p.Retired && p.ContractYears>0);
        var ceremony=JoiningCeremony.Record(s,player,s.Calendar.CurrentDate,"테스트","테스트","테스트");
        Check(ceremony!=null && ceremony.JoiningUniform.IsValid(),"Snapshot created");
        Check(ceremony.JoiningUniform.Design.SameAs(baseline.Home) &&
            ceremony.JoiningUniform.JerseyNumber==player.JerseyNumber && ceremony.JoiningUniform.PlayerName==player.Name,"Entry-day uniform");
        var draft=baseline.Home.Copy();
        draft.FabricRgb=0x123456; draft.TrimRgb=0xE8C768; draft.Pattern=UniformPattern.SidePanel; draft.Wordmark="NEW ERA";
        Check(UniformCatalog.ForClub(s,0).Home.SameAs(baseline.Home),"Draft does not modify current uniform");
        Check(UniformCatalog.Apply(s,false,draft),"Save owner home uniform");
        draft.Wordmark="UNSAVED";
        Check(UniformCatalog.ForClub(s,0).Home.Wordmark=="NEW ERA" &&
            UniformCatalog.ForClub(s,0).Away.SameAs(baseline.Away),"Save is copied, opposite kit unchanged");
        var rival=UniformCatalog.ForClub(s,6);
        rival.Home.Wordmark="CHANGED";
        Check(UniformCatalog.ForClub(s,6).Home.Wordmark=="UNIONS","Rival design is independent");
        Check(ceremony.JoiningUniform.Design.SameAs(baseline.Home),"Redesign does not mutate archived kit");
        draft.FabricRgb=-1;
        Check(!UniformCatalog.Apply(s,true,draft) && UniformCatalog.ForClub(s,0).Away.SameAs(baseline.Away),"Invalid design rejected");

        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Uniforms!=null && restored.Uniforms.IsValid() &&
            restored.Uniforms.Home.Wordmark=="NEW ERA","Customized kit survives save/load");
        var restoredArticle=restored.Newsroom.Articles.Single(JoiningCeremony.IsCeremony);
        Check(restoredArticle.JoiningUniform.IsValid() && restoredArticle.JoiningUniform.Design.SameAs(baseline.Home),
            "Archived kit survives save/load independently");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV36ForTest(s),36);
        Check(legacy.Uniforms==null && UniformCatalog.ForClub(legacy,0).Home.SameAs(baseline.Home),"Legacy defaults");
        Check(legacy.Newsroom.Articles.Single(JoiningCeremony.IsCeremony).JoiningUniform==null,"No invented historical kit on legacy article");
        Debug.Log("Uniform design smoke test passed.");
    }

    private static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }
}
#endif
