using System;
using System.Linq;
using System.Collections.Generic;

namespace BaseballDynasty
{
    public enum WeatherRegion { Capital, Busan, Daegu, Jeolla, Chungcheong }
    public enum GameWeather { Clear, Cloudy, Rain, Snow }

    // Historical snapshot per played game. All factors use 1.00 as neutral.
    public sealed class GameEnvironment
    {
        public string City, ParkName;
        public WeatherRegion Region;
        public GameWeather Weather;
        public bool Dome;
        public float TemperatureC, WindMps, WindOutMps, RainChance;
        public float ParkRuns, ParkHR, ParkHits, ParkDoubles, ParkTriples;
        public float EffectiveRuns, EffectiveHR, EffectiveHits, EffectiveDoubles, EffectiveTriples, WalkFactor, FatigueFactor;
        public string WeatherName => Weather == GameWeather.Rain ? "비" : Weather == GameWeather.Snow ? "눈" : Weather == GameWeather.Cloudy ? "흐림" : "맑음";
        public string WeatherShort => (Dome ? "돔·" : "") + WeatherName + " " + TemperatureC.ToString("0") + "°";
        public string WindLabel => WindMps.ToString("0.0") + "m/s / " + (WindOutMps > .3f ? "외야 방향" : WindOutMps < -.3f ? "내야 방향" : "옆바람");
        public string Detail => ParkName + " · " + ParkWeatherModel.RegionName(Region) + (Dome ? " (돔, 외부 날씨)" : "") +
            "\n" + WeatherName + " / " + TemperatureC.ToString("0.0") + "°C / " + WindLabel +
            "\n구장 PF: 득점 " + (ParkRuns*100f).ToString("0") + " · 홈런 " + (ParkHR*100f).ToString("0") +
            " · 비HR 안타 " + (ParkHits*100f).ToString("0") + " · 2루타 " + (ParkDoubles*100f).ToString("0") + " · 3루타 " + (ParkTriples*100f).ToString("0") +
            "\n경기 환경 PF: 득점 " + (EffectiveRuns*100f).ToString("0") + " · 홈런 " + (EffectiveHR*100f).ToString("0") +
            " · 비HR 안타 " + (EffectiveHits*100f).ToString("0");
    }

    public static class ParkWeatherModel
    {
        // Fictional park settings keyed by permanent starting-club identity, not runtime slot.
        // Columns: HR, non-HR hit, doubles, triples. One fictional dome (Seoul Metros).
        private static readonly float[,] ParkFactors = {
            {.88f,.98f,1.03f,1.09f}, {1.12f,1.00f,.96f,.92f}, {1.19f,1.02f,1.02f,.92f},
            {1.15f,1.01f,.98f,.93f}, {1.00f,1.01f,1.04f,1.05f}, {.98f,.98f,1.02f,1.01f},
            {1.05f,1.01f,.98f,.98f}, {.91f,.99f,1.03f,1.06f}, {.92f,.98f,1.00f,.95f}, {.90f,.97f,.99f,1.05f}
        };
        // Game climate calibration inspired by 1991–2020 Korean climate normals.
        // These are rounded simulation inputs, not a live forecast or measured daily probabilities.
        private static readonly float[,] MonthlyTemperature = {
            {-2,1,6,13,18,23,25,26,22,15,8,0},
            {4,5,9,14,18,21,25,26,23,18,12,6},
            {1,4,8,15,20,23,27,27,23,17,10,3},
            {1,3,8,13,19,23,26,27,23,17,10,3},
            {-1,1,7,13,19,23,26,26,22,15,8,1}
        };
        private static readonly float[,] MonthlyRain = {
            {.10f,.12f,.13f,.20f,.21f,.28f,.47f,.43f,.28f,.15f,.15f,.12f},
            {.12f,.15f,.19f,.24f,.27f,.38f,.43f,.32f,.28f,.18f,.15f,.12f},
            {.09f,.10f,.12f,.16f,.19f,.24f,.34f,.33f,.24f,.13f,.12f,.10f},
            {.15f,.16f,.18f,.20f,.25f,.36f,.43f,.37f,.27f,.16f,.16f,.15f},
            {.12f,.12f,.14f,.20f,.23f,.30f,.42f,.38f,.25f,.15f,.15f,.13f}
        };
        private static readonly float[] RegionalWind = {2.6f,3.6f,1.9f,2.7f,2.2f};
        private static float Clamp(float x,float low,float high)=>Math.Max(low,Math.Min(high,x));
        private static bool ContainsAny(string city,params string[] names)=>names.Any(n=>city.Contains(n));
        public static WeatherRegion RegionForCity(string city)
        {
            city=city??"";
            if (ContainsAny(city,"부산","울산","창원","김해","양산","진주","거제","통영","경남","경상남")) return WeatherRegion.Busan;
            if (ContainsAny(city,"대구","경북","경상북","포항","구미","경산","경주","안동","영천","김천")) return WeatherRegion.Daegu;
            if (ContainsAny(city,"경기도","경기 광주")) return WeatherRegion.Capital;
            if (ContainsAny(city,"광주","전라","전주","전남","전북","목포","군산","여수","순천","익산","나주","제주")) return WeatherRegion.Jeolla;
            if (ContainsAny(city,"대전","세종","충청","충남","충북","천안","청주","충주","아산","예산","홍성","서산","당진","공주","보령","논산","태안","제천")) return WeatherRegion.Chungcheong;
            if (ContainsAny(city,"서울","경기","인천","수원","고양","성남","용인","안양","부천","화성","평택","파주","김포","의정부","남양주","시흥","광명","안산","과천","하남","구리","이천","오산","군포","양주","포천","동두천","강원","춘천","원주","강릉","속초")) return WeatherRegion.Capital;
            return WeatherRegion.Chungcheong;
        }
        public static string RegionName(WeatherRegion region) => region switch
        {
            WeatherRegion.Capital=>"수도권", WeatherRegion.Busan=>"부산권", WeatherRegion.Daegu=>"대구권",
            WeatherRegion.Jeolla=>"전라권", _=>"충청권"
        };
        // Approximate expected run environment from independent event factors.
        // Weather and park effects use the same multipliers applied in the match engine.
        public static float RunFactor(float hr,float hit,float dbl,float triple,float walk=1f) =>
            Clamp(1f+.45f*(hr-1f)+.60f*(hit-1f)+.10f*(dbl-1f)+.04f*(triple-1f)+.14f*(walk-1f),.75f,1.30f);

        public static GameEnvironment Create(LeagueClub home, FacilityData facilities, DateTime date,bool futures=false)
        {
            int index=home.OriginalIndex>=0&&home.OriginalIndex<StartingClubCatalog.All.Count?home.OriginalIndex:
                home.Id>=0&&home.Id<StartingClubCatalog.All.Count?home.Id:0;
            var identity=StartingClubCatalog.Get(index);
            var venue=home.Id==0?facilities?.VenueAt(date):null;
            string baseCity=home.Id==0&&!string.IsNullOrWhiteSpace(facilities?.BaseStadiumCity)?facilities.BaseStadiumCity:identity.City;
            string city=venue?.City??baseCity;
            // A relocated/new venue is a balanced outdoor park; futures parks are also neutral.
            bool original=!futures&&venue==null&&baseCity==identity.City;
            var env=new GameEnvironment{City=city,ParkName=futures?city+" 퓨처스 구장":venue?.Name??(original?identity.Name+" 홈구장":city+" 야구장"),
                Region=RegionForCity(city),Dome=original&&index==8,
                ParkHR=original?ParkFactors[index,0]:1f,ParkHits=original?ParkFactors[index,1]:1f,
                ParkDoubles=original?ParkFactors[index,2]:1f,ParkTriples=original?ParkFactors[index,3]:1f};
            env.ParkRuns=RunFactor(env.ParkHR,env.ParkHits,env.ParkDoubles,env.ParkTriples);
            int ri=(int)env.Region, m=date.Month-1;
            // Weather is deterministic per region/day and isolated from the game RNG.
            var weather=new GameRandom(GameRandom.StableHash(date.ToString("yyyyMMdd")+"|weather|"+ri));
            env.RainChance=MonthlyRain[ri,m];
            float variation=(float)(weather.NextDouble()+weather.NextDouble()-1.0)*9f;
            env.TemperatureC=Clamp(MonthlyTemperature[ri,m]+2f+variation,-12f,39f);
            double sky=weather.NextDouble();
            env.Weather=sky<env.RainChance?(env.TemperatureC<=0?GameWeather.Snow:GameWeather.Rain):
                sky<Math.Min(.86f,env.RainChance+.24f)?GameWeather.Cloudy:GameWeather.Clear;
            if(env.Weather==GameWeather.Rain||env.Weather==GameWeather.Snow)env.TemperatureC-=2f;
            env.WindMps=Clamp(RegionalWind[ri]+(float)(weather.NextDouble()*4.8-1.8)+(env.Weather==GameWeather.Rain?1.1f:0f),.2f,11f);
            var wind=new GameRandom(GameRandom.StableHash(date.ToString("yyyyMMdd")+"|wind|"+city+"|"+index));
            env.WindOutMps=(float)Math.Cos(wind.NextDouble()*Math.PI*2d)*env.WindMps;
            // A dome keeps its outside-weather snapshot but only static park geometry affects play.
            float temp=env.Dome?22f:env.TemperatureC, tail=env.Dome?0f:env.WindOutMps;
            bool wet=!env.Dome&&(env.Weather==GameWeather.Rain||env.Weather==GameWeather.Snow);
            float hrWeather=Clamp(1f+(temp-22f)*.006f+tail*.016f-(wet ? .035f : 0f),.82f,1.20f);
            float hitWeather=Clamp(1f+(temp-22f)*.0012f+(wet ? .025f : 0f),.93f,1.07f);
            float extraWeather=Clamp(1f+tail*.006f-(wet ? .06f : 0f),.88f,1.10f);
            env.EffectiveHR=env.ParkHR*hrWeather;env.EffectiveHits=env.ParkHits*hitWeather;
            env.EffectiveDoubles=env.ParkDoubles*extraWeather;env.EffectiveTriples=env.ParkTriples*extraWeather;
            env.WalkFactor=wet?1.08f:1f;
            env.FatigueFactor=1f+Math.Max(0f,temp-28f)*.025f+(wet ? .03f : 0f);
            env.EffectiveRuns=RunFactor(env.EffectiveHR,env.EffectiveHits,env.EffectiveDoubles,env.EffectiveTriples,env.WalkFactor);
            return env;
        }
    }

    // All values are derived from the selected season's saved records; no analytics objects are serialized.
    // Fixed wOBA weights and modeled park exposure are game approximations.
    public sealed class LeagueAnalytics
    {
        public readonly float LeagueEra, LeagueWoba, RunsPerPA, FipConstant;
        public readonly float BattingParkDeltaPerPA, PitchingParkDeltaPerOut, PitchingHrParkDeltaPerOut, LeagueHrPerOut, PitchingWalkDeltaPerOut, LeagueBbPerOut;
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
            BattingParkDeltaPerPA = batting.PA>0?batting.ParkRunDelta/batting.PA:0f;
            PitchingParkDeltaPerOut = pitching.Outs>0?pitching.ParkRunOutDelta/pitching.Outs:0f;
            PitchingHrParkDeltaPerOut = pitching.Outs>0?pitching.ParkHrOutDelta/pitching.Outs:0f;
            LeagueHrPerOut = Ratio(pitching.HR,pitching.Outs);
            PitchingWalkDeltaPerOut = pitching.Outs>0?pitching.ParkWalkOutDelta/pitching.Outs:0f;
            LeagueBbPerOut=Ratio(pitching.BB,pitching.Outs);
        }
        public static float Ratio(int numerator, int denominator) => denominator <= 0 ? 0f : (float)numerator / denominator;
        public static float Iso(BattingLine b) => b.SLG - b.AVG;
        public static int BallsInPlay(BattingLine b) => Math.Max(0, b.AB - b.K - b.HR + b.SF);
        public static float Babip(BattingLine b) => Ratio(b.H - b.HR, BallsInPlay(b));
        public static float PerNine(int events, int outs) => outs <= 0 ? 0f : 27f * events / outs;
        private static float FipComponent(PitchingLine p) => p.Outs <= 0 ? 0f :
            3f * (13f * p.HR + 3f * (p.BB + p.HBP) - 2f * p.K) / p.Outs;
        public float Fip(PitchingLine p) => p.Outs <= 0 ? 0f : FipComponent(p) + FipConstant;
        public float EraMinus(PitchingLine p) => p.Outs <= 0 || LeagueEra <= 0f ? 0f :
            100f*p.ERA/LeagueEra*(1f+PitchingParkDeltaPerOut)/Math.Max(.5f,1f+p.ParkRunOutDelta/p.Outs);
        public float BattingParkRuns(BattingLine b) => RunsPerPA*(b.ParkRunDelta-BattingParkDeltaPerPA*b.PA);
        public float PitchingParkRuns(PitchingLine p) => 13f/9f*LeagueHrPerOut*(p.ParkHrOutDelta-PitchingHrParkDeltaPerOut*p.Outs) +
            3f/9f*LeagueBbPerOut*(p.ParkWalkOutDelta-PitchingWalkDeltaPerOut*p.Outs);
        public float ParkAdjustedFip(PitchingLine p) => p.Outs<=0?0f:Fip(p)-27f*PitchingParkRuns(p)/p.Outs;
        public int WrcPlus(BattingLine b)
        {
            if (b.PA <= 0) return 0;
            if (RunsPerPA <= 0f) return 100;
            return (int)Math.Round(100f * ((b.WeightedOnBase - LeagueWoba) / 1.20f + RunsPerPA - BattingParkRuns(b)/b.PA) / RunsPerPA);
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
        private readonly LeagueAnalytics _analytics;
        private readonly float _positionRunsPerPA, _stealRunsPerPA;
        private readonly Dictionary<string, FieldingLine> _fieldingByPosition = new();

        public LeagueWarModel(LeagueSeason season, LeagueAnalytics analytics = null)
        {
            analytics = analytics ?? new LeagueAnalytics(season);
            _analytics=analytics;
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

        public float BattingRuns(SeasonPlayerRecord r) => (r.Batting.WeightedOnBase - _leagueWoba) * r.Batting.PA / 1.20f - _analytics.BattingParkRuns(r.Batting);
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
                (13f * p.HR + 3f * (p.BB + p.HBP) - 2f * p.K) / 9f + _analytics.PitchingParkRuns(p);
        }
        public float BattingWar(SeasonPlayerRecord r) => !HasBatting(r) ? 0f :
            (BattingRuns(r) + BaserunningRuns(r) + FieldingRuns(r) + PositionalRuns(r) + BatterReplacementRuns(r)) / RunsPerWin;
        public float PitchingWar(SeasonPlayerRecord r) => !HasPitching(r) ? 0f :
            (PitchingRuns(r) + PitcherReplacementRuns(r)) / RunsPerWin;
        public float War(SeasonPlayerRecord r) => BattingWar(r) + PitchingWar(r);
        // Use the full-season starter/reliever mix for replacement credit so
        // split WAR is additive even when a traded pitcher changes roles.
        public float SplitWar(SeasonPlayerRecord part, SeasonPlayerRecord full)
        {
            float batting=BattingWar(part);
            if(!HasPitching(part))return batting;
            float share=StarterShare(full);
            float replacement=(StarterReplacementWinsPerNine*share+RelieverReplacementWinsPerNine*(1f-share))*part.Pitching.Outs/27f;
            return batting+PitchingRuns(part)/RunsPerWin+replacement;
        }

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

        // Preserve the previous neutral (70 rating) probabilities while redistributing ability effects.
        public const string BalanceRevision = "ability-balance-v4-bullpen-recovery";
        public static float EffectiveStuff(float stuff, float velocity) => stuff * .60f + velocity * .40f;
        public static float StrikeoutChance(float stuff, float contact, float discipline, PlayerData hitter, PlayerData pitcher) =>
            Clamp(.1966f + (stuff - 70f) * .0030f - (contact - 70f) * .0020f - (discipline - 70f) * .0010f
                + PlayerSkillRules.StrikeoutBonus(hitter, pitcher), .075f, .35f);
        public static float WalkChance(float discipline, float effectiveCommand, float walkFactor, PlayerData hitter, PlayerData pitcher) =>
            Clamp((.0872f + (discipline - 70f) * .0018f - (effectiveCommand - 70f) * .0021f) * walkFactor
                + PlayerSkillRules.WalkBonus(hitter, pitcher), .030f, .19f);
        public static float HomeRunChance(float power, float stuff, float hrFactor) =>
            Clamp(Clamp(.0229f + (power - 70f) * .00105f - (stuff - 70f) * .00075f, .006f, .070f) * hrFactor, .004f, .10f);
        public static float DoubleWeight(float power, float contact, float doublesFactor) =>
            Clamp(.046f + (power - 70f) * .00055f + (contact - 70f) * .00030f, .022f, .085f) * doublesFactor;

        // Stamina represents both in-game endurance and recovery from earlier outings.
        // Store actual pitches as before; only their gameplay impact changes.
        public static float StaminaWearFactor(int stamina) => Clamp(1f - (stamina - 70f) * .011f, .65f, 1.55f);
        // Short-term bullpen workload includes warm-up and recovery time, even
        // after a short outing. It is independent of the player's base ratings.
        public static float ReliefDailyWear(int pitches, int days)
        {
            if (pitches <= 0) return 0f;
            float weight = days switch { 1 => .90f, 2 => .55f, 3 => .30f, 4 => .15f, 5 => .07f, _ => 0f };
            return (pitches + 8f) * weight;
        }
        public static float ReliefRecentWear(IReadOnlyList<PitchWork> log, DateTime date, out int consecutiveDays)
        {
            int daysUsed = 0;
            float wear = 0f;
            for (int i = 0; i < log.Count; i++)
            {
                var work = log[i];
                int days = (date.Date - work.Date.Date).Days;
                if (days < 1 || days > 5 || work.Pitches <= 0) continue;
                wear += ReliefDailyWear(work.Pitches, days);
                daysUsed |= 1 << (days - 1);
            }
            consecutiveDays = 0;
            while (consecutiveDays < 5 && (daysUsed & (1 << consecutiveDays)) != 0) consecutiveDays++;
            // Consecutive days increase fatigue nonlinearly; an off day breaks
            // the streak but residual pitch load decays over the next days.
            if (consecutiveDays >= 2) wear += 12f + (consecutiveDays - 2) * 16f;
            return wear;
        }
        public static float ReliefRecoveryFactor(int recovery) =>
            Clamp(1f - (recovery - 70f) * .006f, .80f, 1.25f);
        public static float ReliefAdjustedWear(float wear, int stamina, int recovery, float skillFatigueMultiplier) =>
            Clamp(wear * StaminaWearFactor(stamina) * ReliefRecoveryFactor(recovery) * skillFatigueMultiplier, 0f, 125f);

        // Tier 0: preferred; 1: rest if possible; 2: emergency only.
        // A recovered CP can take a third straight save opportunity, but not
        // a fourth while a normal relief option remains.
        public static int BullpenUsageTier(float wear, int consecutiveDays, bool saveSituation, bool closer)
        {
            if (consecutiveDays >= 3 || wear > 65f) return 2;
            return (consecutiveDays < 2 && wear <= 45f) || (saveSituation && closer && wear <= 42f) ? 0 : 1;
        }

        public static float PitchFatiguePenalty(int pitches, bool starter, int stamina, float adjustedWear,
            float skillFatigueMultiplier, float environmentFatigueFactor)
        {
            float threshold = starter ? Clamp(58f + (stamina - 70f) * .82f, 25f, 88f)
                : Clamp(16f + (stamina - 70f) * .28f, 7f, 27f);
            float slope = Clamp(1f - (stamina - 70f) * .012f, .65f, 1.50f);
            return (Math.Max(0f, pitches - threshold) * .11f * slope * skillFatigueMultiplier
                + Math.Max(0f, adjustedWear) * (starter ? .025f : .095f)) * environmentFatigueFactor;
        }
        public static float BasePitchLimit(bool starter, int stamina, float adjustedWear, float chronicLoad) =>
            starter ? 87f + (stamina - 70f) * .66f - adjustedWear * .24f - chronicLoad * .24f
                : 29f + (stamina - 70f) * .28f - adjustedWear * .23f - chronicLoad * .10f;

        // Bound actual pitches after BOTH manager patience and the InningsEater skill.
        // A plate appearance is completed before changing pitchers; emergency games
        // with no unused arm may exceed the normal change threshold.
        public static int PitchChangeLimit(bool starter, int stamina, float adjustedWear, float chronicLoad,
            float starterPatience, float bullpenAggression, float skillFatigueMultiplier)
        {
            float manager = starter ? starterPatience : 1f / (.82f + bullpenAggression * .18f);
            float limit = BasePitchLimit(starter, stamina, adjustedWear, chronicLoad) * manager /
                Clamp(skillFatigueMultiplier, .80f, 1f);
            return (int)Clamp(limit, starter ? 48f : 14f, starter ? 112f : 40f);
        }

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

        // Baseline BABIP is tuned to .2896 at 70 contact/stuff before fielding and speed. Fielding and speed
        // affect balls in play, while walks, strikeouts and home runs retain their separate rates.
        public static ContactHitRates ContactHits(float k, float bb, float hbp, float hr, float contact,
            float stuff, float fielding, int speed, float platoon, bool home, float doubleWeight, float tripleWeight, float hitFactor = 1f)
        {
            float inPlay = Clamp(1f - k - bb - hbp - hr, 0f, 1f);
            float babip = Clamp(.2896f + (contact - 70f) * .00215f - (stuff - 70f) * .0020f
                - (fielding - 13f) * .0011f + (speed - 68f) * .0006f
                + platoon + (home ? .008f : 0f), .15f, .46f);
            float hit = inPlay * Clamp(babip * hitFactor, .12f, .52f);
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


