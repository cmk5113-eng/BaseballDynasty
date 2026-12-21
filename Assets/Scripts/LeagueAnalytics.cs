using System;
using System.Linq;
using System.Collections.Generic;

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

    // Game WAR: computed from recorded outcomes, never from hidden player ability or scouting stars.
    // The replacement team baseline is fixed at .294, with 57% of the available WAR
    // assigned to position players and 43% to pitchers. No replacement players are generated.
    public sealed class LeagueWarModel
    {
        public const float ReplacementWinPct = .294f;
        public const float BatterShare = .57f;
        public const int ReferencePA = 600;
        public const float StarterWeight = .12f, RelieverWeight = .03f;
        public readonly float RunsPerWin, LeagueRunsPerNine, ReplacementWins, BatterReplacementWinsPerPA;
        public readonly float StarterReplacementWinsPerNine, RelieverReplacementWinsPerNine;
        public readonly bool HasLeagueSample;
        private readonly float _leagueWoba, _leagueEra, _fipConstant, _leagueRunsPerPA;
        private readonly float _positionRunsPerPA, _stealRunsPerPA;
        private readonly Dictionary<string, FieldingLine> _fieldingByPosition = new();

        public LeagueWarModel(LeagueSeason season, LeagueAnalytics analytics = null)
        {
            analytics = analytics ?? new LeagueAnalytics(season);
            _leagueWoba = analytics.LeagueWoba;
            _leagueEra = analytics.LeagueEra;
            _fipConstant = analytics.FipConstant;
            _leagueRunsPerPA = analytics.RunsPerPA;
            int pa = 0, outs = 0, runs = 0;
            float positionalRuns = 0f, stealRuns = 0f, weightedPitchingGames = 0f;
            foreach (var r in season.Players.Values)
            {
                pa += r.Batting.PA;
                outs += r.Pitching.Outs;
                runs += r.Pitching.R;
                positionalRuns += RawPositionRuns(r);
                stealRuns += RawStealRuns(r.Batting);
                if (r.FieldingByPosition != null)
                    foreach (var pair in r.FieldingByPosition)
                    {
                        if (!_fieldingByPosition.TryGetValue(pair.Key, out var fielding))
                        { fielding = new FieldingLine(); _fieldingByPosition.Add(pair.Key, fielding); }
                        fielding.Add(pair.Value);
                    }
                weightedPitchingGames += r.Pitching.Outs / 27f * RoleWeight(r);
            }
            HasLeagueSample = pa > 0 && outs > 0;
            LeagueRunsPerNine = outs > 0 ? 27f * runs / outs : 4.5f;
            RunsPerWin = Math.Max(6f, Math.Min(16f, 3f + 1.5f * LeagueRunsPerNine));
            // Two team games per completed game. Forfeits have no player production.
            // The innings-equivalent fallback also supports analytical fixtures without a schedule.
            int played = Math.Max(0, season.GamesPlayed - season.Schedule.Count(g => g.Played && g.Forfeit));
            float teamGames = played > 0 ? 2f * played : outs / 27f;
            ReplacementWins = teamGames * (.5f - ReplacementWinPct);
            BatterReplacementWinsPerPA = pa > 0 && teamGames > 0 ? ReplacementWins * BatterShare / pa : 2f / ReferencePA;
            float pitchingScale = weightedPitchingGames > 0 && teamGames > 0
                ? ReplacementWins * (1f - BatterShare) / weightedPitchingGames : 1f;
            StarterReplacementWinsPerNine = StarterWeight * pitchingScale;
            RelieverReplacementWinsPerNine = RelieverWeight * pitchingScale;
            // Center the available positional and steal approximations across the league.
            _positionRunsPerPA = pa > 0 ? positionalRuns / pa : 0f;
            _stealRunsPerPA = pa > 0 ? stealRuns / pa : 0f;
        }

        // Full-season values are adapted to the game's 144-game schedule.
        // Position is taken from actual defensive outs, not the current primary position.
        public static float PositionRunsPerSeason(string position)
        {
            switch (position)
            {
                case "C": return 12.5f;
                case "SS": return 7.5f;
                case "2B": case "3B": case "CF": return 2.5f;
                case "LF": case "RF": return -7.5f;
                case "1B": return -12.5f;
                case "DH": return -17.5f;
                default: return 0f;
            }
        }
        private static float RawPositionRuns(SeasonPlayerRecord r)
        {
            float value = PositionRunsPerSeason("DH") * r.DhPA / ReferencePA;
            foreach (var entry in r.PositionOuts)
                if (entry.Key != "DH")
                    value += PositionRunsPerSeason(entry.Key) * entry.Value / (27f * LeagueSeason.GamesPerTeam);
            return value;
        }
        private static float RawStealRuns(BattingLine b) => .2f * b.SB - .4f * b.CS;
        private static float StarterShare(SeasonPlayerRecord r) => r.PitchingGames > 0
            ? Math.Max(0f, Math.Min(1f, (float)r.Pitching.Starts / r.PitchingGames))
            : (r.Pitching.Starts > 0 ? 1f : 0f);
        private static float RoleWeight(SeasonPlayerRecord r) =>
            RelieverWeight + (StarterWeight - RelieverWeight) * StarterShare(r);

        public static bool HasBatting(SeasonPlayerRecord r) =>
            r != null && (r.Batting.PA > 0 || r.DhPA > 0 || r.PositionOuts.Any(x => x.Value > 0) || HasFielding(r));
        public static bool HasPitching(SeasonPlayerRecord r) =>
            r != null && (r.PitchingGames > 0 || r.Pitching.Outs > 0);

        public float BattingRuns(SeasonPlayerRecord r) => (r.Batting.WeightedOnBase - _leagueWoba) * r.Batting.PA / 1.20f;
        public float BaserunningRuns(SeasonPlayerRecord r) => RawStealRuns(r.Batting) - _stealRunsPerPA * r.Batting.PA;
        public float PositionalRuns(SeasonPlayerRecord r) => RawPositionRuns(r) - _positionRunsPerPA * r.Batting.PA;
        public static bool HasFielding(SeasonPlayerRecord r) => r != null && r.Batting.Defense != null &&
            (r.Batting.Defense.Chances > 0 || r.Batting.Defense.SecondaryChances > 0);
        // Center by actual position and opportunity type. This keeps league fielding runs
        // at zero and does not reallocate the league's 57/43 WAR replacement pool.
        public float FieldingRuns(SeasonPlayerRecord r)
        {
            if (r == null || r.FieldingByPosition == null) return 0f;
            float runs = 0f;
            foreach (var pair in r.FieldingByPosition)
            {
                if (!_fieldingByPosition.TryGetValue(pair.Key, out var league)) continue;
                var f = pair.Value;
                runs += f.RangeRuns - (league.Chances > 0 ? league.RangeRuns / league.Chances * f.Chances : 0f);
                runs += f.SecondaryRuns - (league.SecondaryChances > 0 ? league.SecondaryRuns / league.SecondaryChances * f.SecondaryChances : 0f);
            }
            return runs;
        }
        public float FieldingWar(SeasonPlayerRecord r) => FieldingRuns(r) / RunsPerWin;
        public float BatterReplacementRuns(SeasonPlayerRecord r) => BatterReplacementWinsPerPA * r.Batting.PA * RunsPerWin;
        public float PitcherReplacementRuns(SeasonPlayerRecord r)
        {
            float share = StarterShare(r);
            return (StarterReplacementWinsPerNine * share + RelieverReplacementWinsPerNine * (1f - share))
                * r.Pitching.Outs / 27f * RunsPerWin;
        }
        public float PitchingRuns(SeasonPlayerRecord r)
        {
            var p = r.Pitching;
            // Algebraic FIP run difference: properly charges HR/BB/HBP even in a zero-out appearance.
            return (_leagueEra - _fipConstant) * p.Outs / 27f -
                (13f * p.HR + 3f * (p.BB + p.HBP) - 2f * p.K) / 9f;
        }
        public float BattingWar(SeasonPlayerRecord r) => !HasBatting(r) ? 0f :
            (BattingRuns(r) + BaserunningRuns(r) + FieldingRuns(r) + PositionalRuns(r) + BatterReplacementRuns(r)) / RunsPerWin;
        public float PitchingWar(SeasonPlayerRecord r) => !HasPitching(r) ? 0f :
            (PitchingRuns(r) + PitcherReplacementRuns(r)) / RunsPerWin;
        public float War(SeasonPlayerRecord r) => BattingWar(r) + PitchingWar(r);

        // Synthetic WAR=0 targets, assuming neutral baserunning and one full season at the listed position.
        public float ReplacementWrcPlus(string position)
        {
            float rpa = _leagueRunsPerPA > 0f ? _leagueRunsPerPA : .12f;
            float positionRuns = PositionRunsPerSeason(position) - _positionRunsPerPA * ReferencePA;
            return 100f * (1f - (BatterReplacementWinsPerPA * ReferencePA * RunsPerWin + positionRuns) / (ReferencePA * rpa));
        }
        // ERA-like FIP target for a WAR=0 pitcher with that role; not a hard ERA cap.
        public float ReplacementFip(bool starter) => (HasLeagueSample ? _leagueEra : 4.5f) +
            RunsPerWin * (starter ? StarterReplacementWinsPerNine : RelieverReplacementWinsPerNine);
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

        public static bool IsOutfield(string position) => position == "LF" || position == "CF" || position == "RF";
        public static bool IsInfield(string position) => position == "1B" || position == "2B" || position == "3B" || position == "SS";
        // Simplified spray weights by position; hand changes pull-side opportunity, not skill.
        public static float FielderWeight(string position, string batSide)
        {
            float weight = position switch
            {
                "C" => 2f, "1B" => 8f, "2B" => 14f, "SS" => 18f, "3B" => 12f,
                "LF" => 15f, "CF" => 17f, "RF" => 14f, _ => 0f
            };
            bool leftField = position == "SS" || position == "3B" || position == "LF";
            bool rightField = position == "1B" || position == "2B" || position == "RF";
            if (batSide == "우") weight *= leftField ? 1.12f : rightField ? .88f : 1f;
            else if (batSide == "좌") weight *= rightField ? 1.12f : leftField ? .88f : 1f;
            return weight;
        }
        // Small context offsets for typical difficulty of balls assigned to each position.
        public static float PositionDifficulty(string position) => position switch
        {
            "C" => 25f, "1B" => 10f, "2B" => 5f, "SS" => -5f, "3B" => -8f,
            "LF" => -5f, "CF" => -3f, "RF" => -4f, _ => 0f
        };
        public static float IndividualFieldingFit(float positionFit, int athleticism) =>
            20f + (positionFit - 20f) * 2.2f + (athleticism - 68f) * 1.4f;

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
