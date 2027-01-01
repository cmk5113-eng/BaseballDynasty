#if UNITY_EDITOR
using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyNavigationSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Navigation Smoke Test")]
    public static void Run()
    {
        var main = new[] { "뉴스", "홈", "구단", "선수단", "리그", "검색", "설정" };
        var keys = new[] { KeyCode.N, KeyCode.H, KeyCode.C, KeyCode.T, KeyCode.L, KeyCode.F, KeyCode.O };
        Check(NavigationCatalog.MainLabels, main);
        if (NavigationCatalog.Shortcuts.Length != keys.Length) throw new InvalidOperationException("Shortcut count");
        for (int i = 0; i < keys.Length; i++)
            if (NavigationCatalog.Shortcuts[i] != keys[i] || NavigationCatalog.FromKey(keys[i]) != (MainSection)i)
                throw new InvalidOperationException("Shortcut mismatch: " + keys[i]);
        if (NavigationCatalog.FromKey(KeyCode.Escape).HasValue) throw new InvalidOperationException("Unexpected shortcut");
        Check(NavigationCatalog.Sections(MainSection.News), new[] { "최근소식", "내소식", "구단별소식", "리그소식" });
        Check(NavigationCatalog.Sections(MainSection.Club), new[] { "구단정보", "프런트", "재정", "시설", "사업" });
        Check(NavigationCatalog.Sections(MainSection.Roster), new[] { "1군", "2군", "훈련", "메디컬", "선수수급", "라인업", "전력분석실" });
        Check(NavigationCatalog.Sections(MainSection.League), new[] { "일정", "팀순위", "선수순위", "기록실", "명예의 전당", "WCC" });
        Check(NavigationCatalog.Sections(MainSection.Settings), new[] { "저장 / 불러오기", "튜토리얼 및 도움말" });
        Check(NavigationCatalog.Sections(MainSection.Home), Array.Empty<string>());
        Check(NavigationCatalog.Sections(MainSection.Search), Array.Empty<string>());
        var profileTabs=(string[])typeof(BaseballDynastyApp).GetField("PlayerProfileTabs",
            System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
        Check(profileTabs,new[]{"개요","능력","기록","훈련","메디컬","심리·관계","계약","병역","해외 진출","이력"});
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var app=typeof(BaseballDynastyApp);
        if(app.GetMethod("ShowDevelopmentProgram",flags)==null||app.GetMethod("ShowPlayerDetail",flags)==null)
            throw new InvalidOperationException("Unified profile or development programme missing");
        foreach(var old in new[]{"ShowScoutingDetail","ShowTryoutCandidate","ShowForeignCandidate","ShowPlayerTraining"})
            if(app.GetMethod(old,flags)!=null)throw new InvalidOperationException("Obsolete separate profile/report screen: "+old);
        Debug.Log("Baseball Dynasty navigation smoke test passed.");
    }

    private static void Check(string[] actual, string[] expected)
    {
        if (actual.Length != expected.Length) throw new InvalidOperationException("Navigation count");
        for (int i = 0; i < expected.Length; i++)
            if (actual[i] != expected[i]) throw new InvalidOperationException("Navigation mismatch: " + expected[i]);
    }
}
#endif
