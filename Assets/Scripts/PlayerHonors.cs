using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Honors are reproducible from the recorded box scores, including old saves.
    // These transient views require no extra match RNG, persistent fields or save migration.
    public sealed class PlayerHonor
    {
        public PlayerData Player;
        public int ClubId;
        public DateTime Date;
        public string Category, Position, Record, Interview;
        public float Score;
    }

    public static class PlayerHonors
    {
        public static DateTime AllStarDate(int year) => new DateTime(year, 7, 15);
        public static DateTime MonthlyDate(int year, int month) => new DateTime(year, month, 1).AddMonths(1);

        private static string BattingRecord(BattingLine b, bool singleGame) => singleGame
            ? b.AB + "타수 " + b.H + "안타 / " + b.HR + "홈런 " + b.RBI + "타점 / " + b.R + "득점"
            : b.PA + "타석 / AVG " + b.AVG.ToString("0.000") + " / OPS " + b.OPS.ToString("0.000") + " / " + b.HR + "홈런 " + b.RBI + "타점";
        private static string PitchingRecord(PitchingLine p, bool singleGame) => singleGame
            ? p.IP + "이닝 / " + p.R + "실점 (" + p.ER + "자책) / " + p.K + "탈삼진" +
                (p.W > 0 ? " / 승리" : p.Saves > 0 ? " / 세이브" : p.Holds > 0 ? " / 홀드" : "")
            : p.IP + "이닝 / ERA " + p.ERA.ToString("0.00") + " / " + p.K + "탈삼진 / " + p.W + "승 " + p.Saves + "SV " + p.Holds + "HLD";

        private static bool IsPitcher(SeasonPlayerRecord r) => r.PitchingGames > 0 && r.Batting.PA == 0;
        private static string Interview(SeasonPlayerRecord r, DateTime date, string category, string record, bool tie)
        {
            bool pitcher = IsPitcher(r);
            int variant = (int)((uint)GameRandom.StableHash(r.Player.Name + "|" + category + "|" + date.Ticks) % 3u);
            string question = category == "수훈선수" ? "오늘 경기에서 좋은 활약을 펼친 소감은?" :
                category == "월간 MVP" ? "이달의 MVP로 선정된 소감은?" : "올스타에 선정된 소감은?";
            string opening = category == "수훈선수"
                ? (tie ? "승리를 가져오지 못해 아쉽지만 끝까지 최선을 다했습니다." : "팀이 이기는 데 보탬이 되어 기쁩니다.")
                : category == "월간 MVP" ? "한 달 동안 꾸준히 준비한 결과를 인정받아 기쁩니다."
                : "올스타라는 기회를 얻게 되어 정말 영광입니다.";
            string approach;
            if (pitcher)
                approach = r.Pitching.R == 0 ? "볼 하나하나에 집중했고 실점하지 않으려 노력했습니다." :
                    r.Pitching.Saves > 0 ? "팀의 리드를 지키기 위해 눈앞의 타자에 집중했습니다." :
                    r.Pitching.K > 0 ? "포수와 호흡을 맞추고 제 공을 믿으려 했습니다." : "매 타자와 침착하게 승부하려고 했습니다.";
            else
                approach = r.Batting.HR > 0 ? "공을 끝까지 보고 자신 있는 스윙을 하려고 했습니다." :
                    r.Batting.RBI > 0 ? "주자가 있는 상황에서 팀에 도움이 되는 타격을 생각했습니다." :
                    "타석마다 집중하고 좋은 공을 기다리는 데 신경 썼습니다.";
            string[] endings = { "동료들과 코칭스태프에게 감사드립니다. 다음 경기에도 최선을 다하겠습니다.",
                "응원해 주신 팬들에게 좋은 모습으로 보답하겠습니다.",
                "오늘에 만족하지 않고 더 꾸준한 선수가 되도록 준비하겠습니다." };
            return "Q. " + question + "\nA. " + opening + "\n\nQ. 어떤 부분에 집중했나요?\nA. " + approach +
                "\n\nQ. 앞으로의 각오는?\nA. " + endings[variant] + "\n\n[선정 기록] " + record;
        }

        private static PlayerHonor Entry(SeasonPlayerRecord r, DateTime date, string category, string position, float score, bool tie = false)
        {
            string record = IsPitcher(r) ? PitchingRecord(r.Pitching, category == "수훈선수") : BattingRecord(r.Batting, category == "수훈선수");
            return new PlayerHonor { Player = r.Player, ClubId = r.LastClubId, Date = date, Category = category, Position = position,
                Record = record, Score = score, Interview = Interview(r, date, category, record, tie) };
        }

        // Approximate run contribution on a common scale; only the winning club is eligible,
        // except in ties. No fictitious winners for forfeits or unplayed games.
        private static float GameValue(SeasonPlayerRecord r)
        {
            var b = r.Batting; var p = r.Pitching;
            float batting = (b.WeightedOnBase - .30f) * b.PA / 1.2f + .24f * b.RBI + .20f * b.R + .18f * b.SB - .30f * b.CS;
            float pitching = 4.2f * p.Outs / 27f - p.ER - .35f * (p.R - p.ER) + .025f * p.K + .35f * p.W + .60f * p.Saves + .25f * p.Holds;
            return batting + pitching;
        }
        public static PlayerHonor Match(BallGame game)
        {
            return game == null || !game.Played ? null : MatchResolved(game);
        }

        internal static PlayerHonor MatchResolved(BallGame game)
        {
            if (game == null || game.Forfeit) return null;
            int winningId = game.AwayRuns == game.HomeRuns ? -1 : game.AwayRuns > game.HomeRuns ? game.Away.Id : game.Home.Id;
            var best = ChampionshipAwards.Collect(new[] { game }).Values
                .Where(r => r.Player != null && (r.Batting.PA > 0 || r.Batting.R > 0 || r.Batting.SB > 0 || r.Pitching.Outs > 0 || r.Pitching.Pitches > 0)
                    && (winningId < 0 || r.LastClubId == winningId))
                .OrderByDescending(GameValue).ThenByDescending(r => r.Batting.PA + r.Pitching.Outs)
                .ThenBy(r => r.Player.Name, StringComparer.Ordinal).ThenBy(r => r.LastClubId).FirstOrDefault();
            return best == null ? null : Entry(best, game.Date, "수훈선수", IsPitcher(best) ? "투수" : MainPosition(best), GameValue(best), winningId < 0);
        }

        private static string MainPosition(SeasonPlayerRecord r)
        {
            // DH appearances are measured in PA; compare approximate game volume with fielding outs.
            return r.PositionOuts.Select(x => (Pos: x.Key, Weight: x.Value)).Concat(new[] { (Pos: "DH", Weight: r.DhPA * 6) })
                .Where(x => x.Weight > 0).OrderByDescending(x => x.Weight).ThenBy(x => x.Pos, StringComparer.Ordinal).Select(x => x.Pos).FirstOrDefault() ?? "타자";
        }
        private static (float Woba, float Era) Average(IEnumerable<SeasonPlayerRecord> records)
        {
            int pa = records.Sum(x => x.Batting.PA), outs = records.Sum(x => x.Pitching.Outs);
            return (pa == 0 ? .32f : records.Sum(x => x.Batting.WeightedOnBase * x.Batting.PA) / pa,
                outs == 0 ? 4.3f : 27f * records.Sum(x => x.Pitching.ER) / outs);
        }
        private static List<SeasonPlayerRecord> Records(IEnumerable<BallGame> games) =>
            ChampionshipAwards.Collect(games.Where(g => g.Played && !g.Forfeit).OrderBy(g => g.Date)).Values.ToList();

        public static PlayerHonor Monthly(LeagueSeason season, int month, DateTime asOf)
        {
            if (season == null || season.IsFutures || month < 1 || month > 12 || asOf.Date < MonthlyDate(season.Year, month)) return null;
            var games = season.Schedule.Where(g => g.Date.Month == month).ToList();
            if (games.Count == 0 || games.Any(g => !g.Played)) return null;
            var records = Records(games);
            var average = Average(records);
            int days = games.Select(g => g.Date.Date).Distinct().Count();
            int pa = Math.Max(6, Math.Min(40, days * 2)), outs = Math.Max(6, Math.Min(36, days * 2));
            var eligible = records.Where(r => r.Batting.PA >= pa || r.Pitching.Outs >= outs);
            var best = ChampionshipAwards.BestPlayer(eligible, average.Woba, average.Era);
            return best == null ? null : Entry(best, MonthlyDate(season.Year, month), "월간 MVP", IsPitcher(best) ? "투수" : MainPosition(best),
                ChampionshipAwards.Value(best, average.Woba, average.Era));
        }

        public static List<PlayerHonor> AllStars(LeagueSeason season, DateTime asOf)
        {
            var result = new List<PlayerHonor>();
            if (season == null || season.IsFutures || asOf.Date < AllStarDate(season.Year)) return result;
            var cutoff = AllStarDate(season.Year);
            var games = season.Schedule.Where(g => g.Date < cutoff).ToList();
            if (games.Count == 0 || games.Any(g => !g.Played)) return result;
            var records = Records(games);
            var average = Average(records);
            float Value(SeasonPlayerRecord r) => ChampionshipAwards.Value(r, average.Woba, average.Era);
            var ordered = records.OrderByDescending(Value).ThenByDescending(r => r.Batting.PA + r.Pitching.Outs)
                .ThenBy(r => r.Player.Name, StringComparer.Ordinal).ThenBy(r => r.LastClubId).ToList();
            var picked = new HashSet<PlayerData>();
            void Take(string position, int count, Func<SeasonPlayerRecord, bool> qualifies)
            {
                foreach (var r in ordered.Where(qualifies))
                {
                    if (picked.Contains(r.Player) || PlayerLifeEvents.IsSuspended(r.Player,cutoff)) continue;
                    picked.Add(r.Player);
                    result.Add(Entry(r, cutoff, "올스타", position, Value(r)));
                    if (--count == 0) break;
                }
            }
            int days = games.Select(g => g.Date.Date).Distinct().Count();
            int pa = Math.Max(12, Math.Min(80, days * 2)), outs = Math.Max(12, Math.Min(60, days));
            // Two per defensive position/DH, four starters, four relievers and two closers.
            // Select from actual first-half positions and pitching roles; do not use current roster/ability.
            foreach (var pos in new[] { "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF", "DH" })
                Take(pos, 2, r => r.Batting.PA >= pa && MainPosition(r) == pos);
            Take("CP", 2, r => r.Pitching.Outs >= outs && r.Pitching.Saves > 0);
            Take("SP", 4, r => r.Pitching.Outs >= outs && r.Pitching.Starts > 0);
            Take("RP", 4, r => r.Pitching.Outs >= outs && r.PitchingGames > r.Pitching.Starts);
            return result;
        }
    }
}
