using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BaseballDynasty
{
    public static class BoZoPortraitSetup
    {
        [MenuItem("BaseballDynasty/Setup BoZo Portrait Rig")]
        public static void Setup()
        {
            const string path="Assets/Resources/BaseballDynastyBoZoRig.prefab";
            var selected=Selection.activeGameObject;
            bool HasRig(GameObject go) => go!=null && go.GetComponentsInChildren<MonoBehaviour>(true)
                .Any(c=>c!=null && c.GetType().FullName=="Bozo.ModularCharacters.OutfitSystem");
            var source=HasRig(selected)?selected:null;
            if(source==null)
            {
                var candidates=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/BoZo_StylizedModularCharacters"})
                    .Select(g=>AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(HasRig).ToArray();
                if(candidates.Length==1)source=candidates[0];
                else
                {
                    Debug.LogWarning("BoZo rig candidates: "+string.Join(", ",candidates.Select(c=>AssetDatabase.GetAssetPath(c))));
                    EditorUtility.DisplayDialog("BoZo portrait setup","Select a configured character containing OutfitSystem in the BoZo demo hierarchy or Project window, then run this menu again.","OK");
                    return;
                }
            }
            if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
            var copy=Object.Instantiate(source);
            try
            {
                copy.name="BaseballDynastyBoZoRig";
                copy.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(copy,path,out bool success);
                if(!success)throw new System.InvalidOperationException("Prefab save failed");
                AssetDatabase.SaveAssets();
                Debug.Log("BoZo portrait rig registered locally: "+path);
            }
            finally{Object.DestroyImmediate(copy);}
        }
    }
}
