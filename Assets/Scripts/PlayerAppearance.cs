using System;
using UnityEngine;

namespace BaseballDynasty
{
    // Cosmetic, persistent part IDs. They are deliberately independent of ability, nationality and match RNG.
    public sealed class PlayerAppearance
    {
        public int Seed, Skin, HairColor, EyeColor, Face, Hair, Brows, Eyes, Nose, Mouth, Beard, Build;
        public bool IsValid() => In(Skin, AppearanceRules.SkinColors.Length) && In(HairColor, AppearanceRules.HairColors.Length) &&
            In(EyeColor, AppearanceRules.EyeColors.Length) && In(Face,5) && In(Hair,9) && In(Brows,4) && In(Eyes,4) &&
            In(Nose,4) && In(Mouth,4) && In(Beard,5) && In(Build,3);
        private static bool In(int index,int count) => index>=0 && index<count;
        public PlayerAppearance Copy() => (PlayerAppearance)MemberwiseClone();
        public string PartsKey => Skin+"|"+HairColor+"|"+EyeColor+"|"+Face+"|"+Hair+"|"+Brows+"|"+Eyes+"|"+Nose+"|"+Mouth+"|"+Beard+"|"+Build;
    }

    // Saved photo at an event, rather than a reference that may later be changed.
    public sealed class AppearanceSnapshot
    {
        public PlayerAppearance Face;
        public int Age;
        public bool IsValid() => Face!=null && Face.IsValid() && Age>0;
    }

    public static class AppearanceRules
    {
        public static readonly int[] SkinColors = { 0xF1D1B2, 0xE4B895, 0xD7A781, 0xC89168, 0xB87F57,
            0xA16C49, 0x8D593F, 0x714731, 0x553428 };
        public static readonly int[] HairColors = { 0x201A1B, 0x2F2522, 0x453024, 0x62442D, 0x86533A, 0xAD8353, 0xD0AF77 };
        public static readonly int[] EyeColors = { 0x3C2A21, 0x654731, 0x846943, 0x566B56, 0x526C82 };

        public static PlayerAppearance Generate(int seed)
        {
            var rng=new GameRandom(seed);
            // Diversity is sampled from the same pool for all players. No nationality-to-appearance mapping.
            int hairRoll=rng.Next(100), eyeRoll=rng.Next(100), beardRoll=rng.Next(100);
            return new PlayerAppearance
            {
                Seed=seed, Skin=rng.Next(SkinColors.Length), Face=rng.Next(5), Hair=rng.Next(9),
                HairColor=hairRoll<68?rng.Next(3):hairRoll<93?rng.Next(3,5):rng.Next(5,7),
                EyeColor=eyeRoll<77?rng.Next(3):rng.Next(3,5),
                Brows=rng.Next(4), Eyes=rng.Next(4), Nose=rng.Next(4), Mouth=rng.Next(4),
                Beard=beardRoll<58?0:beardRoll<78?1:rng.Next(2,5), Build=rng.Next(3)
            };
        }

        // Only assign once. A separately seeded stream cannot advance game simulation RNG.
        // The serial/class year enhances uniqueness for newly created players; legacy players are assigned on decode.
        public static PlayerAppearance Ensure(PlayerData player,int salt=0)
        {
            if(player==null)return Generate(0);
            if(player.Appearance!=null && player.Appearance.IsValid())return player.Appearance;
            int seed;
            unchecked
            {
                seed=GameRandom.StableHash((player.Name??"")+"|"+(player.PrimaryPosition??"")) ^ 0x3F6D2A19;
                seed=seed*397 + salt;
                // Generated players have a creation serial. Only legacy records need a
                // fallback fingerprint to distinguish previously unidentified namesakes.
                if(salt==0)
                {
                    seed=seed*397 + player.Age;
                    seed=seed*397 + player.Growth;
                    seed=seed*397 + player.Durability;
                    seed=seed*397 + player.Consistency;
                    seed=seed*397 + player.Clutch;
                }
            }
            player.Appearance=Generate(seed);
            return player.Appearance;
        }
        public static AppearanceSnapshot Capture(PlayerData player) => new AppearanceSnapshot
            { Face=Ensure(player).Copy(), Age=Math.Max(1,player.Age) };
        public static float GrayAmount(PlayerAppearance profile,int age)
        {
            int start=31+(int)(unchecked((uint)profile.Seed)%8u);
            return Mathf.Clamp01((age-start)/23f);
        }
        public static Color HairAtAge(PlayerAppearance profile,int age)
        {
            Color original=UniformCatalog.ColorOf(HairColors[profile.HairColor]);
            return Color.Lerp(original,new Color(.69f,.68f,.65f),GrayAmount(profile,age)*.72f);
        }
        public static float AgeLines(int age)=>Mathf.Clamp01((age-31)/19f);
    }
}
