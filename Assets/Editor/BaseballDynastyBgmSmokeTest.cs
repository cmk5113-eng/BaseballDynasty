#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyBgmSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/BGM Smoke Test")]
    public static void Run()
    {
        var clip = Resources.Load<AudioClip>("BaseballDynastyTheme");
        if (clip == null || clip.length < 231f || clip.length > 234f || clip.channels != 2)
            throw new InvalidOperationException("Expected full-length stereo Baseball Dynasty theme (~232 seconds).");
        var importer = AssetImporter.GetAtPath("Assets/Resources/BaseballDynastyTheme.ogg") as AudioImporter;
        if (importer == null || importer.defaultSampleSettings.loadType != AudioClipLoadType.Streaming)
            throw new InvalidOperationException("BGM should use streaming audio.");
        Debug.Log("BGM resource and streaming import checks passed; verify actual playback and volume in Play Mode.");
    }
}
#endif
