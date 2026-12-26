using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Learning uses real recorded performance and existing event/history storage.
    // No match RNG calls, extra match simulations, or save format changes.
    public static class SkillLearningEvents
    {
        public const string EventKind = "특수능력 습득";
        public const string MentorKind = "멘토링 특수능력 습득";
        public static bool IsLearning(string kind) => kind == EventKind || kind == MentorKind;

        private sealed class Candidate
        {
            public PlayerSpecialSkill Skill;
            public string Evidence;
        }

        public static string RecentHistory(GameSession s, PlayerData p)
        {
            var events = s.Clubhouse.History.Where(e => e.Player == p && IsLearning(e.Kind))
                .OrderByDescending(e => e.Date).Take(5).ToList();
            return events.Count == 0 ? "" : "\n\n[특수능력 습득 이력]\n" +
                string.Join("\n", events.Select(e => e.Date.ToString("yyyy.MM.dd") + " · " + e.Detail));
        }

        private static bool Active(PlayerData p, DateTime date) => p != null && !p.Retired &&
            p.ContractYears > 0 && p.DraftEntrySeason <= date.Year &&
            !MilitaryRules.IsServing(p, date) && !MilitaryRules.IsServing(p) && !PlayerLifeEvents.IsSuspended(p,date);

        // One performance/career discovery per player per month. Saved history is also
        // the idempotency ledger: reprocessing the same boundary cannot award a second skill.
        public static bool TryAward(GameSession s, PlayerData p, int clubId, DateTime date,
            PlayerSpecialSkill skill, SpecialSkillGrade grade, string evidence)
        {
            if (s == null || !Active(p,date) || date.Day != 1 || clubId < 0 || clubId >= s.League.Clubs.Count ||
                !RosterManagement.Players(s.League.Clubs[clubId].Roster).Contains(p) || string.IsNullOrWhiteSpace(evidence) ||
                s.Clubhouse.History.Any(e => e.Player == p && e.Date == date.Date && e.Kind == EventKind)) return false;
            if (!PlayerSkillRules.TryLearn(p,skill,grade)) return false;
            s.Clubhouse.History.Add(new ClubhouseEvent { Date = date.Date, ClubId = clubId, Player = p, Kind = EventKind,
                Detail = PlayerSkillRules.Name(skill) + " [" + grade + "] · " + evidence + " · 보유 " +
                    PlayerSkillRules.Count(p) + "/" + PlayerSkillRules.MaxSkills });
            return true;
        }

        private static List<BallGame> Games(LeagueSeason season, DateTime from, DateTime to, bool postseason)
        {
            if (season == null) return new List<BallGame>();
            IEnumerable<BallGame> games = postseason ?
                (season.Postseason == null ? Enumerable.Empty<BallGame>() : season.Postseason.Series.SelectMany(x => x.Games)) : season.Schedule;
            return games.Where(g => g.Played && !g.Forfeit && g.Date >= from && g.Date < to &&
                (postseason ? g.PostseasonStage >= 0 : g.PostseasonStage == -1)).ToList();
        }

        private static Dictionary<PlayerData,int> PinchHits(List<BallGame> games)
        {
            return games.SelectMany(g => g.AwayBatters.Concat(g.HomeBatters))
                // Only a one-PA pinch hitter can be identified unambiguously in the aggregate box score.
                .Where(b => b.Player != null && b.EntryRole == "대타" && b.PA == 1 && b.H > 0)
                .GroupBy(b => b.Player).ToDictionary(g => g.Key,g => g.Sum(b => b.H));
        }

        private static void Add(List<Candidate> list, PlayerData p, PlayerSpecialSkill skill, bool qualifies, string evidence)
        {
            if (qualifies && PlayerSkillRules.CanLearn(p,skill) && !list.Any(x => x.Skill == skill))
                list.Add(new Candidate { Skill = skill, Evidence = evidence });
        }

        private static List<Candidate> Monthly(PlayerData p, SeasonPlayerRecord r, int pinchHits, bool farm, DateTime month)
        {
            var result = new List<Candidate>();
            if (r == null) return result;
            string period = month.Month + "월 " + (farm ? "퓨처스 " : "1군 ");
            var b = r.Batting; var a = r.Pitching;
            if (!p.IsPitcher)
            {
                Add(result,p,PlayerSpecialSkill.Slugger,b.HR >= (farm ? 5 : 7),period + b.HR + "홈런");
                Add(result,p,PlayerSpecialSkill.WalkMachine,b.PA >= 40 && b.BB >= (farm ? 10 : 14),period + b.BB + "볼넷");
                Add(result,p,PlayerSpecialSkill.ContactHitter,b.AB >= (farm ? 40 : 55) && (float)b.K/b.AB <= .11f,period + b.AB + "타수 " + b.K + "삼진");
                Add(result,p,PlayerSpecialSkill.SprayHitter,b.AB >= (farm ? 40 : 60) && b.AVG >= .32f,period + "타율 " + b.AVG.ToString("0.000"));
                Add(result,p,PlayerSpecialSkill.ChanceMaker,b.RBI >= (farm ? 13 : 20),period + b.RBI + "타점 · 타점 생산 경험");
                Add(result,p,PlayerSpecialSkill.BaseStealer,b.SB >= (farm ? 4 : 6) && b.SB >= 3*b.CS,period + b.SB + "도루 / " + b.CS + "실패");
                Add(result,p,PlayerSpecialSkill.PinchHitSpecialist,pinchHits >= 3,period + "1타석 대타 안타 " + pinchHits + "개");
                var defense = b.Defense;
                Add(result,p,PlayerSpecialSkill.IronWall,defense != null && defense.Chances >= 25 && defense.RangeRuns >= 1.5f,
                    period + "수비 범위 기여 " + (defense?.RangeRuns ?? 0f).ToString("+0.0;-0.0;0.0") + "점");
                Add(result,p,PlayerSpecialSkill.LaserThrow,defense != null && defense.SecondaryChances >= 5 && defense.SecondaryRuns >= 1f,
                    period + "추가 진루 억제·병살 등 수비 기여 " + (defense?.SecondaryRuns ?? 0f).ToString("+0.0;-0.0;0.0") + "점");
                Add(result,p,PlayerSpecialSkill.Utility,r.PositionOuts.Count(x => x.Value >= 18) >= 2,
                    period + "두 개 이상 수비 위치에서 각각 6이닝 이상 출전");
            }
            else
            {
                Add(result,p,PlayerSpecialSkill.InningsEater,a.Starts >= 3 && a.Outs >= 18*a.Starts && a.Outs >= 72,
                    period + a.Starts + "선발 / " + a.IP + "이닝");
                Add(result,p,PlayerSpecialSkill.StrikeoutMachine,a.Outs >= (farm ? 36 : 45) && a.K >= 18 && a.K >= .36f*a.Outs,
                    period + a.IP + "이닝 " + a.K + "탈삼진");
                Add(result,p,PlayerSpecialSkill.CommandMaster,a.Outs >= (farm ? 45 : 54) && a.BB <= a.Outs*.055f,
                    period + a.IP + "이닝 " + a.BB + "볼넷");
                Add(result,p,PlayerSpecialSkill.CrisisManager,a.Outs >= (farm ? 36 : 45) && a.ERA <= 2.5f,
                    period + "ERA " + a.ERA.ToString("0.00") + " · 실점 억제 경험");
                Add(result,p,PlayerSpecialSkill.Closer,a.Saves >= (farm ? 3 : 5),period + a.Saves + "세이브");
                Add(result,p,PlayerSpecialSkill.BullpenHeart,a.Holds >= (farm ? 3 : 4),period + a.Holds + "홀드");
            }
            return result;
        }

        private static List<Candidate> Career(GameSession s, LeagueClub club, PlayerData p, LeagueSeason season, SeasonPlayerRecord playoff, DateTime date)
        {
            var result = new List<Candidate>();
            if (playoff != null)
            {
                var b = playoff.Batting; var a = playoff.Pitching;
                bool good = p.IsPitcher ? a.Outs >= 15 && a.ERA <= 2.7f : b.PA >= 12 && b.OPS >= .90f;
                Add(result,p,PlayerSpecialSkill.BigGamePlayer,good,date.AddMonths(-1).Month + "월 포스트시즌 " +
                    (p.IsPitcher ? a.IP + "이닝 ERA " + a.ERA.ToString("0.00") : b.PA + "타석 OPS " + b.OPS.ToString("0.000")));
            }
            // The regular season is complete and the November awards have been published.
            // Long-term achievements are considered only once a season, not every month.
            if (date.Month != 12 || season == null || !season.Complete || season.Awards == null) return result;
            var annual = season.Record(p);
            bool mvp = season.Awards.Mvp?.Player == p;
            Add(result,p,PlayerSpecialSkill.Superstar,mvp,season.Year + "년 정규시즌 MVP");
            Add(result,p,PlayerSpecialSkill.BoxOfficeStar,PlayerPopularity.Score(p) >= 75f && annual != null && (p.IsPitcher ? annual.PitchingGames >= 20 : annual.BattingGames >= 80),
                season.Year + "년 인기도 " + PlayerPopularity.Score(p).ToString("0.0") + " · 팬들의 관심");
            Add(result,p,PlayerSpecialSkill.FranchiseStar,TeamCulture.FranchiseLevel(p,date) > 0,
                season.Year + "년 구단 장기 소속 " + TeamCulture.Tenure(p,date).ToString("0.0") + "년");
            var culture = club.Roster.Culture;
            Add(result,p,PlayerSpecialSkill.Mentor,TeamCulture.MentorEligible(p,date) && culture != null &&
                culture.Mentors.Any(m => m.Mentor == p && m.Months >= 6),season.Year + "년 6개월 이상 후배 육성");
            bool heavy = annual != null && (p.IsPitcher ? annual.Pitching.Outs >= 360 || annual.PitchingGames >= 50 : annual.BattingGames >= 120);
            if (heavy)
            {
                var start = new DateTime(season.Year,3,25); var end = new DateTime(season.Year,10,1);
                bool noMissed = s.Injuries == null || s.Injuries.HealthyDays(p,start,end) == (end-start).Days;
                Add(result,p,PlayerSpecialSkill.IronMan,noMissed,season.Year + "년 정규시즌 장기 출전 · 부상 결장 없음");
            }
            return result;
        }

        public static void Advance(GameSession s, DateTime from, DateTime to)
        {
            if (s == null || to <= from) return;
            // Ignore historical months before the caller's actual turn. Advancing one game or
            // using quick progress crosses the same monthly boundaries.
            for (var boundary = new DateTime(from.Year,from.Month,1).AddMonths(1); boundary <= to; boundary = boundary.AddMonths(1))
            {
                var month = boundary.AddMonths(-1);
                var season = s.League.Seasons.FirstOrDefault(x => x.Year == month.Year);
                var futures = s.League.Futures.ForYear(month.Year);
                var majorGames = Games(season,month,boundary,false);
                var farmGames = Games(futures,month,boundary,false);
                var playoffs = Games(season,month,boundary,true);
                var major = ChampionshipAwards.Collect(majorGames);
                var farm = ChampionshipAwards.Collect(farmGames);
                var postseason = ChampionshipAwards.Collect(playoffs);
                var majorPinch = PinchHits(majorGames);
                var farmPinch = PinchHits(farmGames);
                var awarded = new HashSet<PlayerData>(s.Clubhouse.History.Where(e => e.Date == boundary && e.Kind == EventKind).Select(e => e.Player));
                foreach (var club in s.League.Clubs)
                foreach (var player in RosterManagement.Players(club.Roster).Distinct())
                {
                    if (!Active(player,boundary) || PlayerSkillRules.Count(player) >= PlayerSkillRules.MaxSkills || awarded.Contains(player)) continue;
                    major.TryGetValue(player,out var majorRecord);
                    farm.TryGetValue(player,out var farmRecord);
                    postseason.TryGetValue(player,out var playoff);
                    majorPinch.TryGetValue(player,out int majorPH);
                    farmPinch.TryGetValue(player,out int farmPH);
                    var candidates = Career(s,club,player,season,playoff,boundary);
                    int chance = 25;
                    if (candidates.Count == 0) { candidates = Monthly(player,majorRecord,majorPH,false,month); chance = 12; }
                    if (candidates.Count == 0) { candidates = Monthly(player,farmRecord,farmPH,true,month); chance = 8; }
                    if (candidates.Count == 0) continue;
                    // Separate stable RNG; no reroll through UI or a different advance mode.
                    int seed = GameRandom.StableHash((player.Name ?? "") + "|" + (player.Nationality ?? "") + "|" +
                        player.DraftEntrySeason + "|" + player.DraftOverall + "|" + player.Growth + "|" + player.Clutch + "|" +
                        boundary.Year + "|" + boundary.Month);
                    var rng = new GameRandom(seed);
                    if (rng.Next(100) >= chance) continue;
                    var chosen = candidates[rng.Next(candidates.Count)];
                    int roll = rng.Next(100);
                    var grade = roll < 70 ? SpecialSkillGrade.C : roll < 95 ? SpecialSkillGrade.B : SpecialSkillGrade.A;
                    if (TryAward(s,player,club.Id,boundary,chosen.Skill,grade,chosen.Evidence)) awarded.Add(player);
                }
            }
        }
    }
}
