using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    [Serializable]
    public sealed class SupplyEntry
    {
        public PlayerData Player;
        public int ClassYear;
        public DateTime Entered, Exited;
        public string Source, Outcome;
    }

    // The draft and tryout markets share the same player objects, not regenerated copies.
    [Serializable]
    public sealed class PlayerSupply
    {
        public const string Undrafted = "실제 드래프트 미지명";
        public const string Unsigned = "신인 미계약";
        public const int AnnualUndraftedLimit = 24, ActiveLimit = 48;
        public readonly List<SupplyEntry> History = new();
        public int LastAgedSeason;
        public static bool IsSupply(string source) => source == Undrafted || source == Unsigned;
        public int ActiveCount(TryoutMarket market) => market.Candidates.Count(c => IsSupply(c.Source));

        private bool Add(TryoutMarket market, DraftProspect prospect, int year, DateTime date, string source)
        {
            var p = prospect?.Player;
            if (p == null || p.Retired || p.IsForeignPlayer || p.DraftOverall > 0 ||
                History.Any(x => x.Player == p) || market.Candidates.Any(x => x.Player == p) ||
                ActiveCount(market) >= ActiveLimit) return false;
            // No contract or service credit until a club actually signs the player.
            p.ContractYears = 0; p.SalaryEok = 0f; p.DraftEntrySeason = 0;
            market.Candidates.Add(new TryoutCandidate
            {
                Player = p, Source = source, AskingSalaryEok = LeagueEconomy.MinimumDomesticSalary(year),
                ObservationLevel = prospect.ObservationLevel, ScoutSeed = prospect.ScoutSeed
            });
            History.Add(new SupplyEntry { Player = p, ClassYear = year, Entered = date, Source = source, Outcome = "미계약" });
            return true;
        }

        public int ImportUndrafted(TryoutMarket market, IEnumerable<DraftProspect> prospects, int year, DateTime date)
        {
            if (date.Year < year) return 0;
            int remaining = AnnualUndraftedLimit - History.Count(x => x.ClassYear == year && x.Source == Undrafted);
            int count = 0;
            foreach (var prospect in prospects.OrderBy(p => p.PublicRank))
            {
                if (count >= remaining || ActiveCount(market) >= ActiveLimit) break;
                if (Add(market, prospect, year, date, Undrafted)) count++;
            }
            return count;
        }

        public int ImportUnsigned(TryoutMarket market, IEnumerable<DraftPick> picks, DateTime date)
        {
            int count = 0;
            foreach (var pick in picks.Where(p => p.ClassYear == date.Year &&
                (p.Status == DraftPickStatus.Expired || p.Status == DraftPickStatus.Declined)).OrderBy(p => p.Overall))
            {
                if (ActiveCount(market) >= ActiveLimit) break;
                if (Add(market, pick.Prospect, pick.ClassYear, date, Unsigned)) count++;
            }
            return count;
        }

        // Record the actual signing date even if the player is released again before the next turn.
        public void MarkSigned(PlayerData player, DateTime date)
        {
            var entry = History.LastOrDefault(x => x.Player == player && x.Exited == default);
            if (entry == null) return;
            entry.Exited = date.Date;
            entry.Outcome = "구단 계약";
        }

        public int Advance(TryoutMarket market, DateTime date)
        {
            bool age = date.Month == 12 && date.Year > LastAgedSeason;
            if (age) LastAgedSeason = date.Year;
            int exits = 0;
            foreach (var entry in History.Where(x => x.Exited == default))
            {
                var candidate = market.Candidates.FirstOrDefault(c => c.Player == entry.Player && IsSupply(c.Source));
                if (candidate == null)
                {
                    entry.Exited = date; entry.Outcome = entry.Player.ContractYears > 0 ? "구단 계약" : "시장 이탈";
                    continue;
                }
                if (age) entry.Player.Age++;
                if (entry.Player.Retired || (age && date.Year - entry.Entered.Year >= 2))
                {
                    market.Remove(candidate); entry.Exited = date; entry.Outcome = "미계약 활동 종료"; exits++;
                }
            }
            return exits;
        }

        public static string GenerationStatus(RosterData roster)
        {
            var players = RosterManagement.Players(roster).Where(p => !p.Retired && !p.IsForeignPlayer).ToList();
            if (players.Count == 0) return "선수 부족";
            float young = (float)players.Count(p => p.Age <= 24) / players.Count;
            float veteran = (float)players.Count(p => p.Age >= 33) / players.Count;
            if (veteran >= .30f && young < .25f) return "세대교체 필요";
            if (young >= .35f) return "유망주 중심";
            return "균형";
        }
    }
}

