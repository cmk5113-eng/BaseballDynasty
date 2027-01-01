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

        public const int IronmanYears = 50;
        public static int SeasonCount(GameSession s) => s?.IsIronman == true ? IronmanYears : Years;
        public static int LastYearFor(GameSession s) => StartYear + SeasonCount(s) - 1;
        public static DateTime EndDateFor(GameSession s) => new DateTime(LastYearFor(s) + 1, 1, 1);
        public static bool IsComplete(DateTime date) => date.Date >= EndDate;
        public static bool IsComplete(GameSession s) => s != null && s.Calendar.CurrentDate.Date >= EndDateFor(s);
        public static DateTime ClampTarget(DateTime target) => target.Date > EndDate ? EndDate : target.Date;
        public static DateTime ClampTarget(GameSession s,DateTime target) => target.Date > EndDateFor(s) ? EndDateFor(s) : target.Date;

        public sealed class Legacy
        {
            public int Seasons, Championships, RunnersUp, RegularFirsts, Wins, Losses, Ties, MvpAwards, JerseyHonors, HallOfFamers;
            public int WorldCupTitles;
            public long Attendance;
            public double NetIncomeEok;
            public string HitLeader, HomeRunLeader, WinLeader, SaveLeader;
        }

        public static Legacy Summarize(GameSession s)
        {
            var result = new Legacy();
            int lastYear=LastYearFor(s);
            var endDate=EndDateFor(s);
            result.WorldCupTitles=s.WorldCup.History.Count(e=>e.Year>=StartYear&&e.Year<=lastYear&&e.Champion=="KR"&&e.Entry("KR").DomesticClubId==0);
            var players = new Dictionary<PlayerData, CareerTotals>();
            foreach (var season in s.League.Seasons.Where(x => x.Year >= StartYear && x.Year <= lastYear))
            {
                if (season.Complete) result.Seasons++;
                if (season.Postseason?.Champion?.Id == 0) result.Championships++;
                if (season.Postseason?.RunnerUp?.Id == 0) result.RunnersUp++;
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
            foreach (var report in s.Finance.Reports.Where(x => x.Year >= StartYear && x.Year <= lastYear))
            {
                result.Attendance += report.Attendance;
                result.NetIncomeEok += report.NetIncomeEok;
            }
            result.JerseyHonors = s.Career.JerseyHonors.Count(x => x.ClubId == 0 && x.Date <= endDate);
            result.HallOfFamers = s.Career.HallOfFame.Count(x => x.Date <= endDate && players.ContainsKey(x.Player));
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
