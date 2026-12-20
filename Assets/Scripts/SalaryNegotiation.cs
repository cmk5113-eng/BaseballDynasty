using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class SalaryQuote
    {
        public float AskingEok, MinimumEok, CounterEok;
        public int Rejections;
        public string Evidence;
    }

    public sealed class SalaryOfferRecord
    {
        public PlayerData Player;
        public DateTime Date;
        public int Season;
        public float PreviousEok, OfferedEok, AskingEok;
        public string Outcome;
    }

    // Non-FA one-year renewals. No exact player ability or acceptance threshold is displayed.
    public sealed class SalaryNegotiationData
    {
        public readonly List<SalaryOfferRecord> Offers = new();
        private static float Clip(float x, float lo, float hi) => Math.Max(lo, Math.Min(hi, x));
        private static float Up(float x) => (float)(Math.Ceiling(x * 100d - 0.0001d) / 100d);
        public int Rejections(PlayerData p) => Offers.Count(o => o.Player == p && o.Season == p.RenewalPendingSeason && o.Outcome == "거절");

        public SalaryQuote Quote(PlayerData p, LeagueSimulation league, int negotiation)
        {
            float baseline = RosterManagement.AskingSalary(p);
            float adjustment = 1f;
            string evidence = "직전 시즌 1군 기록 없음 · 기존 연봉 및 등록일 기준";
            var season = league?.Seasons.FirstOrDefault(s => s.Year == p.RenewalPendingSeason - 1 && s.Complete);
            var record = season?.Record(p);
            if (record != null && p.IsPitcher && record.Pitching.Outs > 0)
            {
                var line = record.Pitching;
                var all = season.Players.Values.Select(x => x.Pitching).ToList();
                int outs = all.Sum(x => x.Outs);
                float average = outs > 0 ? 27f * all.Sum(x => x.ER) / outs : 4.5f;
                float reliability = Clip(line.Outs / 300f, 0f, 1f);
                float quality = Clip((average - line.ERA) / Math.Max(1f, average), -0.7f, 0.7f);
                float workload = Clip(line.Outs / 360f, 0f, 1f);
                adjustment += reliability * quality * 0.35f + workload * 0.10f;
                evidence = season.Year + "년 1군 " + record.PitchingGames + "G / " + line.IP + "IP / ERA " + line.ERA.ToString("0.00");
            }
            else if (record != null && !p.IsPitcher && record.Batting.PA > 0)
            {
                var line = record.Batting;
                int wrc = season.ApproxWrcPlus(line);
                float reliability = Clip(line.PA / 350f, 0f, 1f);
                adjustment += reliability * Clip((wrc - 100f) / 100f, -0.7f, 0.7f) * 0.35f + Clip(line.PA / 500f, 0f, 1f) * 0.10f;
                evidence = season.Year + "년 1군 " + line.PA + "PA / OPS " + line.OPS.ToString("0.000") + " / wRC+ " + wrc;
            }
            // Foreign-player renewal remains on the existing simplified salary model.
            if (p.IsForeignPlayer) adjustment = 1f;
            else adjustment *= PlayerAgent.RenewalPremium(p);
            float asking = Up(Clip(Math.Max(p.SalaryEok * 0.75f, baseline * adjustment), RosterManagement.MinimumSalaryEok, 1000f));
            if (p.IsForeignPlayer && p.IsAsianQuota) asking = Math.Min(asking, ForeignPlayerMarket.AsianRenewalMaxEok(p));
            int rejects = Rejections(p);
            float discount = 0.05f + Math.Max(0, Math.Min(100, negotiation) - 50) * 0.001f;
            if (!p.IsForeignPlayer) discount = Clip(discount + PlayerAgent.RenewalDiscount(p), 0.015f, 0.15f);
            float floor = Up(Math.Max(RosterManagement.MinimumSalaryEok, Math.Max(p.SalaryEok * 0.75f, asking * (1f - discount + Math.Min(3, rejects) * 0.015f))));
            floor = Math.Min(asking, floor);
            if (rejects >= 3) floor = asking;
            return new SalaryQuote { AskingEok = asking, MinimumEok = floor, CounterEok = Math.Min(asking, Up(Math.Max(floor, asking * 0.98f))), Rejections = rejects, Evidence = evidence };
        }

        public void Record(PlayerData p, DateTime date, float offer, SalaryQuote quote, string outcome)
        {
            // Repeating the same rejected offer on the same date cannot repeatedly damage morale.
            if (outcome == "거절" && Offers.Any(o => o.Player == p && o.Season == p.RenewalPendingSeason &&
                o.Date == date && o.Outcome == outcome && Math.Abs(o.OfferedEok - offer) < 0.0001f)) return;
            Offers.Add(new SalaryOfferRecord { Player = p, Date = date, Season = p.RenewalPendingSeason,
                PreviousEok = p.SalaryEok, OfferedEok = offer, AskingEok = quote.AskingEok, Outcome = outcome });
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
