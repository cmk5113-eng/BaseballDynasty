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
        public readonly string Name, City;
        public readonly Color Color;
        public StartingClub(int index, string name, string city, int seats, Color color)
        {
            Index = index; Name = name; City = city; StadiumSeats = seats; Color = color;
        }
        public RosterData GenerateRoster() => PlayerGenerator.Generate(20270101 + Index * 7919, Index * 50);
    }

    public static class StartingClubCatalog
    {
        private static readonly StartingClub[] Clubs =
        {
            new StartingClub(0, "한강 유니온즈", "서울", 24000, new Color(.10f, .33f, .72f)),
            new StartingClub(1, "부산 마리너스", "부산", 25000, new Color(.08f, .37f, .55f)),
            new StartingClub(2, "대구 라이온하츠", "대구", 22000, new Color(.71f, .23f, .13f)),
            new StartingClub(3, "인천 하버스", "인천", 17500, new Color(.12f, .49f, .53f)),
            new StartingClub(4, "광주 선더스", "광주", 28000, new Color(.67f, .14f, .23f)),
            new StartingClub(5, "대전 이글윙즈", "대전", 21000, new Color(.70f, .38f, .07f)),
            new StartingClub(6, "수원 스텔라스", "수원", 16000, new Color(.40f, .23f, .65f)),
            new StartingClub(7, "창원 다이노포스", "창원", 23000, new Color(.15f, .43f, .30f)),
            new StartingClub(8, "서울 메트로스", "서울", 19000, new Color(.29f, .33f, .46f)),
            new StartingClub(9, "고양 피닉스", "고양", 26000, new Color(.61f, .27f, .42f))
        };
        public static IReadOnlyList<StartingClub> All => Array.AsReadOnly(Clubs);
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
