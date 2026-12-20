#if UNITY_EDITOR
using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class BaseballDynastyAlphaSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Alpha UI and Resume")]
    public static void Run()
    {
        Check(PlayerSettings.bundleVersion == GameVersion.Number &&
            PlayerSettings.Android.bundleVersionCode == GameVersion.AndroidCode, "Release version");
        var saved = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var auto = new SaveSlotInfo { Slot = 0, Exists = true, Valid = true, SavedUtc = saved };
        var manual = new SaveSlotInfo { Slot = 2, Exists = true, Valid = true, SavedUtc = saved.AddHours(1) };
        var backup = new SaveSlotInfo { Slot = 0, Backup = true, Exists = true, Valid = true, SavedUtc = saved.AddHours(2) };
        var damaged = new SaveSlotInfo { Slot = 1, Exists = true, Valid = false, SavedUtc = saved.AddHours(3) };
        Check(SaveResumeSelector.Latest(new[] { backup, damaged, auto, manual }) == manual, "Newest current save selected");
        Check(SaveResumeSelector.Latest(new[] { backup, damaged }) == backup, "Backup only when no current record");
        Check(SaveResumeSelector.Latest(new[] { damaged }) == null, "No valid record");
        manual.SavedUtc = saved;
        Check(SaveResumeSelector.Latest(new[] { manual, auto }) == auto, "Predictable slot tie");

        var inset = SafeAreaLayout.Normalize(new Rect(100, 20, 1720, 1040), 1920, 1080);
        Check(Near(inset.xMin, 100f / 1920) && Near(inset.xMax, 1820f / 1920) &&
            Near(inset.yMin, 20f / 1080) && Near(inset.yMax, 1060f / 1080), "Mobile safe area");
        Check(SafeAreaLayout.Normalize(new Rect(-20, -30, 2000, 1200), 1920, 1080) ==
            new Rect(0, 0, 1, 1), "Clamp oversized reported area");
        Check(SafeAreaLayout.Normalize(Rect.zero, 0, 0) == new Rect(0, 0, 1, 1), "Invalid startup resolution");
        var font = Resources.Load<Font>("BaseballDynastyUI");
        Check(font != null && font.HasCharacter('한') && font.HasCharacter('글') && font.HasCharacter('A') &&
            Resources.Load<TextAsset>("BaseballDynastyUI-LICENSE") != null, "Bundled Korean UI font and license");
        CheckScrollRestore();
        Debug.Log("Baseball Dynasty alpha release, save selection, safe-area and scroll restoration checks passed.");
    }

    private static void CheckScrollRestore()
    {
        var root = new GameObject("ScrollSmokeRoot", typeof(RectTransform));
        try
        {
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(600, 400);
            RectTransform Make(float height) => RuntimeUI.ScrollArea(rt, "List",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, height);
            var a = Make(2000);
            var b = Make(1600);
            a.anchoredPosition = new Vector2(0, 720);
            b.anchoredPosition = new Vector2(0, 350);
            var aScroll = a.GetComponentInParent<ScrollRect>();
            var bScroll = b.GetComponentInParent<ScrollRect>();
            aScroll.velocity = new Vector2(0, 1000);
            bScroll.velocity = new Vector2(0, 500);
            RuntimeUI.StopScrollMovement(rt);
            Check(aScroll.velocity == Vector2.zero && bScroll.velocity == Vector2.zero, "Popup stops list inertia");
            Check(Near(a.anchoredPosition.y, 720) && Near(b.anchoredPosition.y, 350), "Popup does not move existing list");
            var snapshot = RuntimeUI.CaptureScrollPositions(rt);
            // Match the runtime's deferred-destruction behavior.
            aScroll.gameObject.SetActive(false);
            bScroll.gameObject.SetActive(false);

            var newA = Make(3000);
            var newB = Make(600);
            RuntimeUI.RestoreScrollPositions(rt, snapshot);
            Check(Near(newA.anchoredPosition.y, 720), "Preserve absolute offset after rebuilding list");
            Check(Near(newB.anchoredPosition.y, 200), "Clamp shortened list; independent same-name scrolls");
            newA.GetComponentInParent<ScrollRect>().gameObject.SetActive(false);
            newB.GetComponentInParent<ScrollRect>().gameObject.SetActive(false);

            var shortList = Make(100);
            RuntimeUI.RestoreScrollPositions(rt, snapshot);
            Check(Near(shortList.anchoredPosition.y, 0), "Short list does not scroll beyond content");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < .0001f;
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Alpha smoke test: " + label);
    }
}
#endif
