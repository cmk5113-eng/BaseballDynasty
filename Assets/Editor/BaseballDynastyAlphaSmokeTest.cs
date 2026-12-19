#if UNITY_EDITOR
using System;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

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
        Debug.Log("Baseball Dynasty alpha release, save selection and safe-area checks passed.");
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < .0001f;
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Alpha smoke test: " + label);
    }
}
#endif
