using System;
using System.Collections.Generic;
using UnityEngine;

namespace BaseballDynasty
{
    // Existing fictional league identities. Index is permanent; league slot 0
    // is reserved for the human owner regardless of the chosen identity.
    public sealed class StartingClub
    {
        public readonly int Index, StadiumSeats;
        public readonly string Name, City, EmblemKey, LegacyName;
        public readonly Color Color, LegacyColor;
        public StartingClub(int index, string name, string city, int seats, Color color,
            string emblemKey = null, string legacyName = null, Color? legacyColor = null)
        {
            Index = index; Name = name; City = city; StadiumSeats = seats; Color = color;
            EmblemKey = emblemKey; LegacyName = legacyName ?? name; LegacyColor = legacyColor ?? color;
        }
        public RosterData GenerateRoster() => PlayerGenerator.Generate(20270101 + Index * 7919, Index * 50);
    }

    public static class StartingClubCatalog
    {
        private static readonly StartingClub[] Clubs =
        {
            new StartingClub(0, "한강 유니온즈", "서울", 24000, new Color(.10f, .33f, .72f), "HangangUnions"),
            new StartingClub(1, "부산 마리너즈", "부산", 25000, new Color(.08f, .38f, .47f), "BusanMariners",
                "부산 마리너스", new Color(.08f, .37f, .55f)),
            new StartingClub(2, "대구 피닉스", "대구", 22000, new Color(.75f, .20f, .08f), "DaeguPhoenix",
                "대구 라이온하츠", new Color(.71f, .23f, .13f)),
            new StartingClub(3, "인천 파이오니어즈", "인천", 17500, new Color(.82f, .28f, .07f), "IncheonPioneers",
                "인천 하버스", new Color(.12f, .49f, .53f)),
            new StartingClub(4, "광주 선더스", "광주", 28000, new Color(.08f, .24f, .55f), "GwangjuThunders",
                "광주 선더스", new Color(.67f, .14f, .23f)),
            new StartingClub(5, "대전 울브스", "대전", 21000, new Color(.20f, .37f, .56f), "DaejeonWolves",
                "대전 이글윙즈", new Color(.70f, .38f, .07f)),
            new StartingClub(6, "수원 가디언즈", "수원", 16000, new Color(.07f, .34f, .24f), "SuwonGuardians",
                "수원 스텔라스", new Color(.40f, .23f, .65f)),
            new StartingClub(7, "창원 나이츠", "창원", 23000, new Color(.64f, .10f, .15f), "ChangwonKnights",
                "창원 다이노포스", new Color(.15f, .43f, .30f)),
            new StartingClub(8, "서울 로열스", "서울", 19000, new Color(.30f, .13f, .50f), "SeoulRoyals",
                "서울 메트로스", new Color(.29f, .33f, .46f)),
            new StartingClub(9, "고양 스텔라스", "고양", 26000, new Color(.43f, .22f, .68f), "GoyangStellars",
                "고양 피닉스", new Color(.61f, .27f, .42f))
        };
        public static IReadOnlyList<StartingClub> All => Array.AsReadOnly(Clubs);
        // The selection screen follows the presentation order without changing the
        // permanent original indices used by saves, rosters, venues and schedules.
        public static IReadOnlyList<int> SelectionOrder { get; } =
            Array.AsReadOnly(new[] { 8, 0, 3, 1, 5, 7, 4, 9, 6, 2 });

        // Run only after a save has passed its original header/payload validation.
        // The old default brands are replaced by identity, not by free-text search.
        // Custom names, colors, explicitly saved uniforms and historical strings stay intact.
        public static void RefreshDefaultBranding(GameSession session)
        {
            if (session?.League?.Clubs == null) return;
            foreach (var club in session.League.Clubs)
            {
                if (club.OriginalIndex < 0 || club.OriginalIndex >= Clubs.Length) continue;
                var identity = Get(club.OriginalIndex);
                if (club.Rival == null)
                {
                    if (session.ClubName != identity.LegacyName) continue;
                    session.ClubName = identity.Name;
                    if (session.ClubColor == identity.LegacyColor) session.ClubColor = identity.Color;
                }
                // A rare custom club may already use the new rival name. Keep
                // that rival's former identity text rather than duplicate names.
                else if (club.Rival.Name == identity.LegacyName && session.ClubName != identity.Name)
                    club.Rival.Name = identity.Name;
            }
        }

        public static StartingClub Get(int index)
        {
            if (index < 0 || index >= Clubs.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return Clubs[index];
        }

        // Swap the chosen club with the original club-0 identity. The mapping
        // is its own inverse, so both original-index and runtime-slot lookup
        // use the same method without losing any of the other nine clubs.
        public static int SwapSlot(int index, int ownerIndex)
        {
            Get(index); Get(ownerIndex);
            return index == 0 ? ownerIndex : index == ownerIndex ? 0 : index;
        }
    }
}
