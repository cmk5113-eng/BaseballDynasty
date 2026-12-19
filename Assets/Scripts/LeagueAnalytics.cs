using System;
using System.Linq;

namespace BaseballDynasty
{
    // All values are derived from the selected season's existing records; no serialized fields.
    // Fixed wOBA weights and scale are a game approximation, not official park-adjusted wRC+.
    public sealed class LeagueAnalytics
    {
        public readonly float LeagueEra, LeagueWoba, RunsPerPA, FipConstant;
        public LeagueAnalytics(LeagueSeason season)
        {
            var batting = new BattingLine();
            var pitching = new PitchingLine();
            foreach (var record in season.Players.Values)
            {
                batting.Add(record.Batting);
                pitching.Add(record.Pitching);
            }
            LeagueEra = pitching.ERA;
            LeagueWoba = batting.WeightedOnBase;
            // Box score runs exclude administrative forfeit scores.
            RunsPerPA = Ratio(batting.R, batting.PA);
            FipConstant = pitching.Outs > 0 ? LeagueEra - FipComponent(pitching) : 3.10f;
        }
        public static float Ratio(int numerator, int denominator) => denominator <= 0 ? 0f : (float)numerator / denominator;
        public static float Iso(BattingLine b) => b.SLG - b.AVG;
        public static int BallsInPlay(BattingLine b) => Math.Max(0, b.AB - b.K - b.HR + b.SF);
        public static float Babip(BattingLine b) => Ratio(b.H - b.HR, BallsInPlay(b));
        public static float PerNine(int events, int outs) => outs <= 0 ? 0f : 27f * events / outs;
        private static float FipComponent(PitchingLine p) => p.Outs <= 0 ? 0f :
            3f * (13f * p.HR + 3f * (p.BB + p.HBP) - 2f * p.K) / p.Outs;
        public float Fip(PitchingLine p) => p.Outs <= 0 ? 0f : FipComponent(p) + FipConstant;
        public float EraMinus(PitchingLine p) => p.Outs <= 0 || LeagueEra <= 0f ? 0f : 100f * p.ERA / LeagueEra;
        public int WrcPlus(BattingLine b)
        {
            if (b.PA <= 0) return 0;
            if (RunsPerPA <= 0f) return 100;
            return (int)Math.Round(100f * ((b.WeightedOnBase - LeagueWoba) / 1.20f + RunsPerPA) / RunsPerPA);
        }
    }

    public readonly struct ContactHitRates
    {
        public readonly float Single, Double, Triple;
        public ContactHitRates(float single, float dbl, float triple)
        { Single = single; Double = dbl; Triple = triple; }
    }

    public static class PlateAppearanceModel
    {
        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

        // Baseline BABIP is tuned to approximately .298 for neutral players. Fielding and speed
        // affect balls in play, while walks, strikeouts and home runs retain their separate rates.
        public static ContactHitRates ContactHits(float k, float bb, float hbp, float hr, float contact,
            float stuff, float fielding, int speed, float platoon, bool home, float doubleWeight, float tripleWeight)
        {
            float inPlay = Clamp(1f - k - bb - hbp - hr, 0f, 1f);
            float babip = Clamp(.298f + (contact - 68f) * .0030f - (stuff - 68f) * .0012f
                - (fielding - 13f) * .0011f + (speed - 68f) * .0006f
                + platoon + (home ? .008f : 0f), .15f, .46f);
            float hit = inPlay * babip;
            float doubles = Math.Max(0f, doubleWeight);
            float triples = Math.Max(0f, tripleWeight);
            float total = .159f + doubles + triples;
            float d = hit * doubles / total, t = hit * triples / total;
            return new ContactHitRates(Math.Max(0f, hit - d - t), d, t);
        }
        public static float ExtraBaseChance(float baseline, int speed, int outs) =>
            Clamp(baseline + (speed - 68f) * .005f + (outs == 2 ? .10f : 0f), .12f, .90f);
        public static float DoublePlayChance(int batterSpeed, int runnerSpeed, float fielding) =>
            Clamp(.12f - (batterSpeed - 68f) * .0025f - (runnerSpeed - 68f) * .001f + (fielding - 13f) * .0015f, .035f, .25f);
        public static float SacrificeFlyChance(int power, int runnerSpeed) =>
            Clamp(.19f + (power - 68f) * .0015f + (runnerSpeed - 68f) * .003f, .07f, .36f);
    }
}
