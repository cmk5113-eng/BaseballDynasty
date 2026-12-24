using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BaseballDynasty
{
    public static class BoZoPortraitSetup
    {
        [InitializeOnLoadMethod]
        private static void ScheduleSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        private static void AutoSetup()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/BaseballDynastyBoZoRig.prefab")!=null) return;
            if(!AssetDatabase.IsValidFolder("Assets/BoZo_StylizedModularCharacters")) return;
            SetupInternal(true);
        }

        [MenuItem("BaseballDynasty/Setup BoZo Portrait Rig")]
        public static void Setup() => SetupInternal(false);
        private static void SetupInternal(bool automatic)
        {
            const string path="Assets/Resources/BaseballDynastyBoZoRig.prefab";
            var selected=automatic?null:Selection.activeGameObject;
            bool HasRig(GameObject go) => go!=null && go.GetComponentsInChildren<MonoBehaviour>(true)
                .Any(c=>c!=null && c.GetType().FullName=="Bozo.ModularCharacters.OutfitSystem");
            var source=HasRig(selected)?selected:null;
            if(source==null)
            {
                var candidates=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/BoZo_StylizedModularCharacters"})
                    .Select(g=>AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(HasRig).ToArray();
                if(candidates.Length==1)source=candidates[0];
                else if(automatic && candidates.Length>0)
                    source=candidates.OrderByDescending(c=>c.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length).ThenBy(c=>AssetDatabase.GetAssetPath(c)).First();
                else
                {
                    Debug.LogWarning("BoZo rig candidates: "+string.Join(", ",candidates.Select(c=>AssetDatabase.GetAssetPath(c))));
                    if(!automatic) EditorUtility.DisplayDialog("BoZo portrait setup","Select a configured character containing OutfitSystem in the BoZo demo hierarchy or Project window, then run this menu again.","OK");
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
