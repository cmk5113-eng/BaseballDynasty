using System;
using System.Globalization;
using System.Linq;

namespace BaseballDynasty
{
    // A tier is the number of half-stars, not a hidden player ability.
    public readonly struct ScoutStarRating
    {
        public readonly int Current, Potential;
        public ScoutStarRating(int current, int potential)
        {
            Current = Math.Max(1, Math.Min(10, current));
            Potential = Math.Max(Current, Math.Min(10, potential));
        }
    }

    public static class ScoutingStars
    {
        public static int Tier(int estimate) => Math.Max(1, Math.Min(10, (estimate + 9) / 10));
        public static string Label(int tier) => (Math.Max(1, Math.Min(10, tier)) / 2f).ToString("0.0", CultureInfo.InvariantCulture);
        public static int Seed(PlayerData p) => GameRandom.StableHash(p.Name + "|" + p.PrimaryPosition + "|" + p.DraftEntrySeason + "|" + p.Nationality);
        public static int Error(int quality, int depth) => Math.Max(3, 24 - Math.Max(1, Math.Min(100, quality)) / 5 - (depth - 1) * 4);
        public static int Estimate(int value, int seed, int slot, int error)
        {
            var rng = new GameRandom(unchecked(seed + slot * 7919));
            return Math.Max(1, Math.Min(100, value + (int)Math.Round((rng.NextDouble() * 2 - 1) * error)));
        }

        public static int[] CoreValues(PlayerData p) => p.IsPitcher
            ? new[] { p.Stuff, p.Control, p.Velocity, p.Stamina }
            : new[] { p.Contact, p.Power, p.Discipline, p.Athleticism };

        public static ScoutStarRating EstimateRating(PlayerData p, int quality, int depth, int seed)
        {
            int error = Error(quality, depth);
            var values = CoreValues(p);
            int current = (int)Math.Round(values.Select((v, i) => Estimate(v, seed, i, error)).Average());
            int rawCurrent = (int)Math.Round(values.Average());
            int ceiling = p.PotentialOverall > 0 ? p.PotentialOverall :
                rawCurrent + Math.Max(0, 30 - p.Age) * Math.Max(0, p.Growth - 35) / 45;
            int potential = Estimate(Math.Min(100, Math.Max(rawCurrent, ceiling)), seed, 4, error + 4);
            return new ScoutStarRating(Tier(current), Tier(Math.Max(current, potential)));
        }

        // Previous saves stored S–E strings. Convert their band midpoint, never
        // infer a historical observation directly from the player's true attributes.
        public static int ReadTier(string value)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float stars) &&
                stars >= .5f && stars <= 5f)
                return Math.Max(1, Math.Min(10, (int)Math.Round(stars * 2f)));
            switch (value)
            {
                case "S": return Tier(94);
                case "A": return Tier(83);
                case "B": return Tier(73);
                case "C": return Tier(63);
                case "D": return Tier(53);
                case "E": return Tier(24);
                default: return 0;
            }
        }

        public static ScoutStarRating Get(GameSession session, PlayerData p, int? quality = null)
        {
            var report = session.Scouting.Latest(p);
            if (report != null)
            {
                int current = ReadTier(report.Current), potential = ReadTier(report.Potential);
                if (current != 0 && potential != 0) return new ScoutStarRating(current, potential);
            }
            var draft = session.Draft.Prospects.FirstOrDefault(c => ReferenceEquals(c.Player, p) &&
                !session.Draft.History.Any(h => h.Prospect == c && h.ClassYear == session.Draft.ClassYear));
            if (draft != null) return session.Draft.StarRating(draft, quality ?? ScoutingData.FieldEvaluation(session));
            // A free, coarse estimate is stable between UI redraws; paid reports
            // are dated snapshots and supersede it until observed again.
            return EstimateRating(p, quality ?? ScoutingData.FieldEvaluation(session), 0, Seed(p));
        }
    }
}
