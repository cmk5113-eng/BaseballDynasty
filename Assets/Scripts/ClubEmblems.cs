using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // One resource texture and one runtime sprite per permanent club identity.
    // No logo data is serialized into the hundred-year save graph.
    public static class ClubEmblems
    {
        private static readonly Sprite[] Cache = new Sprite[StartingClubCatalog.All.Count];

        public static Sprite Get(int originalIndex)
        {
            if (originalIndex < 0 || originalIndex >= Cache.Length) return null;
            if (Cache[originalIndex] != null) return Cache[originalIndex];
            var identity = StartingClubCatalog.Get(originalIndex);
            if (string.IsNullOrEmpty(identity.EmblemKey)) return null;
            var texture = Resources.Load<Texture2D>("ClubEmblems/" + identity.EmblemKey);
            if (texture == null) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = identity.EmblemKey;
            return Cache[originalIndex] = sprite;
        }

        public static Sprite ForClub(LeagueClub club, string ownName)
        {
            if (club == null || club.OriginalIndex < 0 || club.OriginalIndex >= Cache.Length) return null;
            var identity = StartingClubCatalog.Get(club.OriginalIndex);
            // A custom-founded team must never inherit the replaced club's crest.
            return club.Name(ownName) == identity.Name ? Get(identity.Index) : null;
        }

        public static Image Add(Transform parent, Sprite sprite, float left, float bottom, float right, float top)
        {
            if (sprite == null) return null;
            var go = new GameObject("ClubEmblem", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }
}
