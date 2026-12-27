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
                return ratio >= 1f ? Clip(.35f + .22f * (ratio - 1f), .35f, .65f) :
                    Clip(.35f * ratio * ratio * ratio, .02f, .35f);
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
                    chance = ratio >= 1f ? Clip(.65f + .40f * (ratio - 1f), .65f, .95f) :
                        Clip(.65f * ratio * ratio * ratio, .02f, .65f);
                }
                total += chance * weight; weights += weight;
            }
            return Clip(total / Math.Max(1f, weights), .02f, .95f);
        }

        public static float ExpectedAnnualOptions(PlayerData p, LeagueSimulation league, int contractYear, ContractTerms terms, float baseOption = 0f)
        {
            float registrationChance = Clip(.18f + .75f * p.LastSeasonRegistrationDays / RosterManagement.RegistrationDaysPerSeason, .18f, .93f);
            float expected = Math.Max(0f, baseOption) * registrationChance;
            if (terms != null)
                foreach (var option in terms.Incentives)
                    if (option != null) expected += option.AmountEok * ConditionProbability(p, league, contractYear, option.Metric, option.Threshold);
            return expected;
        }

        public static float ValuedAnnualOptions(PlayerData p, LeagueSimulation league, int year, ContractTerms terms, float baseOption = 0f)
            => ExpectedAnnualOptions(p, league, year, terms, baseOption) * (.60f + .60f * PlayerAgent.OptionWeight(p));

        private static float NegotiationDiscount(PlayerData p, int negotiation, int rejects)
        {
            if (rejects >= 3) return 0f;
            float discount = .055f + (Clip(negotiation, 0, 100) - 50f) * .0012f + PlayerAgent.RenewalDiscount(p);
            var mood = p.Psychology;
            if (mood != null)
            {
                discount += (mood.ManagerTrust - 60f) * .0004f - mood.Unrest * .0003f;
                if (mood.TradeRequest) discount -= .025f;
                if (mood.Personality == PlayerPersonality.Loyal) discount += .015f;
            }
            return Math.Max(0f, Clip(discount, .015f, .15f) - rejects * .025f);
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
            float factor = season == null ? .85f : Clip(.72f + .28f * workload + .75f * quality * workload, .50f, 1.65f);
            if (season != null && record != null)
                factor = Clip(factor * (.96f + .12f * RecentPerformance(p, league, p.RenewalPendingSeason, batch)), .50f, 1.70f);
            factor = Clip(factor * PlayerAgent.RenewalPremium(p), .50f, 1.75f);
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
                AskingEok = salary, MinimumEok = floorSalary, CounterEok = Math.Min(salary, Up(Math.Max(floorSalary, salary * .98f))),
                AskingBonusEok = bonus, MinimumBonusEok = floorBonus, CounterBonusEok = Math.Min(bonus, Up(Math.Max(floorBonus, bonus * .98f))),
                Rejections = rejects, Evidence = evidence
            };
        }

        public SalaryQuote Quote(PlayerData p, LeagueSimulation league, int negotiation) => Quote(p, league, negotiation, null);

        // A batch is scoped to one list/renewal operation; never retain analytics across simulation or save/load.
        public SalaryQuote Quote(PlayerData p, LeagueSimulation league, int negotiation, Dictionary<LeagueSeason, LeagueAnalytics> batch)
        {
            if (p.IsForeignPlayer) return ForeignQuote(p, league, negotiation, batch);
            float baseline = RosterManagement.AskingSalary(p);
            float form = RecentPerformance(p, league, p.RenewalPendingSeason, batch);
            float adjustment = 1f + .38f * form;
            string evidence = "직전 시즌 1군 기록 없음 · 기존 연봉 및 등록일 기준";
            var season = league?.Seasons.FirstOrDefault(s => s.Year == p.RenewalPendingSeason - 1 && s.Complete);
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
            else if (season != null && p.ServiceSeasons > 0 && p.LastSeasonRegistrationDays < 60)
                adjustment *= .88f;
            if (season != null) evidence += " · 최근 2시즌 성적 " + (form >= .30f ? "우수" : form <= -.20f ? "부진" : "보통");
            if (season?.Awards?.Mvp?.Player == p) adjustment += .08f;
            adjustment *= PlayerAgent.RenewalPremium(p);
            float asking = Up(Clip(Math.Max(p.SalaryEok * .75f, baseline * adjustment), RosterManagement.MinimumSalaryEok, 1000f));
            int rejects = Rejections(p);
            float discount = NegotiationDiscount(p, negotiation, rejects);
            float floor = Up(Math.Max(RosterManagement.MinimumSalaryEok, Math.Max(p.SalaryEok * .75f, asking * (1f - discount))));
            floor = Math.Min(asking, floor);
            if (rejects >= 3) floor = asking;
            return new SalaryQuote { AskingEok = asking, MinimumEok = floor, CounterEok = Math.Min(asking, Up(Math.Max(floor, asking * 0.98f))), Rejections = rejects, Evidence = evidence };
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

