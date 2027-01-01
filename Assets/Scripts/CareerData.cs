using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public static class ClubAchievementProgress
    {
        // Qualifying for the final counts as soon as the bracket has a final;
        // wins count only accepted completed games of that final.
        public static (int Appearances, int Wins) KoreanSeries(IEnumerable<LeagueSeason> seasons, int clubId)
        {
            return KoreanSeries(seasons.Where(s => s.Postseason != null).SelectMany(s => s.Postseason.Series), clubId);
        }

        public static (int Appearances, int Wins) KoreanSeries(IEnumerable<PostseasonSeries> series, int clubId)
        {
            var finals = series.Where(s => s.Stage == 3 && (s.Higher?.Id == clubId || s.Lower?.Id == clubId)).ToList();
            return (finals.Count, finals.Sum(s => s.Games.Count(g => g.Played && g.Involves(clubId) && g.ResultFor(clubId) > 0)));
        }
    }

    public sealed class CareerPayYear
    {
        public int Year, PaidMonthMask;
        public float AnnualSalaryEok, PaidSalaryEok;
    }

    public sealed class CareerFADeal
    {
        public int Season, Years;
        public DateTime Signed;
        public string ClubName;
        public float SalaryEok, GuaranteedEok, MaximumEok;
    }

    // Contract amounts are nominal eok. The monthly ledger follows the actual
    // game payroll, never inferred from WAR, age, or undated FA ranking values.
    public static class CareerPayHistory
    {
        private static CareerPayYear Ensure(PlayerData p, int year)
        {
            p.CareerPayYears ??= new List<CareerPayYear>();
            var row = p.CareerPayYears.FirstOrDefault(r => r.Year == year);
            if (row == null) { row = new CareerPayYear { Year = year }; p.CareerPayYears.Add(row); }
            return row;
        }
        public static void RecordRate(PlayerData p, int year, float salary)
        {
            if (p == null || year < DynastyEnding.StartYear || salary <= 0f || float.IsNaN(salary) || float.IsInfinity(salary)) return;
            Ensure(p, year).AnnualSalaryEok = salary;
        }
        public static void CaptureContract(PlayerData p, int year)
        {
            if (p == null || p.Retired || p.ContractYears <= 0) return;
            RecordRate(p, Math.Max(year, Math.Max(p.DraftEntrySeason, p.SalaryEffectiveSeason)), p.SalaryEok);
        }
        public static void CaptureSession(GameSession s, DateTime date)
        {
            foreach (var club in s.League.Clubs)
                foreach (var p in RosterManagement.Players(club.Roster))
                    CaptureContract(p, date.Year);
        }
        public static void RecordMonth(RosterData roster, int year, int month)
        {
            if (month < 1 || month > 12) return;
            int bit = 1 << (month - 1);
            foreach (var p in RosterManagement.Players(roster).Distinct())
            {
                float salary = FinanceData.SalaryForSeason(p, year);
                if (salary <= 0f || float.IsNaN(salary) || float.IsInfinity(salary)) continue;
                var row = Ensure(p, year);
                if ((row.PaidMonthMask & bit) != 0) continue;
                // Preserve a later negotiated rate when December payroll is posted in January.
                if (row.AnnualSalaryEok <= 0f) row.AnnualSalaryEok = salary;
                row.PaidMonthMask |= bit;
                row.PaidSalaryEok += salary / 12f;
            }
        }
        public static void RecordSupplement(PlayerData p, int year, float amount)
        {
            if (p == null || year < DynastyEnding.StartYear || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            Ensure(p, year).PaidSalaryEok += amount;
        }
        public static void RecordFA(PlayerData p, DateTime date, int season, string club, FAOffer offer)
        {
            RecordRate(p, season, offer.SalaryEok);
            p.CareerFADeals ??= new List<CareerFADeal>();
            p.CareerFADeals.Add(new CareerFADeal { Signed = date.Date, Season = season, ClubName = club,
                Years = offer.Years, SalaryEok = offer.SalaryEok, GuaranteedEok = offer.Guaranteed,
                MaximumEok = offer.Guaranteed + offer.Years * offer.AnnualOptions });
        }
        public static IEnumerable<PlayerData> KnownPlayers(GameSession s) =>
            s.League.Clubs.SelectMany(c => RosterManagement.Players(c.Roster))
                .Concat(s.League.Seasons.SelectMany(y => y.PlayerKeys))
                .Concat(s.League.Futures.Seasons.SelectMany(y => y.PlayerKeys))
                .Concat(s.Career.Retirements.Select(r => r.Player))
                .Concat(s.FreeAgents.Candidates.Select(c => c.Player))
                .Concat(s.Tryouts.Candidates.Select(c => c.Player))
                .Concat(s.Draft.History.Where(p => p.Prospect != null).Select(p => p.Prospect.Player))
                .Concat(s.Overseas.Cases.Select(c => c.Player)).Where(p => p != null).Distinct();

        // Older FA history has immutable text, but no player reference. Only import
        // exact known names with one identity and parseable original contract terms.
        public static void BackfillFA(GameSession s)
        {
            var players = KnownPlayers(s).Where(p => !string.IsNullOrWhiteSpace(p.Name))
                .GroupBy(p => p.Name, StringComparer.Ordinal).Where(g => g.Count() == 1)
                .ToDictionary(g => g.Key, g => g.Single(), StringComparer.Ordinal);
            var oldArticles = s.Newsroom.Articles.Where(a => a.Player == null && a.Category == NewsCategory.Market)
                .ToLookup(a => (a.Date.Date, a.Headline));
            var pattern = new System.Text.RegularExpressions.Regex(
                @"(?:^| · )(\d+)년 / 연봉 ([\d.,]+)억 / 계약금 ([\d.,]+)억 / 연간 옵션 최대 ([\d.,]+)억");
            foreach (var record in s.FreeAgents.History)
            {
                var headline = record.Headline ?? "";
                int separator = headline.IndexOf(" / ", StringComparison.Ordinal);
                if (separator <= 0 || !(headline.EndsWith(" 이적", StringComparison.Ordinal) || headline.EndsWith(" 재계약", StringComparison.Ordinal)) ||
                    !players.TryGetValue(headline.Substring(0, separator), out var p)) continue;
                var match = pattern.Match(record.Detail ?? "");
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out int years) || years < 1 || years > 6) continue;
                bool Number(int i, out float x) => float.TryParse(match.Groups[i].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out x) && x >= 0f && !float.IsNaN(x) && !float.IsInfinity(x);
                if (!Number(2, out float salary) || !Number(3, out float bonus) || !Number(4, out float options)) continue;
                string club = headline.Substring(separator + 3);
                club = club.Substring(0, club.LastIndexOf(' '));
                int season = record.Date.Month == 12 ? record.Date.Year + 1 : record.Date.Year;
                p.CareerFADeals ??= new List<CareerFADeal>();
                p.CareerFADeals.Add(new CareerFADeal { Signed = record.Date, Season = season, ClubName = club, Years = years,
                    SalaryEok = salary, GuaranteedEok = years * salary + bonus, MaximumEok = years * (salary + options) + bonus });
                // The signed opening year is known, but subsequent renewals/terminations are not.
                RecordRate(p, season, salary);
                record.Player = p;
                foreach (var article in oldArticles[(record.Date.Date, record.Headline)]) article.Player = p;
            }
        }
    }

    // 트레이드된 선수의 시즌 누계를 원소속/이적 구단별로 따로 집계한다.
    public sealed class ClubSeasonSplit
    {
        public int ClubId, BattingGames, PitchingGames, LastJerseyNumber;
        public DateTime LastGameDate;
        public BattingLine Batting = new();
        public PitchingLine Pitching = new();
        public void AddBatting(BattingLine line, DateTime date, int number)
        {
            Batting.Player = line.Player; BattingGames++; Batting.Add(line); Note(date, number);
        }
        public void AddPitching(PitchingLine line, DateTime date, int number)
        {
            Pitching.Player = line.Player; PitchingGames++; Pitching.Add(line); Note(date, number);
        }
        private void Note(DateTime date, int number)
        {
            if (date < LastGameDate) return;
            LastGameDate = date;
            if (number > 0) LastJerseyNumber = number;
        }
    }

    // 공개 기록의 계산값. 평균은 시즌별 평균의 평균이 아니라 합산 분자/분모로 계산된다.
    public sealed class CareerTotals
    {
        public PlayerData Player;
        public int Seasons, FirstYear, LastYear, BattingGames, PitchingGames, MvpAwards, RookieAwards;
        public int LastClubId = -1, LastJerseyNumber;
        public DateTime LastGameDate;
        public readonly BattingLine Batting = new();
        public readonly PitchingLine Pitching = new();
        public int Games => Player.IsPitcher ? PitchingGames : BattingGames;
        public bool Played => Seasons > 0;
        public string Brief => Player.IsPitcher ?
            PitchingGames + "G / " + Pitching.IP + "IP / " + Pitching.W + "승 / " + Pitching.Saves + "SV / ERA " +
                (Pitching.Outs == 0 ? "-" : Pitching.ERA.ToString("0.00")) :
            BattingGames + "G / " + Batting.H + "H / " + Batting.HR + "HR / " + Batting.RBI + "RBI / OPS " +
                (Batting.PA == 0 ? "-" : Batting.OPS.ToString("0.000"));
    }
    public sealed class RetirementRecord
    {
        public PlayerData Player;
        public DateTime Date;
        public int Age, LastClubId = -1, LastJerseyNumber;
        public string Reason;
        public AppearanceSnapshot LastAppearance;
        public UniformSnapshot LastUniform;
    }
    public sealed class HallInduction
    {
        public PlayerData Player;
        public DateTime Date;
        public string Achievement;
        // Preserve the existing serialized achievement string (no save format changes).
        public const string ActivePrefix = "현역 헌액 · ";
        public bool WhileActive => Achievement?.StartsWith(ActivePrefix,StringComparison.Ordinal)==true;
    }
    public sealed class JerseyHonor
    {
        public PlayerData Player;
        public int ClubId, Number;
        public DateTime Date;
    }

    // Derived from recorded first-team regular-season statistics. Not serialized:
    // old saves and existing inductions keep their original layout and history.
    public sealed class HallReview
    {
        public CareerTotals Total;
        public int MeaningfulSeasons, GoldGloves, DefenseAwards, StatTitles;
        public bool Reliever, WarComputed=true;
        public float CareerWar, PeakWar, CareerPoints, PeakPoints, VolumePoints, AwardPoints, Score;
        public string Achievement;
        public bool Qualified => Achievement != null;
        public string Role => !Total.Player.IsPitcher ? "타자" : Reliever ? "불펜투수" : "선발투수";
        public string Verdict => Qualified ? "헌액 기준 충족" : MeaningfulSeasons < 5 ? "활동 표본 부족" : "종합 기준 미달";
    }

    // A single review context reuses each league/year WAR model across all candidates.
    public sealed class HallReviewContext
    {
        public const float PassingScore = 75f;
        public const int MinimumSeasons = 5;
        private readonly LeagueSimulation _league;
        private readonly Dictionary<LeagueSeason, LeagueWarModel> _models = new();
        private static readonly HashSet<string> StatCategories = new()
        {
            "타율","출루율","장타율","안타","홈런","타점","득점","도루",
            "평균자책점","다승","승률","탈삼진","세이브","홀드"
        };
        public HallReviewContext(LeagueSimulation league) { _league=league; }
        private static float Fraction(float value, float target) => Math.Max(0f,Math.Min(1f,value/target));
        public static bool Meaningful(SeasonPlayerRecord r) => r!=null &&
            (r.Batting.PA>=150 || r.Pitching.Outs>=120 || r.PitchingGames>=25);

        // A calibrated, deterministic evaluation, not an invented BBWAA vote.
        public static HallReview Assess(CareerTotals t, IEnumerable<float> seasonWars, int meaningfulSeasons,
            int goldGloves, int defenseAwards, int statTitles)
        {
            var wars=seasonWars.ToList();
            var p=t.Pitching; var b=t.Batting;
            var h=new HallReview { Total=t, MeaningfulSeasons=meaningfulSeasons, GoldGloves=goldGloves,
                DefenseAwards=defenseAwards, StatTitles=statTitles,
                Reliever=t.Player.IsPitcher && t.PitchingGames>0 && p.Starts*2<t.PitchingGames,
                CareerWar=wars.Sum(), PeakWar=wars.OrderByDescending(w=>w).Take(5).Sum() };
            h.CareerPoints=40f*Fraction(h.CareerWar,h.Reliever?25f:45f);
            h.PeakPoints=30f*Fraction(h.PeakWar,h.Reliever?15f:27f);
            float volume=!t.Player.IsPitcher
                ? Math.Max(Fraction(b.H,1800),Math.Max(Fraction(b.HR,300),Fraction(b.PA,6500)))
                : h.Reliever
                    ? Math.Max(Fraction(p.Saves,220),Math.Max(Fraction(p.Holds,250),Math.Max(Fraction(p.Saves+p.Holds,300),Fraction(t.PitchingGames,550))))
                    : Math.Max(Fraction(p.W,150),Math.Max(Fraction(p.K,1500),Fraction(p.Outs,4500)));
            h.VolumePoints=20f*volume;
            h.AwardPoints=Math.Min(10f,4f*t.MvpAwards+goldGloves+defenseAwards*.75f+statTitles*.75f);
            h.Score=(float)Math.Round(h.CareerPoints+h.PeakPoints+h.VolumePoints+h.AwardPoints,1,MidpointRounding.AwayFromZero);

            // Preserve previous qualifying paths, even for players already retired under those rules.
            string milestone=CareerData.HallAchievement(t);
            if(milestone!=null) h.Achievement="통산 기록 · "+milestone;
            else if(meaningfulSeasons>=MinimumSeasons)
            {
                // Outstanding accumulated production can qualify even with 5-7 significant seasons.
                milestone=CareerData.HallMajorMilestone(t);
                if(milestone!=null) h.Achievement="단기 커리어 특례 · "+milestone;
                else if(h.Score>=PassingScore) h.Achievement="종합 심사 "+h.Score.ToString("0.0")+"점 · 통산 WAR "+h.CareerWar.ToString("0.0")+" / 전성기 WAR "+h.PeakWar.ToString("0.0");
            }
            return h;
        }
        public HallReview Evaluate(PlayerData player, bool includeShortCareers=true)
        {
            var total=CareerData.Totals(_league,player);
            var records=_league.Seasons.Select(s=>(Season:s,Record:s.Record(player))).Where(x=>x.Record!=null).ToList();
            int meaningful=records.Count(x=>Meaningful(x.Record));
            // Short careers cannot pass any route. Avoid building WAR models for thousands
            // of low-sample historical players during year-end review or the candidate list.
            if(!includeShortCareers && meaningful<MinimumSeasons && CareerData.HallAchievement(total)==null)
            {
                var shortReview=Assess(total,Array.Empty<float>(),meaningful,0,0,0);
                shortReview.WarComputed=false;
                return shortReview;
            }
            var wars=new List<float>();
            int gold=0,defense=0,titles=0;
            foreach(var item in records)
            {
                if(!_models.TryGetValue(item.Season,out var model))
                    _models.Add(item.Season,model=new LeagueWarModel(item.Season));
                wars.Add(model.War(item.Record));
                var awards=item.Season.Awards;
                if(awards==null)continue;
                foreach(var award in awards.Awards)
                {
                    if(award.Category==null || !award.Winners.Any(w=>w.Player==player))continue;
                    if(award.Category.StartsWith("골든글러브",StringComparison.Ordinal))gold++;
                    else if(award.Category.StartsWith("수비상",StringComparison.Ordinal))defense++;
                    else if(StatCategories.Contains(award.Category))titles++;
                }
            }
            return Assess(total,wars,meaningful,gold,defense,titles);
        }
    }

    // Non-persisted carry cache. Only the earned flag is stored on PlayerData.
    // Once a player crosses the threshold, no more individual milestone WAR
    // is computed for that player, including after loading another save.
    public static class CareerWarMilestones
    {
        public const float GoldThreshold=10f;
        public static bool TryEarn(PlayerData p,float careerWar)
        {
            if(p==null||p.OverTenWar||!(careerWar>GoldThreshold))return false;
            p.OverTenWar=true;return true;
        }
        private sealed class Carry
        {
            public int CompletedSeasons;
            public readonly Dictionary<PlayerData,float> War=new();
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LeagueSimulation,Carry> States=new();

        public static void Refresh(LeagueSimulation league)
        {
            if(league==null||league.Seasons.Count==0)return;
            var state=States.GetValue(league,_=>new Carry());
            // An old save is backfilled by completed season snapshots in order.
            // Historical daily peak crossings are not guessed.
            while(state.CompletedSeasons<league.Seasons.Count-1)
            {
                var season=league.Seasons[state.CompletedSeasons++];
                Evaluate(season,state,true);
            }
            Evaluate(league.Current,state,false);
        }

        private static void Evaluate(LeagueSeason season,Carry state,bool finalize)
        {
            LeagueWarModel model=null;
            foreach(var record in season.Players.Values)
            {
                var p=record.Player;
                if(p==null||p.OverTenWar)continue;
                var prior=state.War.TryGetValue(p,out float saved)?saved:0f;
                model??=new LeagueWarModel(season);
                float combined=prior+model.War(record);
                if(TryEarn(p,combined))
                {
                    state.War.Remove(p);
                }
                else if(finalize)state.War[p]=combined;
            }
        }
    }

    // Derived, non-persisted performance by club. Always use the same league
    // WAR baseline as the player's aggregate record, never prorate full WAR
    // solely by playing time when actual batting/pitching splits exist.
    public sealed class ClubCareerWar
    {
        public int ClubId, Seasons, MeaningfulSeasons, Games;
        public float War;
        public readonly List<float> SeasonWars = new();
        public float PeakWar => SeasonWars.OrderByDescending(x=>x).Take(5).Sum();
    }

    public sealed class CareerWarContext
    {
        private readonly LeagueSimulation _league;
        private readonly Dictionary<LeagueSeason,LeagueWarModel> _models=new();
        private readonly Dictionary<(LeagueSeason Season,PlayerData Player),Dictionary<int,float>> _multiWar=new();
        private readonly Dictionary<LeagueSeason,Dictionary<(PlayerData Player,int Club),SeasonPlayerRecord>> _positions=new();
        private readonly Dictionary<PlayerData,List<ClubCareerWar>> _career=new();
        public CareerWarContext(LeagueSimulation league){_league=league;}
        // During a season, completed historical baselines are immutable. Keep
        // them when the UI revisits club history after another game.
        public void InvalidateSeason(LeagueSeason season)
        {
            _models.Remove(season);_positions.Remove(season);
            foreach(var key in _multiWar.Keys.Where(k=>k.Season==season).ToArray())_multiWar.Remove(key);
            _career.Clear();
        }
        public LeagueWarModel Model(LeagueSeason season)
        {
            if(!_models.TryGetValue(season,out var model))_models.Add(season,model=new LeagueWarModel(season));
            return model;
        }
        public float SeasonWar(LeagueSeason season,SeasonPlayerRecord record)=>record==null?0f:Model(season).War(record);

        private Dictionary<(PlayerData Player,int Club),SeasonPlayerRecord> Positions(LeagueSeason season)
        {
            if(_positions.TryGetValue(season,out var found))return found;
            var result=new Dictionary<(PlayerData Player,int Club),SeasonPlayerRecord>();
            _positions.Add(season,result);
            var traded=new HashSet<PlayerData>(season.Players.Values.Where(r=>r.ClubSplits!=null&&r.ClubSplits.Count>1).Select(r=>r.Player));
            if(traded.Count==0)return result;
            void Add(int club,List<BattingLine> bats,List<PitchingLine> arms)
            {
                int outs=arms.Sum(x=>x.Outs);
                foreach(var b in bats)
                {
                    if(!traded.Contains(b.Player))continue;
                    var key=(b.Player,club);
                    if(!result.TryGetValue(key,out var r))result.Add(key,r=new SeasonPlayerRecord{Player=b.Player});
                    r.RecordPosition(b.Position,b.LineupSlot>0?b.FieldingOuts:outs,b.PA);
                    r.RecordFielding(b.Position,b.Defense);
                }
            }
            foreach(var game in season.Schedule.Where(x=>x.Played&&!x.Forfeit))
            {
                Add(game.Away.Id,game.AwayBatters,game.AwayPitchers);
                Add(game.Home.Id,game.HomeBatters,game.HomePitchers);
            }
            return result;
        }
        public IReadOnlyDictionary<int,float> SeasonClubWars(LeagueSeason season,SeasonPlayerRecord record)
        {
            if(record==null||record.ClubSplits==null||record.ClubSplits.Count==0)return new Dictionary<int,float>();
            float total=SeasonWar(season,record);
            if(record.ClubSplits.Count==1)return new Dictionary<int,float>{{record.ClubSplits.Keys.First(),total}};
            if(_multiWar.TryGetValue((season,record.Player),out var cached))return cached;
            var result=new Dictionary<int,float>();
            var positions=Positions(season);
            var model=Model(season);
            float weightSum=0f;
            var weights=new Dictionary<int,float>();
            foreach(var pair in record.ClubSplits)
            {
                var split=pair.Value;
                var part=new SeasonPlayerRecord{Player=record.Player,BattingGames=split.BattingGames,PitchingGames=split.PitchingGames};
                part.Batting.Add(split.Batting);part.Pitching.Add(split.Pitching);
                if(positions.TryGetValue((record.Player,pair.Key),out var field))
                {
                    foreach(var pos in field.PositionOuts)part.PositionOuts[pos.Key]=pos.Value;
                    part.DhPA=field.DhPA;part.FieldingByPosition=field.FieldingByPosition;
                }
                result[pair.Key]=model.SplitWar(part,record);
                float weight=split.Batting.PA+split.Pitching.Outs+part.PositionOuts.Values.Sum()/27f;
                weights[pair.Key]=weight;weightSum+=weight;
            }
            // Legacy saves may lack some positional opportunities. Distribute
            // only the unassigned residual (not the main WAR) by recorded work.
            float residual=total-result.Values.Sum();
            foreach(int id in result.Keys.ToList())
                result[id]+=residual*(weightSum>0f?weights[id]/weightSum:1f/result.Count);
            _multiWar.Add((season,record.Player),result);
            return result;
        }
        public float ClubSeasonWar(LeagueSeason season,SeasonPlayerRecord record,int clubId)
            =>SeasonClubWars(season,record).TryGetValue(clubId,out var war)?war:0f;

        public List<ClubCareerWar> ClubWars(PlayerData player)
        {
            if(_career.TryGetValue(player,out var cached))return cached;
            var clubs=new Dictionary<int,ClubCareerWar>();
            foreach(var season in _league.Seasons)
            {
                var record=season.Record(player);
                if(record?.ClubSplits==null)continue;
                foreach(var pair in SeasonClubWars(season,record))
                {
                    var split=record.ClubSplits[pair.Key];
                    if(!clubs.TryGetValue(pair.Key,out var club))clubs.Add(pair.Key,club=new ClubCareerWar{ClubId=pair.Key});
                    club.Seasons++;club.Games+=player.IsPitcher?split.PitchingGames:split.BattingGames;
                    if(CareerData.JerseyMeaningful(split))club.MeaningfulSeasons++;
                    club.War+=pair.Value;club.SeasonWars.Add(pair.Value);
                }
            }
            cached=clubs.Values.OrderByDescending(x=>x.War).ThenByDescending(x=>x.MeaningfulSeasons)
                .ThenByDescending(x=>x.Games).ThenBy(x=>x.ClubId).ToList();
            _career[player]=cached;return cached;
        }

        public float TotalWar(PlayerData player)=>_league.Seasons.Sum(season=>SeasonWar(season,season.Record(player)));
        public ClubCareerWar Representative(PlayerData player)=>ClubWars(player).FirstOrDefault();
        public ClubCareerWar ForClub(PlayerData player,int clubId)=>ClubWars(player).FirstOrDefault(x=>x.ClubId==clubId);
    }

    public sealed class ClubHistorySummary
    {
        public int Wins,Losses,Ties,Championships,RunnersUp,Seasons,FirstYear;
        public readonly List<int> TitleYears=new();
        public float WinPct=>Wins+Losses==0?0f:(float)Wins/(Wins+Losses);
        public static ClubHistorySummary Build(LeagueSimulation league,int clubId)
        {
            var h=new ClubHistorySummary();
            foreach(var season in league.Seasons)
            {
                var standing=season.Standings.FirstOrDefault(x=>x.Club.Id==clubId);
                if(standing==null)continue;
                if(standing.Games>0){if(h.Seasons++==0)h.FirstYear=season.Year;}
                h.Wins+=standing.Wins;h.Losses+=standing.Losses;h.Ties+=standing.Ties;
                if(season.Postseason?.Complete!=true)continue;
                if(season.Postseason.Champion?.Id==clubId){h.Championships++;h.TitleYears.Add(season.Year);}
                if(season.Postseason.RunnerUp?.Id==clubId)h.RunnersUp++;
            }
            return h;
        }
    }

    public sealed class JerseyReview
    {
        public CareerTotals Totals;
        public int MeaningfulSeasons,ChampionshipSeasons,Awards,Number;
        public bool Reliever,Traditional,Qualified;
        public float War,PeakWar,WarPoints,PeakPoints,TenurePoints,VolumePoints,HonorPoints,Score;
    }

    public sealed class CareerData
    {
        public readonly List<RetirementRecord> Retirements = new();
        public readonly List<HallInduction> HallOfFame = new();
        public readonly List<JerseyHonor> JerseyHonors = new();
        public int LastProcessedSeason;
        public LegendSuccessionData Successions = new();

        public static IEnumerable<PlayerData> KnownPlayers(LeagueSimulation league) =>
            league.Seasons.Concat(league.Futures.Seasons).SelectMany(s => s.PlayerKeys)
                .Concat(league.Futures.Seasons.SelectMany(s => s.SangmuPlayerKeys)).Distinct();

        public static IEnumerable<SeasonPlayerRecord> SeasonRecords(LeagueSeason season, PlayerData player, bool futures)
        {
            var regular = season.Record(player);
            var sangmu = futures ? season.SangmuRecord(player) : null;
            if (regular == null || sangmu == null)
            {
                if (regular != null) yield return regular;
                if (sangmu != null) yield return sangmu;
                yield break;
            }
            DateTime LastDate(SeasonPlayerRecord r) =>
                r.ClubSplits != null && r.ClubSplits.TryGetValue(r.LastClubId, out var split) ? split.LastGameDate : default;
            if (LastDate(regular) > LastDate(sangmu)) { yield return sangmu; yield return regular; }
            else { yield return regular; yield return sangmu; }
        }

        public static CareerTotals Totals(LeagueSimulation league, PlayerData player, int? clubId = null, bool futures = false)
        {
            return TotalsForSeasons(futures ? league.Futures.Seasons : league.Seasons, player, clubId, futures);
        }

        internal static CareerTotals TotalsForSeasons(IEnumerable<LeagueSeason> seasons, PlayerData player, int? clubId = null, bool futures = false)
        {
            var result = new CareerTotals { Player = player };
            result.Batting.Player = player; result.Pitching.Player = player;
            foreach (var season in seasons)
            {
                bool counted = false;
                foreach (var record in SeasonRecords(season, player, futures))
                {
                    if (clubId.HasValue)
                    {
                        if (record.ClubSplits == null || !record.ClubSplits.TryGetValue(clubId.Value, out var split)) continue;
                        result.Batting.Add(split.Batting); result.Pitching.Add(split.Pitching);
                        result.BattingGames += split.BattingGames; result.PitchingGames += split.PitchingGames;
                        result.LastClubId = split.ClubId; result.LastGameDate = split.LastGameDate;
                        if (split.LastJerseyNumber > 0) result.LastJerseyNumber = split.LastJerseyNumber;
                    }
                    else
                    {
                        result.Batting.Add(record.Batting); result.Pitching.Add(record.Pitching);
                        result.BattingGames += record.BattingGames; result.PitchingGames += record.PitchingGames;
                        if (result.LastClubId != record.LastClubId) result.LastJerseyNumber = 0;
                        result.LastClubId = record.LastClubId;
                        if (record.ClubSplits != null && record.ClubSplits.TryGetValue(record.LastClubId, out var split))
                        {
                            result.LastGameDate = split.LastGameDate;
                            if (split.LastJerseyNumber > 0) result.LastJerseyNumber = split.LastJerseyNumber;
                        }
                    }
                    counted = true;
                }
                if (!counted) continue;
                if (result.Seasons++ == 0) result.FirstYear = season.Year;
                result.LastYear = season.Year;
                if (!futures)
                {
                    var mvp = season.Awards?.Mvp;
                    if (mvp?.Player == player && (!clubId.HasValue || mvp.LastClubId == clubId.Value)) result.MvpAwards++;
                    var rookie = season.Awards?.Rookie;
                    if (rookie?.Player == player && (!clubId.HasValue || rookie.LastClubId == clubId.Value)) result.RookieAwards++;
                }
            }
            return result;
        }
        public RetirementRecord Retirement(PlayerData player) => Retirements.LastOrDefault(r => r.Player == player);
        public HallInduction Induction(PlayerData player) => HallOfFame.FirstOrDefault(h => h.Player == player);

        private static float Ability(PlayerData p) => p.IsPitcher ?
            (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f : (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;
        public static bool RetirementDecision(PlayerData p, LeagueSimulation league, DateTime date, bool unattached)
        {
            if (p.Retired || p.Age < 30 || p.DraftEntrySeason > date.Year) return false;
            if (p.Age >= 44) return true;
            var season = league.Seasons.LastOrDefault(s => s.Year == date.Year);
            var record = season?.Record(p);
            bool littlePlay = record == null || (p.IsPitcher ? record.Pitching.Outs < 60 : record.Batting.PA < 90);
            float chance = PlayerAging.RetirementChance(p, Ability(p), littlePlay, unattached,
                PlayerAging.Burden(p, league.Injuries, date), league.Injuries?.IsUnavailable(p, date) ?? false);
            // 날짜와 동일 선수 정보에서 결정적 난수를 생성해 저장/불러오기로 재추첨하지 못한다.
            var random = new GameRandom(unchecked(GameRandom.StableHash(p.Name) + p.Age * 1009 + date.Year * 313 + p.JerseyNumber * 37));
            return random.NextDouble() < chance;
        }

        private bool Retire(PlayerData p, int clubId, int number, DateTime date, string reason, UniformDesign uniform = null)
        {
            if (p.Retired || Retirement(p) != null) return false;
            Retirements.Add(new RetirementRecord { Player = p, Date = date, Age = p.Age, LastClubId = clubId,
                LastJerseyNumber = number >= 1 && number <= 99 ? number : 0, Reason = reason,
                LastAppearance = AppearanceRules.Capture(p),
                LastUniform = uniform == null ? null : new UniformSnapshot { Design = uniform.Copy(), PlayerName = p.Name, JerseyNumber = number } });
            p.Retired = true; p.ContractYears = 0; p.RenewalPendingSeason = 0; p.FAAnnualOptionEok = 0f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 은퇴"; p.LatestTrainingReport = "은퇴";
            return true;
        }
        // 계약 만료 후 호출된다. 해당 시즌 연봉·등록일수·성과급은 이미 결산된 상태다.
        public bool TryRetireFromRoster(PlayerData p, RosterData roster, int clubId, LeagueSimulation league, DateTime date, GameSession session = null)
        {
            if (p.ContractYears > 0 || p.PostingNegotiation || !RetirementDecision(p, league, date, false)) return false;
            // 최소 뎁스를 지키되 44세 이상 계약 만료 선수는 은퇴를 보장한다.
            var remaining = RosterManagement.Players(roster).Where(x => x != p && !x.Retired && x.DraftEntrySeason <= date.Year + 1).ToList();
            if (p.Age < 44 && (remaining.Count < 35 || remaining.Count(x => x.IsPitcher) < 15 || remaining.Count(x => !x.IsPitcher) < 15)) return false;
            var uniform = session != null && ReferenceEquals(session.League,league) && clubId >= 0 && clubId < league.Clubs.Count
                ? UniformCatalog.ForClub(session,clubId).Home : null;
            if (!Retire(p, clubId, p.JerseyNumber, date, p.Age >= 44 ? "고령 · 계약 만료" :
                PlayerAging.Burden(p, league.Injuries, date) >= 1.5f ? "계약 만료 · 부상 누적" : "계약 만료 · 선수 은퇴", uniform)) return false;
            if (session != null && ReferenceEquals(session.League,league)) LegendSuccession.QueueRetirement(session,Retirement(p));
            roster.FirstTeam.Remove(p); roster.SecondTeam.Remove(p);
            return true;
        }
        public bool TryRetireUnattached(PlayerData p, int lastClubId, int knownNumber, LeagueSimulation league, DateTime date)
        {
            if (!RetirementDecision(p, league, date, true)) return false;
            if (lastClubId < 0)
            {
                var regular = Totals(league, p);
                var minor = Totals(league, p, null, true);
                var last = minor.LastGameDate > regular.LastGameDate ? minor : regular;
                lastClubId = last.LastClubId;
                knownNumber = last.LastJerseyNumber;
            }
            return Retire(p, lastClubId, knownNumber, date, p.IsForeignPlayer ? "리그 활동 종료" :
                PlayerAging.Burden(p, league.Injuries, date) >= 1.5f ? "미계약 · 부상 누적" : "미계약 · 선수 은퇴");
        }

        public static string HallMajorMilestone(CareerTotals total)
        {
            if(total.Player.IsPitcher)
            {
                if(total.Pitching.W>=120)return total.Pitching.W+"승";
                if(total.Pitching.Saves>=200)return total.Pitching.Saves+"세이브";
                if(total.Pitching.K>=1200&&total.Pitching.Outs>0&&total.Pitching.ERA<=3.50f)
                    return total.Pitching.K+"탈삼진 / ERA "+total.Pitching.ERA.ToString("0.00");
            }
            else
            {
                if(total.Batting.H>=1500)return total.Batting.H+"안타";
                if(total.Batting.HR>=250)return total.Batting.HR+"홈런";
            }
            return null;
        }
        // Compatibility route for the original 8-season rules.
        public static string HallAchievement(CareerTotals total)
        {
            if(total.Seasons<8)return null;
            string milestone=HallMajorMilestone(total);
            if(milestone!=null)return milestone;
            if(total.Player.IsPitcher&&total.MvpAwards>=2&&total.Pitching.Outs>=2100)
                return "MVP "+total.MvpAwards+"회";
            if(!total.Player.IsPitcher&&total.Batting.H>=1000&&total.MvpAwards>=2)
                return "MVP "+total.MvpAwards+"회 / "+total.Batting.H+"안타";
            return null;
        }
        public static bool HallWaitComplete(RetirementRecord retired, DateTime date) =>
            retired!=null && date.Date>=retired.Date.Date.AddYears(3);
        // At the 100-year ending no further season can be simulated. Review waiting
        // retirees one final time, without lowering the actual performance standards.
        public static bool HallReviewReady(PlayerData p, RetirementRecord retired, DateTime date,bool finalReview=false)
            => p!=null && (p.Retired ? retired!=null && (HallWaitComplete(retired,date)||finalReview||DynastyEnding.IsComplete(date)) : retired==null);

        // Count distinct first-team seasons once; shorter active careers cannot pass
        // either the five-season evaluation or the original eight-season milestone rule.
        public static IEnumerable<PlayerData> ActiveHallCandidates(LeagueSimulation league,ISet<PlayerData> inducted)
            => league.Seasons.SelectMany(s=>s.PlayerKeys)
                .Where(p=>p!=null&&!p.Retired&&!inducted.Contains(p))
                .GroupBy(p=>p).Where(g=>g.Count()>=HallReviewContext.MinimumSeasons).Select(g=>g.Key);

        public string HallStatus(PlayerData p, LeagueSimulation league, DateTime date, HallReviewContext context=null,bool finalReview=false)
        {
            var induction=Induction(p);
            if (induction != null) return induction.WhileActive ? "현역 헌액" : "헌액";
            var retired = Retirement(p);
            if (!HallReviewReady(p,retired,date,finalReview)) return retired==null ? "은퇴" : "은퇴 후 3년 대기";
            if(!p.Retired && league.Seasons.Count(s=>s.Record(p)!=null)<HallReviewContext.MinimumSeasons)
                return "현역";
            bool qualified=(context??new HallReviewContext(league)).Evaluate(p,false).Qualified;
            return qualified ? (p.Retired ? "헌액 심사 대상" : "현역 헌액 대상") : "기준 미달";
        }
        // Called at annual career settlement and once more at the campaign ending.
        // An induction is permanent and the same player is never inducted twice.
        public int ReviewHallOfFame(LeagueSimulation league,DateTime date,bool finalReview=false)
        {
            var context=new HallReviewContext(league);
            var inducted=new HashSet<PlayerData>(HallOfFame.Select(h=>h.Player));
            int count=0;
            void Review(PlayerData p,bool active)
            {
                if(p==null||inducted.Contains(p))return;
                var review=context.Evaluate(p,false);
                if(!review.Qualified)return;
                HallOfFame.Add(new HallInduction{Player=p,Date=date,Achievement=(active?HallInduction.ActivePrefix:"")+review.Achievement});
                inducted.Add(p);count++;
            }
            foreach(var entry in Retirements)
                if(entry.Player!=null&&entry.Player.Retired&&HallReviewReady(entry.Player,entry,date,finalReview))
                    Review(entry.Player,false);
            // Materialize before the induction set changes during enumeration.
            foreach(var p in ActiveHallCandidates(league,inducted).ToList())
                Review(p,true);
            return count;
        }
        public const int JerseyMinimumSeasons = 8;
        public const string JerseyCriteria = "은퇴 후 해당 구단 유효 8시즌 이상. 종합 70점 및 구단 WAR 20(불펜 12) 이상 또는 기존 누적 기록 기준 및 구단 WAR 15(불펜 9) 이상. 영구결번 기록은 유지.";
        public const string JerseyScoreCriteria = "구단 통산 WAR 45점(타자·선발 35 / 불펜 22), 최고 5시즌 WAR 20점(22 / 13), 유효 시즌 15점(12시즌 만점), 누적 기록 10점, MVP·골든글러브·수비상·우승 시즌 10점. 유효 시즌: 250PA / 80IP / 30등판.";
        // At least a meaningful amount of regular-season work must have been played
        // FOR THIS CLUB; a single late-season appearance no longer earns a season.
        public static bool JerseyMeaningful(ClubSeasonSplit split) =>
            split != null && (split.Batting.PA >= 250 || split.Pitching.Outs >= 240 || split.PitchingGames >= 30);

        public static int JerseySeasons(LeagueSimulation league, PlayerData player, int clubId)
        {
            int seasons = 0;
            foreach (var season in league.Seasons)
            {
                var r = season.Record(player);
                if (r?.ClubSplits != null && r.ClubSplits.TryGetValue(clubId, out var split) && JerseyMeaningful(split))
                    seasons++;
            }
            return seasons;
        }
        public static bool JerseyMerit(CareerTotals t)
        {
            if (t.Seasons < JerseyMinimumSeasons) return false;
            return t.Player.IsPitcher
                ? t.Pitching.W >= 100 || t.Pitching.Saves >= 180 || t.Pitching.Holds >= 200 ||
                    t.Pitching.Saves + t.Pitching.Holds >= 250 || t.Pitching.K >= 1100
                : t.Batting.H >= 1200 || t.Batting.HR >= 200;
        }
        private static float JerseyFraction(float value,float target)=>Math.Max(0f,Math.Min(1f,value/target));
        public static JerseyReview AssessJersey(CareerTotals totals,ClubCareerWar club,int honors,int championships)
        {
            var p=totals.Pitching;var b=totals.Batting;
            var h=new JerseyReview{Totals=totals,MeaningfulSeasons=club?.MeaningfulSeasons??0,
                War=club?.War??0f,PeakWar=club?.PeakWar??0f,Awards=honors,ChampionshipSeasons=championships,
                Reliever=totals.Player.IsPitcher&&totals.PitchingGames>0&&p.Starts*2<totals.PitchingGames};
            h.WarPoints=45f*JerseyFraction(h.War,h.Reliever?22f:35f);
            h.PeakPoints=20f*JerseyFraction(h.PeakWar,h.Reliever?13f:22f);
            h.TenurePoints=15f*JerseyFraction(h.MeaningfulSeasons,12);
            float volume=totals.Player.IsPitcher
                ? Math.Max(JerseyFraction(p.W,100),Math.Max(JerseyFraction(p.K,1100),Math.Max(JerseyFraction(p.Saves,180),Math.Max(JerseyFraction(p.Holds,200),JerseyFraction(p.Saves+p.Holds,250)))))
                : Math.Max(JerseyFraction(b.H,1200),JerseyFraction(b.HR,200));
            h.VolumePoints=10f*volume;
            h.HonorPoints=Math.Min(10f,honors+championships*2f);
            h.Score=(float)Math.Round(h.WarPoints+h.PeakPoints+h.TenurePoints+h.VolumePoints+h.HonorPoints,1,MidpointRounding.AwayFromZero);
            h.Traditional=JerseyMerit(totals)&&h.War>=(h.Reliever?9f:15f);
            h.Qualified=h.MeaningfulSeasons>=JerseyMinimumSeasons&&
                (h.Traditional||h.Score>=70f&&h.War>=(h.Reliever?12f:20f));
            return h;
        }
        public JerseyReview ReviewJersey(PlayerData p,int clubId,LeagueSimulation league,CareerWarContext context=null)
        {
            context??=new CareerWarContext(league);
            var totals=Totals(league,p,clubId);
            int honors=0,championships=0;
            var numbers=new List<(int Number,int Year,bool Meaningful)>();
            foreach(var season in league.Seasons)
            {
                var record=season.Record(p);
                if(record?.ClubSplits==null||!record.ClubSplits.TryGetValue(clubId,out var split))continue;
                bool meaningful=JerseyMeaningful(split);
                if(split.LastJerseyNumber>=1&&split.LastJerseyNumber<=99)numbers.Add((split.LastJerseyNumber,season.Year,meaningful));
                if(meaningful&&season.Postseason?.Complete==true&&season.Postseason.Champion?.Id==clubId)championships++;
                if(season.Awards?.Mvp?.Player==p&&season.Awards.Mvp.LastClubId==clubId)honors+=3;
                if(season.Awards!=null)
                    honors+=season.Awards.Awards.Count(a=>a.Category!=null&&(a.Category.StartsWith("골든글러브",StringComparison.Ordinal)||a.Category.StartsWith("수비상",StringComparison.Ordinal))&&a.Winners.Any(w=>w.Player==p&&w.LastClubId==clubId));
            }
            var review=AssessJersey(totals,context.ForClub(p,clubId),honors,championships);
            review.Number=numbers.GroupBy(n=>n.Number).OrderByDescending(g=>g.Count(n=>n.Meaningful))
                .ThenByDescending(g=>g.Count()).ThenByDescending(g=>g.Max(n=>n.Year)).ThenBy(g=>g.Key)
                .Select(g=>g.Key).FirstOrDefault();
            var retired=Retirement(p);
            // Legacy seasons may not know the exact number. Never borrow it from another club.
            if(review.Number==0&&retired?.LastClubId==clubId&&retired.LastJerseyNumber>=1&&retired.LastJerseyNumber<=99)
                review.Number=retired.LastJerseyNumber;
            return review;
        }
        public static string JerseyProgress(LeagueSimulation league,PlayerData p,int clubId)
        {
            // Kept for call sites that only need performance (not number ownership).
            var totals=Totals(league,p,clubId);
            var c=new CareerWarContext(league).ForClub(p,clubId);
            return "구단 유효 시즌 "+(c?.MeaningfulSeasons??0)+"/"+JerseyMinimumSeasons+" · 구단 WAR "+(c?.War??0).ToString("0.0")+" · "+totals.Brief;
        }
        public string JerseyProblem(PlayerData p,int clubId,LeagueSimulation league,out int number,CareerWarContext context=null)
        {
            number=0;
            if(Retirement(p)==null)return "은퇴 선수만 지정할 수 있습니다.";
            if(clubId<0||clubId>=league.Clubs.Count)return "구단 정보가 없습니다.";
            if(JerseyHonors.Any(h=>h.Player==p&&h.ClubId==clubId))return "이미 이 구단의 영구결번입니다.";
            if(JerseySeasons(league,p,clubId)<JerseyMinimumSeasons)return "구단 유효 8시즌 기준 미달";
            var review=ReviewJersey(p,clubId,league,context);
            if(!review.Qualified)return "구단 WAR·공헌도 종합 기준 미달";
            number=review.Number;
            if(number<1||number>99)return "이 구단에서 사용한 과거 등번호 기록이 없습니다.";
            if(!league.Clubs[clubId].Roster.CanReserveRetiredNumber(number))return "대표 등번호가 이미 영구결번입니다.";
            return null;
        }
        public string HonorJersey(PlayerData p,int clubId,LeagueSimulation league,DateTime date,CareerWarContext context=null)
        {
            string error=JerseyProblem(p,clubId,league,out int number,context);
            if(error!=null)return error;
            if(!league.Clubs[clubId].Roster.ReserveRetiredNumber(number))return "등번호 상태가 변경되었습니다.";
            JerseyHonors.Add(new JerseyHonor{Player=p,ClubId=clubId,Number=number,Date=date});
            league.Business?.RecordFranchiseHonor(clubId,date,p.Name + " 영구결번",1.5f);
            if(ContractRules.Ambition(p)==PlayerAmbitionKind.RetiredNumber){var ambition=ContractRules.EnsureAmbition(p);ambition.Achieved=true;ambition.Satisfaction=100f;ambition.LastReport="영구결번 목표 달성";}
            return null;
        }

        // FA 결산 직후. 미계약·방출 선수도 해마다 한 번만 나이와 은퇴 여부를 처리한다.
        public string ProcessSeasonEnd(GameSession session, DateTime date)
        {
            if (date.Month != 12 || date.Year <= LastProcessedSeason) return "";
            LastProcessedSeason = date.Year;
            var league = session.League;
            foreach (var candidate in session.Tryouts.Candidates.Where(c => c.Source == "구단 방출").ToList())
            {
                var p = candidate.Player;
                if (p.Retired) { session.Tryouts.Candidates.Remove(candidate); continue; }
                var release = session.Rivals.LastRelease(p);
                if (release?.Date == date) continue; // FA closing already aged this player today.
                p.Age++;
                if (TryRetireUnattached(p, release?.ClubId ?? 0, p.JerseyNumber, league, date)) session.Tryouts.Candidates.Remove(candidate);
            }
            var employed = new HashSet<PlayerData>(league.Clubs.SelectMany(c => RosterManagement.Players(c.Roster)));
            foreach (var c in session.FreeAgents.Candidates) employed.Add(c.Player);
            foreach (var c in session.Tryouts.Candidates) employed.Add(c.Player);
            foreach (var c in session.ForeignMarket.Candidates) employed.Add(c.Player);
            foreach(var c in session.Overseas.Cases.Where(x=>x.Away))employed.Add(c.Player);
            foreach (var p in KnownPlayers(league).Where(p => !p.Retired && !employed.Contains(p)).ToList())
            {
                if (session.Rivals.LastRelease(p)?.Date == date) continue;
                p.Age++;
                TryRetireUnattached(p, -1, 0, league, date);
            }
            // Resolve actual year-end retirees before AI clubs may retire their jersey numbers.
            LegendSuccession.ResolveRetirements(session,date);
            int inducted = ReviewHallOfFame(league,date), jersey = 0;
            var jerseyWar=new CareerWarContext(league);
            foreach (var entry in Retirements)
            {
                // 상대 구단은 구단 성적 기준을 충족하는 선수의 번호를 자동으로 영구결번한다.
                for (int id = 1; id < league.Clubs.Count; id++)
                    if (HonorJersey(entry.Player, id, league, date,jerseyWar) == null) jersey++;
            }
            session.Staff.SyncRetiredCandidates(this, date);
            var ownRetired = Retirements.Where(r => r.Date == date && (r.LastClubId == 0 || Totals(league, r.Player, 0).Played)).ToList();
            int total = Retirements.Count(r => r.Date == date);
            string summary = "\n\n커리어 결산: 리그 은퇴 " + total + "명 / 명예의 전당 헌액 " + inducted + "명 / 타 구단 영구결번 " + jersey + "건";
            if (ownRetired.Count > 0) summary += "\n우리 구단 출신 은퇴: " + string.Join(", ", ownRetired.Take(5).Select(r => r.Player.Name)) + (ownRetired.Count > 5 ? " 외 " + (ownRetired.Count - 5) + "명" : "");
            return summary;
        }
    }
}



