using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _rosterSort, _searchSort;
        private bool _rosterDescending, _searchDescending;
        private static Sprite _scoutStarSprite;

        // A generated alpha mask avoids reliance on a font's half-star glyph.
        private static Sprite ScoutStarSprite()
        {
            if (_scoutStarSprite != null) return _scoutStarSprite;
            const int size = 64;
            var vertices = new Vector2[10];
            for (int i = 0; i < vertices.Length; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? .47f : .21f;
                vertices[i] = new Vector2(.5f + Mathf.Cos(angle) * radius, .5f + Mathf.Sin(angle) * radius);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "ScoutStarMask";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = (x + .5f) / size, py = (y + .5f) / size;
                    bool inside = false;
                    for (int i = 0, j = 9; i < 10; j = i++)
                    {
                        var a = vertices[i]; var b = vertices[j];
                        if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x)
                            inside = !inside;
                    }
                    pixels[y * size + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _scoutStarSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
            return _scoutStarSprite;
        }

        private void DrawScoutStars(Transform parent, int tier, float left, float bottom, float right, float top)
        {
            if(tier<=0)
            {
                TradeLabel(parent,"비공개",17,_muted,left,bottom,right,top);
                return;
            }
            float width = (right - left) / 5f;
            var sprite = ScoutStarSprite();
            for (int i = 0; i < 5; i++)
            {
                float x = left + i * width;
                float fill = Mathf.Clamp01((tier - i * 2) / 2f);
                DrawStarImage(parent, sprite, new Color(.24f, .29f, .36f), x, bottom, x + width, top, 1f);
                if (fill > 0f) DrawStarImage(parent, sprite, new Color(1f, .77f, .26f), x, bottom, x + width, top, fill);
            }
        }

        private static void DrawStarImage(Transform parent, Sprite sprite, Color color, float x1, float y1, float x2, float y2, float fill)
        {
            var go = new GameObject("ScoutStar", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = RuntimeUI.Rect(go);
            rt.anchorMin = new Vector2(x1, y1); rt.anchorMax = new Vector2(x2, y2);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.sprite = sprite; image.color = color; image.preserveAspect = true;
            image.type = Image.Type.Filled; image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = 0; image.fillAmount = fill; image.raycastTarget = false;
        }

        private void StarCard(Transform parent, string title, int tier, string detail, float x1, float y1, float x2, float y2)
        {
            var card = RuntimeUI.Panel(parent, "StarCard", _panel2, new Vector2(x1, y1), new Vector2(x2, y2), Vector2.zero, Vector2.zero);
            TradeLabel(card.transform, title, 20, _muted, .045f, .68f, .955f, .98f, true);
            DrawScoutStars(card.transform, tier, .045f, .26f, .74f, .68f);
            TradeLabel(card.transform, ScoutingStars.GradeLabel(tier), 26, _white, .76f, .26f, .98f, .68f, true);
            TradeLabel(card.transform, detail, 17, _muted, .045f, .015f, .96f, .27f);
        }

        private static void ChangeSort(ref int column, ref bool descending, int next, bool defaultDescending)
        {
            if (column == next) descending = !descending;
            else { column = next; descending = defaultDescending; }
        }

        private void SortColumns(Transform parent, string[] labels, float[] bounds, int active, bool descending, Action<int> changed)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                if (string.IsNullOrEmpty(labels[i])) continue;
                var button = RuntimeUI.Button(parent, labels[i] + (active == i ? (descending ? " ▼" : " ▲") : ""),
                    active == i ? _session.ClubColor : _panel2, active == i ? _white : _muted,
                    new Vector2(bounds[i] + .002f, 0), new Vector2(bounds[i + 1] - .002f, 1),
                    Vector2.zero, Vector2.zero, () => changed(index));
                button.GetComponentInChildren<Text>().fontSize = 18;
            }
        }

        private static IEnumerable<T> ByNumber<T>(IEnumerable<T> values, Func<T, double?> key, bool descending)
        {
            // Undefined rates are always kept at the end, even when sorting ascending.
            var keyed = values.Select(v => new { Value = v, Key = key(v) });
            return (descending
                ? keyed.OrderByDescending(v => v.Key.HasValue).ThenByDescending(v => v.Key.GetValueOrDefault())
                : keyed.OrderByDescending(v => v.Key.HasValue).ThenBy(v => v.Key.GetValueOrDefault())).Select(v => v.Value);
        }

        private static IEnumerable<T> ByText<T>(IEnumerable<T> values, Func<T, string> key, bool descending) =>
            descending ? values.OrderByDescending(key, StringComparer.CurrentCulture) : values.OrderBy(key, StringComparer.CurrentCulture);

        private SeasonPlayerRecord RosterSeasonRecord(PlayerData p) => (_rosterLevel == RosterLevel.FirstTeam
            ? _session.League.Current : _session.League.Futures.Current).Record(p);
        private int RosterGames(PlayerData p)
        {
            var record = RosterSeasonRecord(p);
            return record == null ? 0 : p.IsPitcher ? record.PitchingGames : record.BattingGames;
        }

        private List<PlayerData> SortedRoster(IEnumerable<PlayerData> players)
        {
            int quality = ScoutingData.FieldEvaluation(_session);
            IEnumerable<PlayerData> sorted;
            switch (_rosterSort)
            {
                case 1: sorted = ByText(players, p => p.Name, _rosterDescending); break;
                case 2: sorted = ByText(players, p => p.PrimaryPosition, _rosterDescending); break;
                case 3: sorted = ByNumber(players, p => p.Age, _rosterDescending); break;
                case 4: sorted = ByText(players, p => p.HandednessLabel, _rosterDescending); break;
                case 5: sorted = ByNumber(players, p => p.SalaryEok, _rosterDescending); break;
                case 6: sorted = ByNumber(players, p => ScoutingStars.Get(_session, p, quality).Current, _rosterDescending); break;
                case 7: sorted = ByNumber(players, p => ScoutingStars.Get(_session, p, quality).Potential, _rosterDescending); break;
                case 8: sorted = ByNumber(players, p => RosterGames(p), _rosterDescending); break;
                case 9: sorted = ByNumber(players, p => PlayerPopularity.Score(p), _rosterDescending); break;
                default: sorted = ByNumber(players, p => p.JerseyNumber, _rosterDescending); break;
            }
            return sorted.ToList();
        }

        private List<ScoutTarget> SortedScoutTargets(IEnumerable<ScoutTarget> targets)
        {
            int quality = ScoutingData.FieldEvaluation(_session);
            IEnumerable<ScoutTarget> sorted;
            switch (_searchSort)
            {
                case 1: sorted = ByText(targets, t => t.Source, _searchDescending); break;
                case 2: sorted = ByNumber(targets, t => t.Retirement?.Age ?? t.Player.Age, _searchDescending); break;
                case 3: sorted = ByText(targets, t => t.Player.PrimaryPosition, _searchDescending); break;
                case 4:
                    sorted = _scoutingMarket == ScoutingData.RetiredMarket
                        ? ByNumber(targets, t => t.Retirement != null ? (double?)t.Retirement.Date.Ticks : null, _searchDescending)
                        : ByNumber(targets, t => t.Player.Retired || t.Overseas!=null ? (double?)null : ScoutingStars.Get(_session, t.Player, quality).Current, _searchDescending);
                    break;
                case 5:
                    // No hidden rank can be inferred by sorting draft prospects.
                    sorted = ByNumber(targets, t => t.Player.Retired || t.Overseas!=null || _session.Draft.UncontractedProspect(t.Player)!=null ?
                        (double?)null : ScoutingStars.Get(_session, t.Player, quality).Potential, _searchDescending); break;
                case 6: sorted = ByNumber(targets, t => t.Player.Retired || t.Overseas!=null ? (double?)null :
                    _session.Scouting.ObservationDepth(_session,t.Player), _searchDescending); break;
                case 7: sorted = ByNumber(targets, t =>
                    {
                        if(t.Player.Retired || t.Overseas!=null)return (double?)null;
                        var prospect=_session.Draft.UncontractedProspect(t.Player);
                        string confidence=prospect==null?_session.Scouting.Confidence(_session,t.Player,quality):
                            _session.Draft.Confidence(prospect,quality);
                        return confidence=="매우 높음"?4:confidence=="높음"?3:confidence=="보통"||confidence=="보통 이상"?2:confidence=="낮음"?1:0;
                    }, _searchDescending); break;
                default: sorted = ByText(targets, t => t.Player.Name, _searchDescending); break;
            }
            return sorted.ToList();
        }
    }
}
