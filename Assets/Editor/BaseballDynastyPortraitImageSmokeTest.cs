#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

public static class BaseballDynastyPortraitImageSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Portrait Image Parts")]
    public static void Run()
    {
        Check(PortraitImageParts.AssetsAvailable,"All four atlases and shader import as Resources");
        Check(PortraitImageParts.AtlasCoordinatesValid(),"All source rectangles stay in atlas dimensions");
        foreach(string name in new[]{"Heads","Hair","Features","Beards"})
        {
            var texture=Resources.Load<Texture2D>("PortraitParts/"+name);
            Check(texture!=null && texture.width>0 && texture.height>0 && !texture.isReadable,"Shared compressed texture "+name);
        }
        // Unity batch builds may use a null graphics device. The resources/coordinates
        // are still checked there; exercise actual UI materials when a device exists.
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
        {
            Debug.Log("Portrait image asset validation passed (null graphics device; UI material test skipped).");
            return;
        }
        Check(PortraitImageParts.Ready,"Portrait tint shader supported");
        var session=new GameSession();
        UniformDesign kit=UniformCatalog.ForClub(session,0).Home;
        for(int i=0;i<9;i++)
        {
            var variant=AppearanceRules.Generate(i+12);
            variant.Hair=i;variant.Face=i%5;variant.Beard=i%5;variant.Skin=i;
            string prior=variant.PartsKey;
            foreach(int age in new[]{19,44})
            {
                var go=new GameObject("ImagePortraitTest",typeof(RectTransform));
                try
                {
                    go.GetComponent<RectTransform>().sizeDelta=new Vector2(256,256);
                    Check(PortraitImageParts.TryDraw(go.transform,variant,age,kit),"Layered portrait available");
                    var images=go.GetComponentsInChildren<RawImage>();
                    int expected=5+(variant.Hair==4?0:1)+(age>=22&&variant.Beard>0?1:0);
                    Check(images.Length==expected,"Expected head, eyebrows, eyes, nose, lips, hair and beard");
                    foreach(var raw in images)
                    {
                        Rect uv=raw.uvRect;
                        Check(raw.texture!=null && raw.material!=null && raw.material.shader.isSupported &&
                            !raw.raycastTarget && uv.width>0 && uv.height>0 && uv.xMin>=0f && uv.yMin>=0f &&
                            uv.xMax<=1.0001f && uv.yMax<=1.0001f,"Valid image layer and atlas bounds");
                    }
                    Check(go.GetComponentInChildren<PortraitImageDetailsGraphic>()!=null && variant.PartsKey==prior,
                        "Age details preserve original player identity");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }
        Debug.Log("Portrait image parts smoke test passed.");
    }
    private static void Check(bool value,string message)
    {
        if(!value)throw new InvalidOperationException(message);
    }
}
#endif
