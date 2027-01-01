using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Runtime diagnostics only; never added to GameSession or its save layout.
    public sealed class ProgressTiming
    {
        public long PreparationMs, LeagueMs, ManagementMs, NewsMs;
        // Subsets, not additional phases: do not double-count these in the total.
        public long NewsPreSyncMs, NewsAdvanceMs;
        public long OtherPostMs => Math.Max(0, NewsMs - NewsAdvanceMs);
        public void Add(ProgressTiming other)
        {
            if (other == null) return;
            PreparationMs += other.PreparationMs; LeagueMs += other.LeagueMs;
            ManagementMs += other.ManagementMs; NewsMs += other.NewsMs;
            NewsPreSyncMs += other.NewsPreSyncMs; NewsAdvanceMs += other.NewsAdvanceMs;
        }
        public string Describe(long saveMs) =>
            "처리 시간 (초) · 준비 " + (PreparationMs / 1000d).ToString("0.00") +
            " / 경기·의료 " + (LeagueMs / 1000d).ToString("0.00") +
            " / 운영 " + (ManagementMs / 1000d).ToString("0.00") +
            " / 뉴스·후처리 " + (NewsMs / 1000d).ToString("0.00") +
            " / 저장 " + (saveMs / 1000d).ToString("0.00");
    }

    // A turn result is transient: no new persistent fields or save-format changes.
    public sealed class SeasonTurnResult
    {
        public DateTime PreviousDate;
        public SeasonMilestone Milestone;
        public LeagueAdvanceReport LeagueReport;
        public List<FacilityProject> CompletedFacilities;
        public int SettledMonths;
        public string ClubhouseSummary;
        public string RosterSummary;
        public string FaSummary;
        public string DraftSummary;
        public string CareerSummary;
        public string RivalSummary;
        public string NewsSummary;
        public string BoardSummary;
        public string DelegationSummary;
        public string InternationalSummary;
        public ProgressTiming Timing;
    }

    public static class SeasonTurnRunner
    {
        // The same progression path is used by the game UI and diagnostics.
        // Draft choices and saving remain the caller's responsibility.
        public static SeasonTurnResult Advance(GameSession s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            return Advance(s, s.Calendar.GetNextTurn().Date);
        }

        // Both new progression modes use these boundaries. During postseason the
        // next bracket game is considered even if it is not ours: its result may
        // determine our next opponent and date.
        public static DateTime NextGameTurnDate(GameSession s)
        {
            var date = s.Calendar.CurrentDate;
            if (DynastyEnding.IsComplete(s)) return date;
            var limit = DynastyEnding.ClampTarget(s,s.Calendar.GetNextTurn().Date);
            var overseas=s.Overseas.NextBoundary(date);if(overseas.HasValue&&overseas.Value<limit)limit=overseas.Value;
            var season = s.League.Current;
            var next = season.OwnGames.Where(g => !g.Played && g.Date >= date).Select(g => (DateTime?)g.Date).Min();
            var playoff = season.Postseason?.NextGameDate;
            if (playoff.HasValue && (!next.HasValue || playoff.Value < next.Value)) next = playoff;
            if (!next.HasValue) return limit;
            var after = (next.Value < date ? date : next.Value).AddDays(1);
            return after < limit ? after : limit;
        }

        // Stop at the same game/event boundary as normal progress, or earlier
        // if the user has selected an intervening date on the calendar.
        public static DateTime NextQuickStep(GameSession s, DateTime target)
        {
            var next = NextGameTurnDate(s);
            return target.Date < next ? target.Date : next;
        }

        public static SeasonTurnResult Advance(GameSession s, DateTime target)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (DynastyEnding.IsComplete(s)) throw new InvalidOperationException(DynastyEnding.SeasonCount(s)+"년의 구단 운영이 종료되었습니다.");
            target = DynastyEnding.ClampTarget(s,target);
            if (s.Draft.InProgress) throw new InvalidOperationException("진행 중인 드래프트를 먼저 종료해야 합니다.");
            var previousDate = s.Calendar.CurrentDate;
            if(target.Date<=previousDate)throw new ArgumentOutOfRangeException(nameof(target));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var timing = new ProgressTiming();
            CareerPayHistory.CaptureSession(s, previousDate);
            s.Overseas.Prepare(s,previousDate);
            var scheduled = s.Calendar.GetNextTurn();
            var overseasBoundary=s.Overseas.NextBoundary(previousDate);
            if(overseasBoundary.HasValue&&target>overseasBoundary.Value)target=overseasBoundary.Value;
            var planned = s.Calendar.GetTurnThrough(target);
            bool managementBoundary = planned.Date == scheduled.Date;
            string militarySummary = MilitaryRules.Advance(s, previousDate, true);
            string compensationSummary = s.FreeAgents.ResolveDue(planned.Date);
            if (!string.IsNullOrEmpty(militarySummary) || !string.IsNullOrEmpty(compensationSummary)) s.RosterManagement.ReviewAll(previousDate);
            if (previousDate.Month >= 3 && previousDate.Month <= 10)
                s.Rivals.EnsureMinimumRosters(s, previousDate);
            long beforeNewsSync = clock.ElapsedMilliseconds;
            s.Newsroom.Synchronize(s, previousDate);
            timing.NewsPreSyncMs = clock.ElapsedMilliseconds - beforeNewsSync;
            s.Board.Ensure(s, previousDate);
            s.Clubhouse.CaptureRosters(s, previousDate);
            var milestone = s.Calendar.AdvanceThrough(planned.Date);
            bool finalTurn = DynastyEnding.IsComplete(s);
            timing.PreparationMs = clock.ElapsedMilliseconds;
            var leagueReport = s.League.Advance(previousDate, milestone.Date, !finalTurn);
            timing.LeagueMs = clock.ElapsedMilliseconds - timing.PreparationMs;
            var optionReminder = new DateTime(milestone.Date.Year,11,20);
            if(previousDate<optionReminder && milestone.Date>=optionReminder)
            {
                var pending=RosterManagement.Players(s.Roster).Where(p=>ContractRules.DecisionProblem(p,optionReminder)==null&&p.ContractDetails.ClubOptionDecision==0).ToList();
                if(pending.Count>0)s.Newsroom.Publish(optionReminder,NewsCategory.Club,"계약 연장 옵션 결정 필요",pending.Count+"명: "+string.Join(", ",pending.Take(6).Select(p=>p.Name))+" · 11월 30일까지 연봉 협상 > 연장 옵션에서 결정하세요.",0,true);
            }
            var completedFacilities = s.Facilities.AdvanceTo(milestone.Date);
            s.Business.Own.Capacity = s.Facilities.StadiumCapacityAt(milestone.Date);
            var venue = s.Facilities.VenueAt(milestone.Date);
            if (venue != null) s.HomeCity = venue.City;
            s.Staff.AdvanceContracts(previousDate, milestone.Date);
            int settledMonths = s.Finance.SettleBetween(previousDate, milestone.Date, s.Roster, s.Staff);
            s.Rivals.SettleBetween(s, previousDate, milestone.Date);
            // Keep the existing periodic clubhouse evaluation; a one-game sample
            // would otherwise clear the counters before role/playing-time concerns
            // could ever reach their five-game threshold.
            string clubhouseSummary = managementBoundary
                ? s.Clubhouse.Advance(s, s.Clubhouse.Cursor == default ? previousDate : s.Clubhouse.Cursor, milestone.Date)
                : "";
            string rosterSummary = s.RosterManagement.AdvanceBetween(previousDate, milestone.Date);
            TeamCulture.Advance(s, previousDate, milestone.Date);
            SkillLearningEvents.Advance(s, previousDate, milestone.Date);
            if (!finalTurn) PlayerLifeEvents.Advance(s, previousDate, milestone.Date);
            string internationalSummary = s.International.Advance(s,previousDate,milestone.Date);
            internationalSummary += s.WorldCup.Advance(s, previousDate, milestone.Date);
            militarySummary += MilitaryRules.Advance(s, milestone.Date, false);
            string faSummary = s.FreeAgents.Advance(milestone.Date, s.ClubName, s.Career, s.League, s.Rivals, s.Tryouts) + compensationSummary;
            faSummary+=s.Overseas.Advance(s,previousDate,milestone.Date,!finalTurn);
            string draftSummary = finalTurn ? "" : s.Draft.Advance(milestone.Date, s.Tryouts, s);
            var completedSeason = s.League.LastCompleted;
            if (completedSeason != null && completedSeason.Year == s.Draft.ClassYear - 2)
                s.Draft.ApplyLeagueOrder(completedSeason.FinalSeasonOrder().AsEnumerable().Reverse().Select(t => t.Club.Rival));
            string careerSummary = s.Career.ProcessSeasonEnd(s, milestone.Date);
            if(finalTurn)
            {
                int finalInducted=s.Career.ReviewHallOfFame(s.League,milestone.Date,true);
                if(finalInducted>0)careerSummary+="\n"+DynastyEnding.SeasonCount(s)+"년 최종 명예의 전당 심사 · "+finalInducted+"명 추가 헌액";
            }
            string rivalSummary = finalTurn ? "" : s.Rivals.Advance(s, milestone.Date);
            s.RosterManagement.ReviewAll(milestone.Date);
            s.Clubhouse.CaptureRosters(s, milestone.Date);
            LegendSuccession.Advance(s,previousDate,milestone.Date);
            timing.ManagementMs = clock.ElapsedMilliseconds - timing.PreparationMs - timing.LeagueMs;
            long beforeNewsAdvance = clock.ElapsedMilliseconds;
            string newsSummary = s.Newsroom.Advance(s, previousDate, milestone.Date, leagueReport);
            timing.NewsAdvanceMs = clock.ElapsedMilliseconds - beforeNewsAdvance;
            string boardSummary = s.Board.Advance(s, previousDate, milestone.Date, !finalTurn);
            string delegationSummary = finalTurn ? "" : s.Delegation.Advance(s);
            CareerPayHistory.CaptureSession(s, milestone.Date);
            if (finalTurn)
            {
                var legacy = DynastyEnding.Summarize(s);
                s.Newsroom.Publish(milestone.Date, NewsCategory.Club, s.ClubName + ", "+DynastyEnding.SeasonCount(s)+"년의 역사 완성",
                    DynastyEnding.StartYear + "년부터 " + DynastyEnding.LastYearFor(s) + "년까지의 구단 운영이 마무리되었습니다. " +
                    "한국시리즈 우승 " + legacy.Championships + "회 · 정규시즌 " + legacy.Wins + "승 " + legacy.Losses + "패 " + legacy.Ties + "무. " +
                    "선수는 떠나도 역사는 남는다.", 0, true);
            }
            var result = new SeasonTurnResult
            {
                PreviousDate = previousDate,
                Milestone = milestone,
                LeagueReport = leagueReport,
                CompletedFacilities = completedFacilities,
                SettledMonths = settledMonths,
                ClubhouseSummary = clubhouseSummary,
                RosterSummary = rosterSummary,
                FaSummary = faSummary,
                DraftSummary = draftSummary,
                CareerSummary = careerSummary,
                RivalSummary = rivalSummary,
                NewsSummary = newsSummary,
                BoardSummary = boardSummary,
                DelegationSummary = delegationSummary,
                InternationalSummary = internationalSummary + militarySummary,
                Timing = timing
            };
            TutorialTrigger.AfterTurn(s, result);
            // Archive after the last news/management consumer has read the
            // completed games. Subsequent turns and autosaves see compact history.
            if (previousDate.Year != milestone.Date.Year) HistoricalGameArchive.ArchiveClosed(s);
            timing.NewsMs = clock.ElapsedMilliseconds - timing.PreparationMs - timing.LeagueMs - timing.ManagementMs;
            return result;
        }
    }
}


