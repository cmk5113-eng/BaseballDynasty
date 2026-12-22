using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum BoardPlan { Stability, Balanced, Ambitious }

    public sealed class BoardMandate
    {
        public int Year, OpeningFans, TargetRank, TargetFans;
        public DateTime Started;
        public BoardPlan Plan;
        public float OriginalBudgetEok, OpeningForecastEok, OperatingBudgetEok, TargetNetEok, SupportLimitEok, ReceivedEok;
        public bool PlanLocked, Closed, LegacyStart;
        public float RemainingSupportEok => Math.Max(0f, SupportLimitEok - ReceivedEok);
    }

    public sealed class BoardReview
    {
        public int Year, Quarter, Rank, Games, Fans, SettledMonths;
        public DateTime Date;
        public bool Final;
        public float NetEok, EvaluatedNetEok, ExpensesEok, BudgetReferenceEok, FanReference, Score, TrustBefore, TrustAfter;
        public string Detail;
    }

    public sealed class BoardContribution
    {
        public DateTime Date;
        public float AmountEok, TrustBefore, TrustAfter, CashAfterEok;
    }

    // The user remains the owner. The parent company sets management expectations and controls discretionary capital contributions.
    public sealed class OwnerBoardData
    {
        public readonly List<BoardMandate> Mandates = new();
        public readonly List<BoardReview> Reviews = new();
        public readonly List<BoardContribution> Contributions = new();
        public float Trust = 60f;
        public DateTime LastAdvance, LastContribution;
        public BoardMandate Current => Mandates.LastOrDefault();
        private static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(max, v));
        public static string PlanLabel(BoardPlan plan) => plan switch
        {
            BoardPlan.Stability => "안정 경영",
            BoardPlan.Ambitious => "우승권 도전",
            _ => "균형 경영"
        };
        public static string TrustLabel(float value) => value >= 80 ? "전폭 신임" : value >= 65 ? "신뢰" : value >= 45 ? "관찰" : value >= 30 ? "경영 개선 요구" : "지원 제한";
        public static string Grade(float value) => value >= 90 ? "S" : value >= 78 ? "A" : value >= 64 ? "B" : value >= 50 ? "C" : "D";

        private static float SupportLimit(GameSession s, float trust)
        {
            float baseLimit = DifficultyRules.SupportBase(s.Difficulty);
            float factor = trust >= 80 ? 1.4f : trust >= 65 ? 1.15f : trust >= 45 ? 1f : trust >= 30 ? .65f : .35f;
            return (float)Math.Floor(baseLimit * factor / 5f) * 5f;
        }

        public void Ensure(GameSession s, DateTime date)
        {
            if (Current != null) return;
            StartYear(s, date, false);
            LastAdvance = date.Date;
        }

        public void InitializeLegacy(GameSession s, DateTime date)
        {
            if (Current != null) return;
            StartYear(s, date, true);
            LastAdvance = date.Date;
        }

        private void StartYear(GameSession s, DateTime date, bool legacy)
        {
            var m = new BoardMandate
            {
                Year = date.Year, Started = date.Date, OpeningFans = s.FanCount, LegacyStart = legacy,
                OriginalBudgetEok = DifficultyRules.AnnualBudget(s.Difficulty, date.Year),
                OpeningForecastEok = s.Finance.GetProjectedAnnualNet(s.Roster, s.Staff, date.Year),
                SupportLimitEok = SupportLimit(s, Trust)
            };
            // Migration preserves the old annual budget/limit for the current fiscal year.
            if (legacy)
            {
                m.OriginalBudgetEok = s.Finance.AnnualOperatingBudgetEok;
                m.SupportLimitEok = s.Finance.ParentCompanySupportLimitEok;
            }
            ConfigurePlan(s, m, BoardPlan.Balanced);
            ApplyMandate(s, m);
            m.PlanLocked = date.Month >= 3;
            Mandates.Add(m);
            s.Finance.ParentCompanySupportLimitEok = m.SupportLimitEok;
            s.Newsroom.Publish(date, NewsCategory.Club, date.Year + "년 모기업 경영 방침",
                (legacy ? "현재 저장의 재무와 팬 규모를 기준으로 평가를 시작합니다. 이전 분기는 평가하지 않습니다.\n" : "") +
                s.SeasonGoal + " · " + m.OperatingBudgetEok.ToString("0") + "억 평가 예산 / 추가 지원 한도 " + m.SupportLimitEok.ToString("0") + "억",
                0, true, true);
        }

        private static void ConfigurePlan(GameSession s, BoardMandate m, BoardPlan plan)
        {
            m.Plan = plan;
            int difficulty = DifficultyRules.Level(s.Difficulty);
            int rank = plan == BoardPlan.Stability ? 8 : plan == BoardPlan.Ambitious ? 3 : 6;
            m.TargetRank = Math.Max(1, rank - difficulty);
            float budgetFactor = plan == BoardPlan.Stability ? .91f : plan == BoardPlan.Ambitious ? 1.08f : 1f;
            m.OperatingBudgetEok = (float)Math.Round(m.OriginalBudgetEok * budgetFactor, 1);
            // Financial expectation is anchored at mandate opening, not re-computed on every choice.
            float improvement = plan == BoardPlan.Stability ? 8f : plan == BoardPlan.Ambitious ? -8f : 0f;
            m.TargetNetEok = (float)Math.Round(m.OpeningForecastEok + improvement + DifficultyRules.NetImprovementTarget(s.Difficulty), 1);
            float growth = (plan == BoardPlan.Stability ? .015f : plan == BoardPlan.Ambitious ? .07f : .04f) + DifficultyRules.FanGrowthPremium(s.Difficulty);
            float time = Math.Max(1f / 12f, (13f - m.Started.Month) / 12f);
            m.TargetFans = Math.Min(650000, (int)Math.Ceiling(m.OpeningFans * (1f + growth * time)));
        }

        private static void ApplyMandate(GameSession s, BoardMandate m)
        {
            s.Finance.AnnualOperatingBudgetEok = m.OperatingBudgetEok;
            s.Finance.Budget.Ensure(m.Year, m.OperatingBudgetEok);
            if (s.Finance.Budget.TrackingSince == default) s.Finance.Budget.TrackingSince = m.Started;
            s.SeasonGoal = PlanLabel(m.Plan) + " · " + m.TargetRank + "위 이내";
        }

        public string PlanProblem(GameSession s)
        {
            var m = Current;
            if (m == null || m.Year != s.Calendar.CurrentDate.Year || m.Closed) return "현재 시즌의 경영 목표가 준비되지 않았습니다.";
            if (m.PlanLocked || s.Calendar.CurrentDate.Month >= 3) return "경영 목표 확정 기간(1~2월)이 종료되었습니다.";
            return null;
        }

        public string ChoosePlan(GameSession s, BoardPlan plan)
        {
            string error = PlanProblem(s);
            if (error != null) return error;
            if (!Enum.IsDefined(typeof(BoardPlan), plan)) return "경영 방침을 다시 확인하세요.";
            ConfigurePlan(s, Current, plan); ApplyMandate(s, Current); Current.PlanLocked = true;
            s.Newsroom.Publish(s.Calendar.CurrentDate, NewsCategory.Club, "모기업 경영 목표 확정",
                s.SeasonGoal + " / 연간 영업손익 목표 " + Current.TargetNetEok.ToString("+0.0;-0.0;0.0") +
                "억 / 평가 예산 " + Current.OperatingBudgetEok.ToString("0.0") + "억 / 팬 목표 " + Current.TargetFans.ToString("N0") + "명",
                0, true, true);
            return null;
        }

        public BoardMandate PreviewPlan(GameSession s, BoardPlan plan)
        {
            var current = Current;
            if (current == null) return null;
            // Compute on a copy without altering real finances or the active mandate.
            var preview = new BoardMandate
            {
                Year = current.Year, Started = current.Started, OpeningFans = current.OpeningFans, OriginalBudgetEok = current.OriginalBudgetEok,
                OpeningForecastEok = current.OpeningForecastEok, SupportLimitEok = current.SupportLimitEok
            };
            ConfigurePlan(s, preview, plan);
            return preview;
        }

        public float ForecastCash(GameSession s)
        {
            int year = s.Calendar.CurrentDate.Year;
            return s.Finance.CashEok + s.Finance.GetProjectedAnnualNet(s.Roster, s.Staff, year) - s.Finance.GetYearNetIncome(year);
        }

        public string SupportProblem(GameSession s, float amount, float forecastCash)
        {
            var m = Current;
            var date = s.Calendar.CurrentDate;
            if (m == null || m.Year != date.Year || m.Closed) return "현재 연도 지원 한도가 준비되지 않았습니다.";
            if (amount != 5f && amount != 10f && amount != 20f) return "지원 신청은 5억, 10억, 20억 단위로 가능합니다.";
            if (m.RemainingSupportEok + .0001f < amount) return "연간 남은 지원 한도를 초과합니다.";
            int cooldown = DifficultyRules.SupportCooldownDays(s.Difficulty);
            if (LastContribution != default && (date - LastContribution).TotalDays < cooldown) return "이전 지원금 지급 후 " + cooldown + "일이 지나야 합니다.";
            float required = DifficultyRules.SupportRequiredTrust(s.Difficulty, amount);
            if (Trust < required) return "모기업 신임이 부족합니다 (필요 신임 " + required.ToString("0") + ").";
            float threshold = DifficultyRules.SupportCashThreshold(s.Difficulty);
            if (s.Finance.CashEok >= threshold && forecastCash >= threshold) return "현금 및 연말 전망이 안정적입니다. 추가 지원은 운영 자금이 필요한 경우에만 가능합니다.";
            return null;
        }

        public string RequestSupport(GameSession s, float amount)
        {
            string problem = SupportProblem(s, amount, ForecastCash(s));
            if (problem != null) return problem;
            float before = Trust;
            Trust = Clamp(Trust - DifficultyRules.SupportTrustPenalty(s.Difficulty, amount), 0f, 100f);
            s.Finance.CashEok += amount; // Capital contribution. Not operating revenue, not payroll and not a loan.
            Current.ReceivedEok += amount;
            LastContribution = s.Calendar.CurrentDate;
            Contributions.Add(new BoardContribution { Date = LastContribution, AmountEok = amount, TrustBefore = before, TrustAfter = Trust, CashAfterEok = s.Finance.CashEok });
            s.Newsroom.Publish(LastContribution, NewsCategory.Finance, "모기업 추가 자본 지원 " + amount.ToString("0") + "억",
                "운영 자금이 지급됐습니다. 영업수익에는 포함하지 않습니다. 남은 지원 한도 " + Current.RemainingSupportEok.ToString("0") +
                "억 / 신임 " + before.ToString("0") + " → " + Trust.ToString("0"), 0, true, true);
            return null;
        }

        public BoardReview Snapshot(GameSession s, BoardMandate m, DateTime date, int quarter, bool final)
        {
            var reports = s.Finance.Reports.Where(r => r.Year == m.Year).ToList();
            var season = s.League.Seasons.FirstOrDefault(x => x.Year == m.Year);
            var standing = season?.Standings.FirstOrDefault(x => x.Club.Id == 0);
            int games = standing?.Games ?? 0;
            int rank = games == 0 ? 0 : (final ? season.FinalSeasonOrder() : season.Ranked()).FindIndex(x => x.Club.Id == 0) + 1;
            float net = reports.Sum(r => r.NetIncomeEok);
            float evaluatedNet = final ? net : s.Finance.GetProjectedAnnualNet(s.Roster, s.Staff, m.Year);
            // Capital payments come from projects; direct payments are separate from monthly operating expenses.
            DateTime cutoff = final ? new DateTime(m.Year + 1, 1, 1) : date.Date.AddDays(1);
            float capital = s.Facilities.Projects.Where(p => p.Start.Year == m.Year && p.Start < cutoff).Sum(p => p.CostEok);
            float expenses = reports.Sum(r => r.TotalExpenseEok) + capital + s.Finance.Budget.DirectBefore(m.Year, cutoff);
            float allowance = final ? m.OperatingBudgetEok : m.OperatingBudgetEok * reports.Count / 12f;
            int fans = s.FanCount;
            DateTime yearEnd = new DateTime(m.Year + 1, 1, 1);
            float wholeDays = Math.Max(1f, (float)(yearEnd - m.Started).TotalDays);
            float progress = final ? 1f : Clamp((float)(date - m.Started).TotalDays / wholeDays, 0f, 1f);
            float fanReference = m.OpeningFans + (m.TargetFans - m.OpeningFans) * progress;
            float fanScore = Clamp(78f + (fans - fanReference) / Math.Max(1000f, m.OpeningFans * .01f) * 7f, 0f, 100f);
            float netDiff = evaluatedNet - m.TargetNetEok;
            float netScore = Clamp(78f + netDiff * (netDiff >= 0 ? .4f : .9f), 0f, 100f);
            float budgetDiff = (allowance - expenses) / Math.Max(1f, allowance);
            float budgetScore = Clamp(78f + budgetDiff * (budgetDiff >= 0 ? 35f : 150f), 0f, 100f);
            float sportScore = Clamp(78f + (m.TargetRank - rank) * (rank <= m.TargetRank ? 5f : 14f), 0f, 100f);
            // Do not score standings until at least ten games, or budget before a month's settlement.
            float weighted = netScore * 20f + fanScore * 15f, weights = 35f;
            if (games >= 10) { weighted += sportScore * 45f; weights += 45f; }
            if (reports.Count > 0) { weighted += budgetScore * 20f; weights += 20f; }
            return new BoardReview { Year = m.Year, Quarter = quarter, Date = date, Final = final, Rank = rank, Games = games, Fans = fans,
                SettledMonths = reports.Count, NetEok = net, EvaluatedNetEok = evaluatedNet, ExpensesEok = expenses, BudgetReferenceEok = allowance,
                FanReference = fanReference, Score = weighted / weights, TrustBefore = Trust, TrustAfter = Trust,
                Detail = (games < 10 ? "순위 평가 유보" : "순위 " + rank + "위 / 목표 " + m.TargetRank + "위 이내") +
                    " · " + (final ? "연간 확정 손익 " : "연간 전망 손익 ") + evaluatedNet.ToString("+0.0;-0.0;0.0") + "억" };
        }

        private BoardReview RecordReview(GameSession s, BoardMandate m, DateTime date, int quarter, bool final)
        {
            var r = Snapshot(s, m, date, quarter, final);
            float delta = r.Score >= 90 ? 4f : r.Score >= 78 ? 2f : r.Score >= 64 ? 0f : r.Score >= 50 ? -3f : -6f;
            if (final) delta *= 2f;
            Trust = Clamp(Trust + s.Owner.AdjustTrustDelta(delta), 0f, 100f);
            r.TrustAfter = Trust; Reviews.Add(r);
            if (final) { m.Closed = true; s.Owner.RewardSeason(m.Year, r.Score); }
            string title = m.Year + "년 " + (final ? "연간 경영 평가" : quarter + "분기 경영 평가");
            s.Newsroom.Publish(date, NewsCategory.Finance, title + " " + Grade(r.Score),
                r.Detail + "\n종합 " + r.Score.ToString("0") + "점 / 모기업 신임 " + r.TrustBefore.ToString("0") + " → " + Trust.ToString("0") +
                " / " + TrustLabel(Trust), 0, true, true);
            return r;
        }

        // Execute after all league and monthly finance settlement, before autosave.
        public string Advance(GameSession s, DateTime from, DateTime date, bool startNextYear = true)
        {
            if (Current == null) { StartYear(s, from, false); LastAdvance = from.Date; }
            if (date.Date <= LastAdvance) return "";
            var messages = new List<string>();
            // Most turns span less than a month; date boundaries, not invocation count, determine review cadence.
            var boundary = new DateTime(LastAdvance.Year, ((LastAdvance.Month - 1) / 3) * 3 + 1, 1).AddMonths(3);
            for (; boundary <= date.Date; boundary = boundary.AddMonths(3))
            {
                var m = Current;
                bool final = boundary.Month == 1;
                int year = final ? boundary.Year - 1 : boundary.Year;
                int quarter = final ? 4 : (boundary.Month - 1) / 3;
                if (m != null && m.Year == year && !m.Closed && !Reviews.Any(r => r.Year == year && r.Quarter == quarter))
                {
                    var reviewed = RecordReview(s, m, boundary, quarter, final);
                    messages.Add(year + "년 " + (final ? "연간" : quarter + "분기") + " 평가 " + Grade(reviewed.Score) + " · 신임 " + Trust.ToString("0"));
                }
                if (startNextYear && final && Current.Year < boundary.Year) StartYear(s, boundary, false);
            }
            if (startNextYear && Current.Year != date.Year) StartYear(s, date, true);
            if (date.Month >= 3) Current.PlanLocked = true;
            LastAdvance = date.Date;
            return messages.Count == 0 ? "" : "\n\n모기업 보고: " + string.Join(" / ", messages);
        }
    }
}
