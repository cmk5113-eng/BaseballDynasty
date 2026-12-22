using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public enum UniformPattern { Classic, Pinstripe, ContrastSleeves, SidePanel }

    // Saved cosmetic data only. RGB values are packed so the palette is independent of the renderer.
    public sealed class UniformDesign
    {
        public int FabricRgb, TrimRgb;
        public UniformPattern Pattern;
        public string Wordmark;
        public bool IsValid() => FabricRgb >= 0 && FabricRgb <= 0xffffff && TrimRgb >= 0 && TrimRgb <= 0xffffff &&
            Enum.IsDefined(typeof(UniformPattern), Pattern) && !string.IsNullOrWhiteSpace(Wordmark) &&
            Wordmark.Length <= UniformCatalog.MaxWordmark && !Wordmark.Any(char.IsControl);
        public UniformDesign Copy() => new UniformDesign { FabricRgb = FabricRgb, TrimRgb = TrimRgb, Pattern = Pattern, Wordmark = Wordmark };
        public bool SameAs(UniformDesign other) => other != null && FabricRgb == other.FabricRgb &&
            TrimRgb == other.TrimRgb && Pattern == other.Pattern && Wordmark == other.Wordmark;
    }

    public sealed class UniformSet
    {
        public UniformDesign Home, Away;
        public bool IsValid() => Home != null && Away != null && Home.IsValid() && Away.IsValid();
        public UniformSet Copy() => new UniformSet { Home = Home.Copy(), Away = Away.Copy() };
    }

    // The entry-day uniform is a value copy, so redesigns and later transfers cannot change it.
    public sealed class UniformSnapshot
    {
        public UniformDesign Design;
        public string PlayerName;
        public int JerseyNumber;
        public bool IsValid() => Design != null && Design.IsValid() && !string.IsNullOrWhiteSpace(PlayerName) && JerseyNumber >= 0;
    }

    public static class UniformCatalog
    {
        public const int MaxWordmark = 16;
        private static readonly string[] HomeMarks = { "UNIONS", "MARINERS", "LIONHEARTS", "HARBORS", "THUNDERS",
            "EAGLEWINGS", "STELLAS", "DINOFORCE", "METROS", "PHOENIX" };
        private static readonly string[] AwayMarks = { "HANGANG", "BUSAN", "DAEGU", "INCHEON", "GWANGJU",
            "DAEJEON", "SUWON", "CHANGWON", "SEOUL", "GOYANG" };
        private static readonly int[] HomeFabric = { 0xF6F5F1, 0xF6F5F1, 0xF8F0DC, 0xF1F5F4, 0xF7F5F1,
            0xFCF4E3, 0xF4F1FA, 0xF2F7EF, 0xF6F6F6, 0xFFF3E7 };
        private static readonly int[] AwayFabric = { 0x18396D, 0xD2E1E8, 0xB33A22, 0x166D70, 0xB92943,
            0x423020, 0x5D398E, 0x23583F, 0x465269, 0x963C6B };
        private static readonly int[] AwayTrim = { 0xE8C768, 0x13628B, 0xF9EACD, 0xDAF6EE, 0xF6F2F0,
            0xF4B648, 0xF5D4FC, 0xE1CEA0, 0xF4C65B, 0xFFD7A5 };
        private static readonly UniformPattern[] HomePattern = { UniformPattern.Pinstripe, UniformPattern.Classic,
            UniformPattern.ContrastSleeves, UniformPattern.SidePanel, UniformPattern.Classic,
            UniformPattern.ContrastSleeves, UniformPattern.Pinstripe, UniformPattern.SidePanel,
            UniformPattern.Pinstripe, UniformPattern.ContrastSleeves };
        private static readonly UniformPattern[] AwayPattern = { UniformPattern.SidePanel, UniformPattern.ContrastSleeves,
            UniformPattern.Classic, UniformPattern.ContrastSleeves, UniformPattern.SidePanel,
            UniformPattern.Classic, UniformPattern.SidePanel, UniformPattern.ContrastSleeves,
            UniformPattern.Classic, UniformPattern.SidePanel };
        public static readonly int[] Palette = { 0xF6F5F1, 0xD2E1E8, 0x172136, 0x252A32, 0x244EAE, 0x13628B,
            0x166D70, 0x23583F, 0xB92943, 0xB66A25, 0x5D398E, 0xE8C768 };

        public static string SafeWordmark(string value)
        {
            string text = new string((value ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (text.Length > MaxWordmark) text = text.Substring(0, MaxWordmark).Trim();
            // Avoid cutting a UTF-16 surrogate pair at the character limit.
            if (text.Length > 0 && char.IsHighSurrogate(text[text.Length - 1])) text = text.Substring(0, text.Length - 1);
            return string.IsNullOrWhiteSpace(text) ? "TEAM" : text;
        }
        public static Color ColorOf(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        public static int Pack(Color color) => (Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255) << 16) |
            (Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255) << 8) | Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255);
        private static float Linear(float c) => c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f);
        private static float Luminance(Color c) => .2126f * Linear(c.r) + .7152f * Linear(c.g) + .0722f * Linear(c.b);
        public static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + .05f) / (Mathf.Min(x, y) + .05f);
        }
        public static Color Ink(int fabric, int trim)
        {
            Color background = ColorOf(fabric), preferred = ColorOf(trim);
            if (Contrast(background, preferred) >= 4.5f) return preferred;
            return Contrast(background, Color.black) >= Contrast(background, Color.white) ? Color.black : Color.white;
        }
        public static string PatternLabel(UniformPattern pattern) =>
            pattern == UniformPattern.Pinstripe ? "세로 줄무늬" : pattern == UniformPattern.ContrastSleeves ? "배색 소매" :
            pattern == UniformPattern.SidePanel ? "사이드 라인" : "클래식";

        public static UniformSet Defaults(GameSession session, int slot)
        {
            var c = session.League.Clubs[slot];
            var identity = StartingClubCatalog.Get(c.OriginalIndex);
            int i = identity.Index;
            bool own = slot == 0;
            // A custom-founded club starts with its own selected color and name, not Hangang branding.
            bool custom = own && (!string.Equals(session.ClubName, identity.Name, StringComparison.Ordinal) ||
                Pack(session.ClubColor) != Pack(identity.Color) || session.HomeCity != identity.City);
            int main = Pack(own ? session.ClubColor : identity.Color);
            int awayFabric = custom ? main : AwayFabric[i];
            int awayTrim = custom ? (Contrast(ColorOf(main), Color.white) >= 4.5f ? 0xF6F5F1 : 0x172136) : AwayTrim[i];
            return new UniformSet
            {
                Home = new UniformDesign { FabricRgb = HomeFabric[i], TrimRgb = main, Pattern = HomePattern[i],
                    Wordmark = SafeWordmark(custom ? session.ClubName : HomeMarks[i]) },
                Away = new UniformDesign { FabricRgb = awayFabric, TrimRgb = awayTrim, Pattern = AwayPattern[i],
                    Wordmark = SafeWordmark(custom ? session.HomeCity : AwayMarks[i]) }
            };
        }

        // This returns copies: rivals and archived previews cannot be modified through an editor draft.
        public static UniformSet ForClub(GameSession session, int slot)
        {
            if (slot == 0 && session.Uniforms != null && session.Uniforms.IsValid()) return session.Uniforms.Copy();
            return Defaults(session, slot);
        }
        public static bool Apply(GameSession session, bool away, UniformDesign design)
        {
            if (session == null || design == null || !design.IsValid()) return false;
            var set = ForClub(session, 0);
            if (away) set.Away = design.Copy(); else set.Home = design.Copy();
            session.Uniforms = set;
            return true;
        }
        public static UniformSnapshot Capture(GameSession session, PlayerData player) => new UniformSnapshot
        { Design = ForClub(session, 0).Home, PlayerName = player.Name, JerseyNumber = player.JerseyNumber };
    }
}
