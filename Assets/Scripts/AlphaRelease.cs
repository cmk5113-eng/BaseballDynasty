using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public static class GameVersion
    {
        public const string Number = "0.50.0";
        public const string Display = "ALPHA v0.50";
        public const int AndroidCode = 50;
    }

    public static class SaveResumeSelector
    {
        // Prefer the most recently timestamped current save. A backup is offered only if no
        // readable current header exists; both still require full validation when loaded.
        public static SaveSlotInfo Latest(IEnumerable<SaveSlotInfo> slots)
        {
            if (slots == null) return null;
            return slots.Where(x => x != null && x.Exists && x.Valid)
                .OrderBy(x => x.Backup)
                .ThenByDescending(x => x.SavedUtc)
                .ThenBy(x => x.Slot)
                .FirstOrDefault();
        }
    }

    public static class SafeAreaLayout
    {
        // Screen.safeArea is in physical pixels, whereas RectTransform anchors are normalized.
        public static Rect Normalize(Rect area, int width, int height)
        {
            if (width <= 0 || height <= 0 || area.width <= 0 || area.height <= 0)
                return new Rect(0f, 0f, 1f, 1f);
            float left = Mathf.Clamp01(area.xMin / width), bottom = Mathf.Clamp01(area.yMin / height);
            float right = Mathf.Clamp01(area.xMax / width), top = Mathf.Clamp01(area.yMax / height);
            if (right <= left || top <= bottom) return new Rect(0f, 0f, 1f, 1f);
            return Rect.MinMaxRect(left, bottom, right, top);
        }
    }
}
