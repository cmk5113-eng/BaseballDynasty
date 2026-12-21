#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyBgmSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/BGM Smoke Test")]
    public static void Run()
    {
        CheckTheme("BaseballDynastyTheme", 231f, 234f);
        CheckTheme("LegendsNeverFade", 301f, 304f);
        Debug.Log("Both BGM resources and streaming import checks passed; verify actual playback, ceremony transitions and volume in Play Mode.");
    }

    private static void CheckTheme(string name, float minSeconds, float maxSeconds)
    {
        var clip = Resources.Load<AudioClip>(name);
        if (clip == null || clip.length < minSeconds || clip.length > maxSeconds || clip.channels != 2)
            throw new InvalidOperationException("Expected full-length stereo clip: " + name);
        var importer = AssetImporter.GetAtPath("Assets/Resources/" + name + ".ogg") as AudioImporter;
        if (importer == null || importer.defaultSampleSettings.loadType != AudioClipLoadType.Streaming)
            throw new InvalidOperationException("BGM should use streaming audio: " + name);
    }
}
#endif
