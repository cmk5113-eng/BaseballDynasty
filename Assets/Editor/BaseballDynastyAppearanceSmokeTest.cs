#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class BaseballDynastyAppearanceSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Player Appearance")]
    public static void Run()
    {
        Check(AppearanceRules.Generate(123).PartsKey==AppearanceRules.Generate(123).PartsKey,"Appearance RNG is deterministic");
        var samples=Enumerable.Range(1,900).Select(AppearanceRules.Generate).ToList();
        Check(samples.All(a=>a.IsValid()) && samples.Select(a=>a.PartsKey).Distinct().Count()>850,"Diverse, valid face combinations");
        Check(samples.Select(a=>a.Hair).Distinct().Count()==9 && samples.Select(a=>a.Skin).Distinct().Count()==9,"All hairstyles and skin tones reachable");

        var session=new GameSession();
        var date=session.Calendar.CurrentDate;
        var all=session.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster))
            .Concat(session.Draft.Prospects.Select(c=>c.Player))
            .Concat(session.Tryouts.Candidates.Select(c=>c.Player))
            .Concat(session.ForeignMarket.Candidates.Select(c=>c.Player)).ToList();
        Check(all.Count>500 && all.All(p=>p.Appearance!=null && p.Appearance.IsValid()),"Every player generation source assigns an appearance");

        var player=session.Roster.FirstTeam.First(p=>p.ContractYears>0);
        var original=player.Appearance.PartsKey;
        int initialNumber=player.JerseyNumber, initialAge=player.Age;
        var face=player.Appearance;
        var joining=JoiningCeremony.Record(session,player,date,"테스트","테스트","테스트");
        Check(joining.JoiningAppearance.IsValid() && joining.JoiningAppearance.Age==initialAge &&
            joining.JoiningAppearance.Face.PartsKey==original && !ReferenceEquals(joining.JoiningAppearance.Face,face),"Entry portrait is an independent snapshot");
        player.Age=44;
        player.JerseyNumber=99;
        Check(ReferenceEquals(AppearanceRules.Ensure(player),face)&&face.PartsKey==original,"Age and uniform number do not regenerate face");
        Check(AppearanceRules.GrayAmount(face,44)>AppearanceRules.GrayAmount(face,18)&&AppearanceRules.AgeLines(44)>0,"Visual age modulation");
        player.JerseyNumber=initialNumber;
        var priorKit=UniformCatalog.ForClub(session,0).Home;
        var edited=priorKit.Copy();edited.Wordmark="NEW ERA";
        Check(UniformCatalog.Apply(session,false,edited),"Uniform redesign");
        player.ContractYears=0;
        Check(session.Career.TryRetireFromRoster(player,session.Roster,0,session.League,date,session),"Retirement portrait recorded");
        var retirement=session.Career.Retirement(player);
        Check(retirement.LastAppearance.IsValid() && retirement.LastAppearance.Face.PartsKey==original &&
            retirement.LastAppearance.Age==44 && retirement.LastUniform.Design.SameAs(edited),"Retirement age and final kit");
        Check(joining.JoiningAppearance.Age==initialAge && joining.JoiningUniform.Design.SameAs(priorKit),"Former entry kit and age remain unchanged");

        var restored=GameSaveStore.Decode(GameSaveStore.Encode(session));
        var restoredJoining=restored.Newsroom.Articles.Single(JoiningCeremony.IsCeremony);
        var restoredRetirement=restored.Career.Retirement(restoredJoining.Player);
        Check(restoredJoining.Player.Appearance.PartsKey==original && restoredJoining.JoiningAppearance.Face.PartsKey==original &&
            restoredJoining.JoiningAppearance.Age==initialAge && restoredRetirement.LastAppearance.Age==44 &&
            restoredRetirement.LastUniform.Design.SameAs(edited),"Persistent player face and both historical snapshots");
        byte[] legacyBytes=GameSaveStore.EncodeV37ForTest(session);
        var legacy=GameSaveStore.Decode(legacyBytes,37);
        var legacyAgain=GameSaveStore.Decode(legacyBytes,37);
        var oldJoining=legacy.Newsroom.Articles.Single(JoiningCeremony.IsCeremony);
        var oldJoiningAgain=legacyAgain.Newsroom.Articles.Single(JoiningCeremony.IsCeremony);
        Check(oldJoining.Player.Appearance.IsValid() && oldJoining.Player.Appearance.PartsKey==oldJoiningAgain.Player.Appearance.PartsKey &&
            oldJoining.JoiningAppearance==null && legacy.Career.Retirement(oldJoining.Player).LastAppearance==null,
            "Deterministic legacy migration without inventing historical portraits");

        // Exercise the same Unity UI mesh for every hairstyle/face type in young and old versions.
        var go=new GameObject("PortraitMeshTest",typeof(RectTransform),typeof(CanvasRenderer),typeof(PlayerPortraitGraphic));
        try
        {
            go.GetComponent<RectTransform>().sizeDelta=new Vector2(256,256);
            var graphic=go.GetComponent<PlayerPortraitGraphic>();
            var mesh=typeof(PlayerPortraitGraphic).GetMethod("OnPopulateMesh",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(VertexHelper)},null);
            Check(mesh!=null,"Portrait mesh method");
            for(int i=0;i<9;i++)
            {
                var variant=AppearanceRules.Generate(i+42);
                variant.Hair=i;variant.Face=i%5;variant.Beard=i%5;
                foreach(int age in new[]{19,44})
                {
                    graphic.Configure(variant,age,edited);
                    using(var vh=new VertexHelper())
                    {
                        mesh.Invoke(graphic,new object[]{vh});
                        Check(vh.currentVertCount>200 && vh.currentIndexCount>200,"Drawable portrait variation");
                        UIVertex vertex=default;
                        for(int j=0;j<vh.currentVertCount;j++)
                        {
                            vh.PopulateUIVertex(ref vertex,j);
                            Check(!float.IsNaN(vertex.position.x)&&!float.IsInfinity(vertex.position.x)&&
                                !float.IsNaN(vertex.position.y)&&!float.IsInfinity(vertex.position.y),"Finite portrait vertices");
                        }
                    }
                }
            }
        }
        finally{UnityEngine.Object.DestroyImmediate(go);}
        Debug.Log("Player appearance smoke test passed.");
    }

    private static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }
}
#endif
