using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // The calendar is already persisted. A completed dynasty needs no new save fields.
    public static class DynastyEnding
    {
        public const int StartYear = 2027;
        public const int Years = 100;
        public const int LastYear = StartYear + Years - 1;
        public static readonly DateTime EndDate = new DateTime(StartYear + Years, 1, 1);

        public static bool IsComplete(DateTime date) => date.Date >= EndDate;
        public static bool IsComplete(GameSession s) => s != null && IsComplete(s.Calendar.CurrentDate);
        public static DateTime ClampTarget(DateTime target) => target.Date > EndDate ? EndDate : target.Date;

        public sealed class Legacy
        {
            public int Seasons, Championships, RegularFirsts, Wins, Losses, Ties, MvpAwards, JerseyHonors, HallOfFamers;
            public long Attendance;
            public double NetIncomeEok;
            public string HitLeader, HomeRunLeader, WinLeader, SaveLeader;
        }

        public static Legacy Summarize(GameSession s)
        {
            var result = new Legacy();
            var players = new Dictionary<PlayerData, CareerTotals>();
            foreach (var season in s.League.Seasons.Where(x => x.Year >= StartYear && x.Year <= LastYear))
            {
                if (season.Complete) result.Seasons++;
                if (season.Postseason?.Champion?.Id == 0) result.Championships++;
                if (season.Complete && season.Ranked().FirstOrDefault()?.Club.Id == 0) result.RegularFirsts++;
                var own = season.Standings.FirstOrDefault(x => x.Club.Id == 0);
                if (own != null) { result.Wins += own.Wins; result.Losses += own.Losses; result.Ties += own.Ties; }
                if (season.Awards?.Mvp?.LastClubId == 0) result.MvpAwards++;
                foreach (var record in season.Players.Values)
                {
                    if (record.Player == null || record.ClubSplits == null || !record.ClubSplits.TryGetValue(0, out var split)) continue;
                    if (!players.TryGetValue(record.Player, out var total))
                        players[record.Player] = total = new CareerTotals { Player = record.Player };
                    total.Batting.Add(split.Batting);
                    total.Pitching.Add(split.Pitching);
                }
            }
            foreach (var report in s.Finance.Reports.Where(x => x.Year >= StartYear && x.Year <= LastYear))
            {
                result.Attendance += report.Attendance;
                result.NetIncomeEok += report.NetIncomeEok;
            }
            result.JerseyHonors = s.Career.JerseyHonors.Count(x => x.ClubId == 0 && x.Date <= EndDate);
            result.HallOfFamers = s.Career.HallOfFame.Count(x => x.Date <= EndDate && players.ContainsKey(x.Player));
            string Leader(Func<CareerTotals, int> metric, string unit)
            {
                var best = players.Values.Where(x => metric(x) > 0).OrderByDescending(metric).ThenBy(x => x.Player.Name).FirstOrDefault();
                return best == null ? "기록 없음" : best.Player.Name + " · " + metric(best).ToString("N0") + unit;
            }
            result.HitLeader = Leader(x => x.Batting.H, "안타");
            result.HomeRunLeader = Leader(x => x.Batting.HR, "홈런");
            result.WinLeader = Leader(x => x.Pitching.W, "승");
            result.SaveLeader = Leader(x => x.Pitching.Saves, "세이브");
            return result;
        }
    }
}
