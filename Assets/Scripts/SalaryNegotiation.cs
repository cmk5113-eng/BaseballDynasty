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
            float bonusShare = Clip(.12f + .08f * workload + .15f * quality * workload, .10f, .35f);
            float previousTotal = ForeignPlayerMarket.UsdToEok(ForeignPlayerMarket.PreviousContractUsd(p));
            float total = (float)Math.Round(Clip(previousTotal * factor, RosterManagement.MinimumSalaryEok + .01f, 1000f), 2);
            if (p.IsAsianQuota) total = Math.Min(total, ForeignPlayerMarket.AsianRenewalMaxEok(p));
            float bonus = (float)Math.Round(Clip(total * bonusShare, .01f, total - RosterManagement.MinimumSalaryEok), 2);
            float salary = (float)Math.Round(total - bonus, 2);
            int rejects = Rejections(p);
            float discount = rejects >= 3 ? 0f : .05f + Math.Max(0, Math.Min(100, negotiation) - 50) * .001f - rejects * .015f;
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
            float adjustment = 1f;
            string evidence = "직전 시즌 1군 기록 없음 · 기존 연봉 및 등록일 기준";
            var season = league?.Seasons.FirstOrDefault(s => s.Year == p.RenewalPendingSeason - 1 && s.Complete);
            var record = season?.Record(p);
            if (record != null && p.IsPitcher && record.Pitching.Outs > 0)
            {
                var line = record.Pitching;
                // A record with positive outs guarantees a nonempty league pitching sample.
                float average = Analytics(season, batch).LeagueEra;
                float reliability = Clip(line.Outs / 300f, 0f, 1f);
                float quality = Clip((average - line.ERA) / Math.Max(1f, average), -0.7f, 0.7f);
                float workload = Clip(line.Outs / 360f, 0f, 1f);
                adjustment += reliability * quality * 0.35f + workload * 0.10f;
                evidence = season.Year + "년 1군 " + record.PitchingGames + "G / " + line.IP + "IP / ERA " + line.ERA.ToString("0.00");
            }
            else if (record != null && !p.IsPitcher && record.Batting.PA > 0)
            {
                var line = record.Batting;
                int wrc = Analytics(season, batch).WrcPlus(line);
                float reliability = Clip(line.PA / 350f, 0f, 1f);
                adjustment += reliability * Clip((wrc - 100f) / 100f, -0.7f, 0.7f) * 0.35f + Clip(line.PA / 500f, 0f, 1f) * 0.10f;
                evidence = season.Year + "년 1군 " + line.PA + "PA / OPS " + line.OPS.ToString("0.000") + " / wRC+ " + wrc;
            }
            adjustment *= PlayerAgent.RenewalPremium(p);
            float asking = Up(Clip(Math.Max(p.SalaryEok * 0.75f, baseline * adjustment), RosterManagement.MinimumSalaryEok, 1000f));
            int rejects = Rejections(p);
            float discount = 0.05f + Math.Max(0, Math.Min(100, negotiation) - 50) * 0.001f;
            discount = Clip(discount + PlayerAgent.RenewalDiscount(p), 0.015f, 0.15f);
            float floor = Up(Math.Max(RosterManagement.MinimumSalaryEok, Math.Max(p.SalaryEok * 0.75f, asking * (1f - discount + Math.Min(3, rejects) * 0.015f))));
            floor = Math.Min(asking, floor);
            if (rejects >= 3) floor = asking;
            return new SalaryQuote { AskingEok = asking, MinimumEok = floor, CounterEok = Math.Min(asking, Up(Math.Max(floor, asking * 0.98f))), Rejections = rejects, Evidence = evidence };
        }

        public void Record(PlayerData p, DateTime date, float offer, SalaryQuote quote, string outcome, float bonus = 0f)
        {
            // Repeating the same rejected offer on the same date cannot repeatedly damage morale.
            if (outcome == "거절" && Offers.Any(o => o.Player == p && o.Season == p.RenewalPendingSeason &&
                o.Date == date && o.Outcome == outcome && Math.Abs(o.OfferedEok - offer) < 0.0001f && Math.Abs(o.OfferedBonusEok - bonus) < 0.0001f)) return;
            Offers.Add(new SalaryOfferRecord { Player = p, Date = date, Season = p.RenewalPendingSeason,
                PreviousEok = p.SalaryEok, OfferedEok = offer, AskingEok = quote.AskingEok, OfferedBonusEok = bonus, AskingBonusEok = quote.AskingBonusEok, Outcome = outcome });
            var mood = ClubhouseData.Profile(p);
            if (outcome == "거절")
            {
                mood.Morale = Clip(mood.Morale - 1.5f, 0f, 100f);
                mood.Unrest = Clip(mood.Unrest + 2f, 0f, 100f);
            }
            else
            {
                mood.Morale = Clip(mood.Morale + (offer >= quote.AskingEok ? 3f : 1f), 0f, 100f);
                mood.Unrest = Clip(mood.Unrest - 4f, 0f, 100f);
            }
        }
    }
}
