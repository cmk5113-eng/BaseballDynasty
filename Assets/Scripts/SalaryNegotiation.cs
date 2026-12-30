using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class SalaryQuote
    {
        public float AskingEok, MinimumEok, CounterEok;
        public float AskingBonusEok, MinimumBonusEok, CounterBonusEok;
        public float AskingTotalEok => AskingEok + AskingBonusEok;
        public int Rejections;
        public string Evidence;
    }

    public sealed class SalaryOfferRecord
    {
        public PlayerData Player;
        public DateTime Date;
        public int Season;
        public float PreviousEok, OfferedEok, AskingEok;
        public float OfferedBonusEok, AskingBonusEok;
        public string Outcome;
    }

    // Non-FA one-year renewals. No exact player ability or acceptance threshold is displayed.
    public sealed class SalaryNegotiationData
    {
        public readonly List<SalaryOfferRecord> Offers = new();
        private static float Clip(float x, float lo, float hi) => Math.Max(lo, Math.Min(hi, x));
        private static float Up(float x) => (float)(Math.Ceiling(x * 100d - 0.0001d) / 100d);
        public int Rejections(PlayerData p) => Offers.Count(o => o.Player == p && o.Season == p.RenewalPendingSeason && o.Outcome == "거절");

        // Use only observed first-team performance and the previous guaranteed package.
        // A small sample is shrunk toward neutral, and relievers have a lower innings target.
        private static LeagueAnalytics Analytics(LeagueSeason season, Dictionary<LeagueSeason, LeagueAnalytics> batch)
        {
            if (batch == null) return new LeagueAnalytics(season);
            if (!batch.TryGetValue(season, out var analytics))
                batch[season] = analytics = new LeagueAnalytics(season);
            return analytics;
        }

        // Salary valuation is an absolute market target, not a multiplier on last
        // year's salary. Future contract years age along the same curve as the
        // player's physical career (including the existing MLB title delay).
        public static float AgeValue(PlayerData p, int futureYears = 0)
        {
            int age = p.Age + Math.Max(0, futureYears) -
                (PlayerTitles.HasMajorLeaguer(p) ? PlayerAging.MajorLeaguerDelayYears : 0);
            int decline = Math.Max(0, age - 30);
            return Clip(1f - .035f * Math.Min(4, decline) - .055f * Math.Max(0, decline - 4), .40f, 1f);
        }

        public static int RecommendedFAYears(PlayerData p)
        {
            int age = p.Age - (PlayerTitles.HasMajorLeaguer(p) ? PlayerAging.MajorLeaguerDelayYears : 0);
            int years = age <= 30 ? 4 : age <= 33 ? 3 : age <= 36 ? 2 : 1;
            return Math.Min(years, Math.Max(1, 44 - p.Age));
        }

        private struct DomesticMarket
        {
            public float Value, LatestWorkload, LatestQuality, LatestFarmValue, LatestFarmWorkload, LatestFarmQuality;
            public bool HasLatest, PlayedLatest, LatestMvp, HasHistory;
        }

        private static bool IsStarter(PlayerData p, SeasonPlayerRecord record) =>
            record.PitchingGames > 0 ? record.Pitching.Starts * 2 >= record.PitchingGames : p.PrimaryPosition == "SP";

        // Match the workload bands used for raises and DEV salary diagnostics.
        internal static float MajorWorkload(PlayerData p, SeasonPlayerRecord record)
        {
            if (record == null) return 0f;
            return p.IsPitcher ? Clip(record.Pitching.Outs / (IsStarter(p, record) ? 450f : 150f), 0f, 1.2f) :
                Clip(record.Batting.PA / 500f, 0f, 1.2f);
        }

        internal static float FarmWorkload(PlayerData p, SeasonPlayerRecord record)
        {
            if (record == null) return 0f;
            return p.IsPitcher ? Clip(record.Pitching.Outs / (IsStarter(p, record) ? 300f : 120f), 0f, 1f) :
                Clip(record.Batting.PA / 350f, 0f, 1f);
        }

        private static DomesticMarket Market(PlayerData p, int year, LeagueSimulation league,
            Dictionary<LeagueSeason, LeagueAnalytics> batch)
        {
            float min = LeagueEconomy.MinimumDomesticSalary(year), wage = LeagueEconomy.SalaryIndex(year);
            float ability = p.IsPitcher ? (p.Stuff+p.Control+p.Velocity+p.Stamina)/4f :
                (p.Contact+p.Power+p.Discipline+p.Athleticism)/4f;
            float strength = Clip(ability-55f,0f,45f);
            float talent = min + strength*strength*.0045f*wage;
            var result = new DomesticMarket();
            float weighted = 0f, weights = 0f;
            // Explicitly include zero-production seasons when the player was already
            // a professional. Skipping them would treat an injured or demoted player
            // as though their last good year had just happened.
            if (league != null)
                for (int age = 1; age <= 2; age++)
                {
                    int recordYear = year-age;
                    var season = league.Seasons.LastOrDefault(x=>x.Year==recordYear&&x.Complete);
                    if (season==null || p.DraftEntrySeason>recordYear) continue;
                    var record=season.Record(p);
                    float workload=0f,quality=0f,role=3.3f;
                    bool mvp=season.Awards?.Mvp?.Player==p;
                    if (p.IsPitcher && record!=null && record.Pitching.Outs>0)
                    {
                        var a=record.Pitching;
                        bool starter=IsStarter(p,record);
                        workload=MajorWorkload(p,record);
                        role=starter?3.8f:2.0f;
                        var analytics=Analytics(season,batch);
                        quality=analytics.LeagueEra>0f?Clip(1f-analytics.EraMinus(a)/100f,-.75f,1f):0f;
                    }
                    else if (!p.IsPitcher && record!=null && record.Batting.PA>0)
                    {
                        workload=MajorWorkload(p,record);
                        quality=Clip(Analytics(season,batch).WrcPlus(record.Batting)/100f-1f,-.75f,1f);
                    }
                    float farmValue = 0f, farmUse = 0f, farmQuality = 0f;
                    if (workload < .5f)
                    {
                        var farm = league.Futures.ForYear(recordYear);
                        var reserve = farm?.Record(p);
                        if (reserve != null)
                        {
                            farmUse = FarmWorkload(p, reserve);
                            if (farmUse > 0f)
                            {
                                var analytics = Analytics(farm,batch);
                                farmQuality = p.IsPitcher ?
                                    (analytics.LeagueEra > 0f ? Clip(1f - analytics.EraMinus(reserve.Pitching) / 100f, -.5f, .5f) : 0f) :
                                    Clip(analytics.WrcPlus(reserve.Batting) / 100f - 1f, -.5f, .5f);
                                // A full 2군 season has a real salary value, below a
                                // comparable 1군 season. Relievers use their own workload.
                                farmValue = 1.10f * farmUse * Clip(1f + farmQuality, .5f, 1.5f) * (1f - workload);
                            }
                        }
                    }
                    float production=min+(role*workload*Clip(1f+1.25f*quality,.25f,2.25f)+(mvp?1.5f:0f)+farmValue)*wage;
                    float weight=age==1?1f:.45f;
                    weighted+=production*weight;weights+=weight;
                    if (age==1)
                    {
                        result.HasLatest=true;result.PlayedLatest=workload>0f;result.LatestMvp=mvp;
                        result.LatestWorkload=workload;result.LatestQuality=quality;result.LatestFarmValue=farmValue;
                        result.LatestFarmWorkload=farmUse;result.LatestFarmQuality=farmQuality;
                    }
                }
            result.HasHistory=weights>0f;
            if (result.HasHistory)
                result.Value=.35f*talent+.65f*(weighted/weights);
            else
            {
                // Opening rosters lack historical box scores; use the conservative
                // registration estimate and limit the first renewal's increase.
                float use=Clip(p.LastSeasonRegistrationDays/(float)RosterManagement.RegistrationDaysPerSeason,0f,1f);
                result.Value=min+(talent-min)*(.45f+.55f*use);
            }
            return result;
        }

        // Lifetime service is not reset by FA. Initial-roster youngsters and
        // drafted players who debut late after military service may also qualify.
        private static bool EarlyCareerLowPaid(PlayerData p, int year) =>
            !p.IsForeignPlayer && p.FAContractsSigned == 0 &&
            Math.Max(p.ServiceSeasons, p.PostingServiceSeasons) <= 3 &&
            (p.DraftEntrySeason > 0 || p.Age <= 26) &&
            p.SalaryEok > 0f && p.SalaryEok <= 1.5f * LeagueEconomy.SalaryIndex(year - 1);

        private static float EarlyCareerRaiseCeiling(PlayerData p, int year, DomesticMarket market)
        {
            if (!EarlyCareerLowPaid(p, year) || !market.HasLatest || !market.PlayedLatest ||
                market.LatestWorkload < .65f || market.LatestQuality < -.10f)
                return 0f;
            // Separate real first-team breakthroughs from a high hidden rating or
            // a good handful of plate appearances. The higher tier needs volume.
            float multiplier = market.LatestWorkload >= .9f &&
                (market.LatestMvp || market.LatestQuality >= .45f) ? 3f :
                market.LatestQuality >= .25f ? 2f : 1.6f;
            // Also cap the absolute increase in indexed base-year money. Once a
            // player earns a regular salary the ordinary annual limits take over.
            return Math.Min(p.SalaryEok * multiplier,
                p.SalaryEok + 1.25f * LeagueEconomy.SalaryIndex(year));
        }

        // Allow earned pay to catch up gradually beyond the rookie exception.
        // Only observed playing time and actual production qualify; the boost
        // tapers out at 2.0억 for majors and 1.2억 for the farm (base-year money).
        private static float LowPaidCatchUp(PlayerData p, int year, DomesticMarket market)
        {
            if (!market.HasLatest) return 0f;
            float wage = LeagueEconomy.SalaryIndex(year);
            float realPay = p.SalaryEok / wage;
            float major = 0f, farm = 0f;
            if (market.LatestWorkload >= .30f && market.LatestQuality >= -.20f)
            {
                float use = Clip((market.LatestWorkload - .30f) / .70f, 0f, 1f);
                float quality = Clip((market.LatestQuality + .20f) / .65f, 0f, 1f);
                major = (.12f + .12f * use + .10f * quality) * Clip(2f - realPay, 0f, 1f);
            }
            if (market.LatestFarmWorkload >= .5f && market.LatestFarmQuality >= -.20f)
            {
                float use = Clip((market.LatestFarmWorkload - .5f) / .5f, 0f, 1f);
                float quality = Clip((market.LatestFarmQuality + .20f) / .65f, 0f, 1f);
                farm = (.09f + .07f * use + .04f * quality) *
                    Clip((1.2f - realPay) / .6f, 0f, 1f) * (1f - market.LatestWorkload);
            }
            return Math.Max(major, farm) * wage;
        }

        // Keep ordinary raises and the 25% cut floor. Low-paid pre-FA rookies who
        // prove themselves in the majors can catch up to their observed market.
        public static float DomesticAsking(PlayerData p,int year,LeagueSimulation league=null,
            Dictionary<LeagueSeason,LeagueAnalytics> batch=null)
        {
            var market=Market(p,year,league,batch);
            float min=LeagueEconomy.MinimumDomesticSalary(year), previous=Math.Max(min,p.SalaryEok);
            float age=AgeValue(p);
            float target=Math.Max(min,market.Value*age*PlayerAgent.RenewalPremium(p));
            float desired=previous+(target-previous)*(target>=previous?.45f:.40f);
            bool exceptional=market.LatestMvp || market.LatestWorkload>=.9f&&market.LatestQuality>=.45f;
            bool standout=exceptional || market.LatestWorkload>=.65f&&market.LatestQuality>=.25f;
            float rate=!market.HasLatest?.05f:!market.PlayedLatest?(market.LatestFarmValue>=.3f?.04f:0f):exceptional?.18f:standout?.12f:market.LatestQuality>=0f?.08f:.03f;
            float ageRaise=.60f+.40f*age;
            float raise=previous*rate;
            float wage=LeagueEconomy.SalaryIndex(year);
            if (!market.PlayedLatest && market.LatestFarmValue >= .3f && previous < wage)
                raise=Math.Max(raise,.03f*wage);
            // Low-paid, proven young breakouts can catch up in absolute currency
            // rather than being trapped forever near the minimum salary.
            if (market.PlayedLatest&&standout&&previous<2f*wage)
                raise=Math.Max(raise,(exceptional?.45f:.25f)*wage);
            float catchUp = EarlyCareerRaiseCeiling(p, year, market);
            // Preserve the previous rookie tiers instead of stacking the two
            // catch-up rules. Market demand still limits any actual raise.
            if (catchUp <= previous && target > previous)
                raise = Math.Max(raise, LowPaidCatchUp(p, year, market));
            if (catchUp > previous && target > previous)
            {
                // A first regular season need not take several years to catch up.
                // Still require that the performance-based market supports the pay.
                desired = Math.Max(desired, Math.Min(target, catchUp));
                raise = Math.Max(raise, catchUp - previous);
            }
            float ceiling=(float)(Math.Floor((previous+raise*ageRaise)*100d+.0001d)/100d);
            float floor=Up(Math.Max(min,p.SalaryEok*.75f));
            return Math.Max(floor,Math.Min(ceiling,Up(Clip(desired,min,1000f))));
        }

        // Free-agent value is projected across the guaranteed years, with a
        // market premium and modest prior-pay anchor. Price the entire guarantee
        // (salary + the existing 32% signing bonus), not salary alone.
        public static float FAAnnualSalary(PlayerData p,int year,int years,LeagueSimulation league=null,
            Dictionary<LeagueSeason,LeagueAnalytics> batch=null)
        {
            batch ??= new Dictionary<LeagueSeason, LeagueAnalytics>();
            var market=Market(p,year,league,batch);
            int term=Math.Max(1,years);
            float projection=Enumerable.Range(0,term).Average(i=>AgeValue(p,i));
            float annualPackage=(.25f*Math.Max(LeagueEconomy.MinimumDomesticSalary(year),p.SalaryEok)+
                .75f*market.Value*1.18f)*projection;
            return Math.Max(LeagueEconomy.MinimumDomesticSalary(year), (float)Math.Round(annualPackage/1.32f,1));
        }

        // Recent observed production. Shrink small samples; evaluate starters and relievers
        // against different workloads. A batch lives only for the current operation.
        public static float RecentPerformance(PlayerData p, LeagueSimulation league, int year,
            Dictionary<LeagueSeason, LeagueAnalytics> batch = null, bool includeCurrent = false)
        {
            if (league == null) return 0f;
            float sum = 0f, weights = 0f;
            foreach (var season in league.Seasons.Where(x => x.Year <= (includeCurrent ? year : year - 1) &&
                (x.Complete || includeCurrent && x.Year == year)).OrderByDescending(x => x.Year).Take(2))
            {
                var record = season.Record(p);
                float weight = weights == 0f ? 1f : .45f;
                float gamesFraction = season.Complete ? 1f : Clip(season.GamesPlayed / (float)Math.Max(1, season.Schedule.Count), .20f, 1f);
                if (!season.Complete) weight *= gamesFraction;
                if (record == null) continue;
                float workload, quality;
                var analytics = Analytics(season, batch);
                if (p.IsPitcher)
                {
                    var line = record.Pitching;
                    if (line.Outs <= 0) continue;
                    bool starter = line.Starts * 2 >= Math.Max(1, record.PitchingGames);
                    workload = Clip(line.Outs / ((starter ? 450f : 150f) * gamesFraction), 0f, 1f);
                    quality = analytics.LeagueEra > 0f ? Clip(1f - analytics.EraMinus(line) / 100f, -.8f, 1f) : 0f;
                }
                else
                {
                    var line = record.Batting;
                    if (line.PA <= 0) continue;
                    workload = Clip(line.PA / (450f * gamesFraction), 0f, 1f);
                    quality = Clip(analytics.WrcPlus(line) / 100f - 1f, -.8f, 1f);
                }
                float signal = quality * workload + .28f * (workload - .55f);
                if (season.Awards?.Mvp?.Player == p) signal += .16f;
                sum += signal * weight; weights += weight;
            }
            return weights == 0f ? 0f : Clip(sum / Math.Max(1f, weights), -1f, 1.2f);
        }

        // An award is never priced as guaranteed money. For ordinary stat lines, easy
        // clauses earn higher credit, and improbable clauses earn little or none.
        public static float ConditionProbability(PlayerData p, LeagueSimulation league, int contractYear,
            ContractMetric metric, float threshold)
        {
            var records = league?.Seasons.Where(x => x.Complete && x.Year < contractYear)
                .OrderByDescending(x => x.Year).Take(2).ToList();
            if (records == null || records.Count == 0)
            {
                if (ContractRules.IsAward(metric)) return .08f;
                float typical = ContractRules.DefaultThreshold(metric, p);
                float ratio = ContractRules.LowIsBetter(metric) ? threshold / Math.Max(.01f, typical) : typical / Math.Max(.01f, threshold);
                return ratio >= 1f ? Clip(.50f + .30f * (ratio - 1f), .50f, .85f) :
                    Clip(.50f * ratio * ratio, .02f, .50f);
            }
            float total = 0f, weights = 0f;
            foreach (var season in records)
            {
                var r = season.Record(p);
                float weight = weights == 0f ? 1f : .55f;
                int clubId = r?.LastClubId ?? -1;
                float? actual = ContractRules.MetricValue(season, p, clubId, metric);
                float chance;
                if (ContractRules.IsAward(metric)) chance = actual.GetValueOrDefault() >= 1f ? .42f : .04f;
                else if (!actual.HasValue) chance = .06f;
                else
                {
                    float v = actual.Value;
                    float ratio = ContractRules.LowIsBetter(metric)
                        ? threshold / Math.Max(.01f, v) : v / Math.Max(.01f, threshold);
                    chance = ratio >= 1f ? Clip(.80f + .40f * (ratio - 1f), .80f, .98f) :
                        Clip(.80f * ratio * ratio, .02f, .80f);
                }
                total += chance * weight; weights += weight;
            }
            return Clip(total / Math.Max(1f, weights), .02f, .98f);
        }

        public static float ExpectedAnnualOptions(PlayerData p, LeagueSimulation league, int contractYear, ContractTerms terms, float baseOption = 0f)
        {
            float registrationChance = Clip(.25f + .72f * p.LastSeasonRegistrationDays / RosterManagement.RegistrationDaysPerSeason, .25f, .97f);
            float expected = Math.Max(0f, baseOption) * registrationChance;
            if (terms != null)
                foreach (var option in terms.Incentives)
                    if (option != null) expected += option.AmountEok * ConditionProbability(p, league, contractYear, option.Metric, option.Threshold);
            return expected;
        }

        public static float ValuedAnnualOptions(PlayerData p, LeagueSimulation league, int year, ContractTerms terms, float baseOption = 0f)
            => ExpectedAnnualOptions(p, league, year, terms, baseOption) * (.90f + .16f * PlayerAgent.OptionWeight(p));

        // Options are evaluated by who controls the additional year. An achievable
        // automatic extension or player option is worth more than a club option.
        // Cap salary credit relative to the guaranteed annual pay so an inflated
        // optional year cannot replace the guaranteed base of the contract.
        public static float ValuedExtension(PlayerData p, LeagueSimulation league, int year,
            ContractTerms terms, float salary)
        {
            if (terms == null || terms.Extension == ContractExtensionKind.None) return 0f;
            float chance = terms.Extension == ContractExtensionKind.Player ? .85f :
                terms.Extension == ContractExtensionKind.Club ? .25f :
                terms.Extension == ContractExtensionKind.Mutual ? .50f :
                .85f * ConditionProbability(p, league, year, terms.ExtensionMetric, terms.ExtensionThreshold);
            return Math.Min(terms.ExtensionSalaryEok, salary * 1.4f) * chance;
        }

        private static float Counter(float asking, float floor) =>
            Math.Min(asking, Up(floor + (asking - floor) * .40f));

        private static float NegotiationDiscount(PlayerData p, int negotiation, int rejects)
        {
            float discount = .16f + (Clip(negotiation, 0, 100) - 50f) * .002f + PlayerAgent.RenewalDiscount(p);
            var mood = p.Psychology;
            if (mood != null)
            {
                discount += (mood.ManagerTrust - 60f) * .0004f - mood.Unrest * .0003f;
                if (mood.TradeRequest) discount -= .025f;
                if (mood.Personality == PlayerPersonality.Loyal) discount += .015f;
            }
            return Math.Max(.05f, Clip(discount, .07f, .28f) - Math.Min(3, rejects) * .025f);
        }

        private SalaryQuote ForeignQuote(PlayerData p, LeagueSimulation league, int negotiation, Dictionary<LeagueSeason, LeagueAnalytics> batch)
        {
            var season = league?.Seasons.FirstOrDefault(s => s.Year == p.RenewalPendingSeason - 1 && s.Complete);
            var record = season?.Record(p);
            float workload = 0f, quality = 0f;
            string evidence = season == null ? "직전 시즌 완료 기록 없음 · 기존 계약총액 기준" : season.Year + "년 1군 출전 기록 없음";
            if (record != null && p.IsPitcher && record.Pitching.Outs > 0)
            {
                var line = record.Pitching;
                var analytics = Analytics(season, batch);
                bool starter = p.PrimaryPosition == "SP";
                workload = Clip(line.Outs / (starter ? 450f : 150f), 0f, 1f);
                if (analytics.LeagueEra > 0f) quality = Clip(1f - analytics.EraMinus(line) / 100f, -.8f, .8f);
                evidence = season.Year + "년 1군 " + line.IP + "IP / ERA " + line.ERA.ToString("0.00") +
                    " / 리그 ERA " + analytics.LeagueEra.ToString("0.00");
            }
            else if (record != null && !p.IsPitcher && record.Batting.PA > 0)
            {
                var line = record.Batting;
                int wrc = Analytics(season, batch).WrcPlus(line);
                workload = Clip(line.PA / 450f, 0f, 1f);
                quality = Clip(wrc / 100f - 1f, -.8f, .8f);
                evidence = season.Year + "년 1군 " + line.PA + "PA / OPS " + line.OPS.ToString("0.000") + " / wRC+ " + wrc;
            }
            float factor = season == null ? .85f : Clip(.72f + .28f * workload + .40f * quality * workload, .50f, 1.40f);
            if (season != null && record != null)
                factor *= .98f + .08f * RecentPerformance(p, league, p.RenewalPendingSeason, batch);
            float ageValue=AgeValue(p);
            float growthCap=workload>=.85f&&quality>=.35f?.15f:.08f;
            factor = Clip(factor * PlayerAgent.RenewalPremium(p) * (.65f+.35f*ageValue), .45f, 1f+growthCap*(.6f+.4f*ageValue));
            evidence += " · 연령 가치 "+Math.Round(ageValue*100f)+"%";
            float bonusShare = Clip(.12f + .08f * workload + .15f * quality * workload, .10f, .35f);
            float previousTotal = ForeignPlayerMarket.UsdToEok(ForeignPlayerMarket.PreviousContractUsd(p));
            float total = (float)Math.Round(Clip(previousTotal * factor, RosterManagement.MinimumSalaryEok + .01f, 1000f), 2);
            if (p.IsAsianQuota) total = Math.Min(total, ForeignPlayerMarket.AsianRenewalMaxEok(p));
            float bonus = (float)Math.Round(Clip(total * bonusShare, .01f, total - RosterManagement.MinimumSalaryEok), 2);
            float salary = (float)Math.Round(total - bonus, 2);
            int rejects = Rejections(p);
            float discount = NegotiationDiscount(p, negotiation, rejects);
            float floorSalary = Math.Min(salary, Up(Math.Max(RosterManagement.MinimumSalaryEok, salary * (1f - discount))));
            float floorBonus = Math.Min(bonus, Up(bonus * (1f - discount)));
            return new SalaryQuote {
                AskingEok = salary, MinimumEok = floorSalary, CounterEok = Counter(salary, floorSalary),
                AskingBonusEok = bonus, MinimumBonusEok = floorBonus, CounterBonusEok = Counter(bonus, floorBonus),
                Rejections = rejects, Evidence = evidence
            };
        }

        public SalaryQuote Quote(PlayerData p, LeagueSimulation league, int negotiation) => Quote(p, league, negotiation, null);

        // A batch is scoped to one list/renewal operation; never retain analytics across simulation or save/load.
        public SalaryQuote Quote(PlayerData p, LeagueSimulation league, int negotiation, Dictionary<LeagueSeason, LeagueAnalytics> batch)
        {
            batch ??= new Dictionary<LeagueSeason, LeagueAnalytics>();
            if (p.IsForeignPlayer) return ForeignQuote(p, league, negotiation, batch);
            int year=p.RenewalPendingSeason>0?p.RenewalPendingSeason:Math.Max(LeagueEconomy.BaseYear,p.SalaryEffectiveSeason);
            float form = RecentPerformance(p, league, year, batch);
            string evidence = "직전 시즌 1군 기록 없음 · 기존 연봉 및 등록일 기준";
            var season = league?.Seasons.FirstOrDefault(s => s.Year == year - 1 && s.Complete);
            var record = season?.Record(p);
            if (record != null && p.IsPitcher && record.Pitching.Outs > 0)
            {
                var line = record.Pitching;
                evidence = season.Year + "년 " + record.PitchingGames + "G / " + line.IP + "IP / ERA " + line.ERA.ToString("0.00");
            }
            else if (record != null && !p.IsPitcher && record.Batting.PA > 0)
            {
                var line = record.Batting;
                int wrc = Analytics(season, batch).WrcPlus(line);
                evidence = season.Year + "년 " + line.PA + "PA / OPS " + line.OPS.ToString("0.000") + " / wRC+ " + wrc;
            }
            if (season != null)
            {
                if (record == null || (p.IsPitcher ? record.Pitching.Outs == 0 : record.Batting.PA == 0))
                {
                    var farm = league.Futures.ForYear(season.Year);
                    var reserve = farm?.Record(p);
                    if (FarmWorkload(p, reserve) > 0f)
                        evidence = season.Year + "년 2군 " + (p.IsPitcher ? reserve.Pitching.IP + "IP / ERA " + reserve.Pitching.ERA.ToString("0.00") :
                            reserve.Batting.PA + "PA / OPS " + reserve.Batting.OPS.ToString("0.000")) + " · 육성·실전 성과 반영";
                    else evidence += " · 1·2군 출전 없음: 인상 제한";
                }
                else evidence += " · 최근 2시즌 성적 " + (form >= .30f ? "우수" : form <= -.20f ? "부진" : "보통");
            }
            float asking = DomesticAsking(p,year,league,batch);
            if (EarlyCareerLowPaid(p,year) && MajorWorkload(p,record) >= .65f && asking >= p.SalaryEok * 1.5f)
                evidence += " · 저연봉 신인·초년차 1군 활약 보상";
            evidence += " · 연령 가치 "+Math.Round(AgeValue(p)*100f)+"% / 전년 대비 "+
                (100f*(asking/Math.Max(RosterManagement.MinimumSalaryEok,p.SalaryEok)-1f)).ToString("+0.0;-0.0;0.0")+"%";
            int rejects = Rejections(p);
            float discount = NegotiationDiscount(p, negotiation, rejects);
            // Negotiate the change, not the whole salary: a positive raise never turns into a cut.
            float previous = Math.Max(LeagueEconomy.MinimumDomesticSalary(year), p.SalaryEok);
            float negotiated = asking >= previous ? previous + (asking - previous) * (1f - discount) :
                asking - (previous - asking) * discount;
            float floor = Up(Math.Max(LeagueEconomy.MinimumDomesticSalary(year), Math.Max(p.SalaryEok * .75f, negotiated)));
            floor = Math.Min(asking, floor);
            return new SalaryQuote { AskingEok = asking, MinimumEok = floor, CounterEok = Counter(asking, floor), Rejections = rejects, Evidence = evidence };
        }

        public void Record(PlayerData p, DateTime date, float offer, SalaryQuote quote, string outcome, float bonus = 0f, float valuedOffer = -1f)
        {
            // Repeating the same rejected offer on the same date cannot repeatedly damage morale.
            if (outcome == "거절" && Offers.Any(o => o.Player == p && o.Season == p.RenewalPendingSeason &&
                o.Date == date && o.Outcome == outcome && Math.Abs(o.OfferedEok - offer) < 0.0001f && Math.Abs(o.OfferedBonusEok - bonus) < 0.0001f)) return;
            Offers.Add(new SalaryOfferRecord { Player = p, Date = date, Season = p.RenewalPendingSeason,
                PreviousEok = p.SalaryEok, OfferedEok = offer, AskingEok = quote.AskingEok, OfferedBonusEok = bonus, AskingBonusEok = quote.AskingBonusEok, Outcome = outcome });
            var mood = ClubhouseData.Profile(p);
            if (outcome == "거절")
            {
                float offeredValue = valuedOffer >= 0f ? valuedOffer : offer + bonus;
                float gap = Clip(1f - offeredValue / Math.Max(.33f, quote.AskingTotalEok), 0f, .8f);
                float sensitivity = mood.Personality == PlayerPersonality.Sensitive || mood.Personality == PlayerPersonality.Ambitious ? 1.25f : 1f;
                mood.Morale = Clip(mood.Morale - (1f + gap * 6f) * sensitivity, 0f, 100f);
                mood.Unrest = Clip(mood.Unrest + (1.5f + gap * 8f) * sensitivity, 0f, 100f);
            }
            else
            {
                mood.Morale = Clip(mood.Morale + ((valuedOffer >= 0f ? valuedOffer : offer + bonus) >= quote.AskingTotalEok ? 3f : 1f), 0f, 100f);
                mood.Unrest = Clip(mood.Unrest - 4f, 0f, 100f);
            }
        }
    }
}


