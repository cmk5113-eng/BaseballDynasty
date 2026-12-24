using System;
using UnityEngine;

namespace BaseballDynasty
{
    // Reflection keeps the project compilable without the optional paid asset.
    public sealed class BoZoAppearanceTest : MonoBehaviour
    {
        public MonoBehaviour character;
        public int playerId = 1001;
        private string baselineJson;
        private bool busy;

        [ContextMenu("Generate Player")]
        public async void GeneratePlayer()
        {
            if (!Application.isPlaying || busy || character == null) return;
            busy = true;
            try
            {
                var type = character.GetType();
                var api = type.Assembly.GetType("Bozo.ModularCharacters.BMAC_SaveSystem");
                if (api == null) throw new InvalidOperationException("Assign the BoZo OutfitSystem component.");
                var get = api.GetMethod("GetCharacterData");
                var load = api.GetMethod("LoadCharacter");
                if (get == null || load == null) throw new MissingMethodException("BoZo API unavailable.");
                var current = get.Invoke(null, new object[] { character });
                if (string.IsNullOrEmpty(baselineJson))
                    baselineJson = JsonUtility.ToJson(current);
                var data = JsonUtility.FromJson(baselineJson, current.GetType());
                var dt = data.GetType();
                dt.GetField("characterName").SetValue(data, "Player_" + playerId);
                var ids = (System.Collections.Generic.List<string>)dt.GetField("faceIDs").GetValue(data);
                var shapes = (System.Collections.Generic.List<float>)dt.GetField("faceShapes").GetValue(data);
                var rng = new System.Random(playerId);
                for (int i = 0; i < Math.Min(ids.Count, shapes.Count); i++)
                {
                    if (ids[i] == "BodyType" || ids[i] == "EarsElf" || ids[i] == "NeckThickness" || ids[i] == "Weight" || ids[i] == "Muscle") continue;
                    shapes[i] = Mathf.Clamp(shapes[i] + rng.Next(-30, 31), 0f, 100f);
                }
                var task = (System.Threading.Tasks.Task)load.Invoke(null, new object[] { character, data, false, true, true, null });
                await task;
                Debug.Log("Appearance load returned for player " + playerId);
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { busy = false; }
        }
    }
}
