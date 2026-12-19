#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

// Controlled fixtures isolate the governance ledger from random season results.
public static class BaseballDynastyBoardSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Owner Board Smoke Test")]
    public static void Run()
    {
        var s = new GameSession { Difficulty = "보통" };
        var date = s.Calendar.CurrentDate; int year = date.Year;
        s.Newsroom.Synchronize(s, date);
        var board = s.Board;
        board.Ensure(s, date);
        int count = s.Newsroom.Articles.Count;
        board.Ensure(s, date);
        Check(board.Mandates.Count == 1 && s.Newsroom.Articles.Count == count, "초기 목표 중복 방지");
        Check(board.Current.TargetRank == 6 && board.Current.SupportLimitEok == 30f, "기본 경영 목표");
        float budget = s.Finance.AnnualOperatingBudgetEok;
        var preview = board.PreviewPlan(s, BoardPlan.Ambitious);
        Check(preview.TargetRank == 3 && preview.OperatingBudgetEok > budget && s.Finance.AnnualOperatingBudgetEok == budget && board.Current.Plan == BoardPlan.Balanced, "목표 미리보기 부작용 없음");
        Check(board.ChoosePlan(s, BoardPlan.Stability) == null && board.Current.PlanLocked && s.Finance.AnnualOperatingBudgetEok < budget, "경영 목표 확정 및 예산 연동");
        Check(board.ChoosePlan(s, BoardPlan.Balanced) != null, "목표 재변경 방지");

        // Explicit low-cash fixture: support is a capital contribution, not a profit.
        s.Finance.CashEok = 100f;
        float net = s.Finance.GetYearNetIncome(year), authority = board.Trust;
        Check(board.SupportProblem(s, 20f, 100f) != null, "신임 기준");
        Check(board.RequestSupport(s, 10f) == null, "지원금 지급");
        Check(Math.Abs(s.Finance.CashEok - 110f) < .001f && board.Current.ReceivedEok == 10f && board.Current.RemainingSupportEok == 20f, "현금·연간 한도");
        Check(board.Trust == authority - 5f && s.Finance.GetYearNetIncome(year) == net && board.Contributions.Count == 1, "자본 지원과 영업손익 분리");
        Check(board.RequestSupport(s, 5f) != null && s.Finance.CashEok == 110f && board.Contributions.Count == 1, "90일 재신청 제한");
        Check(board.SupportProblem(s, float.NaN, 100f) != null, "유효하지 않은 신청액 차단");

        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Board.Current.PlanLocked && restored.Board.Current.Plan == BoardPlan.Stability && restored.Board.Contributions.Count == 1 &&
            restored.Board.Trust == board.Trust && restored.Board.Current.RemainingSupportEok == board.Current.RemainingSupportEok, "v7 저장 복원");
        Check(restored.Board.RequestSupport(restored, 5f) != null, "불러오기 후 제한 유지");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV6ForTest(new GameSession()), 6);
        Check(old.Board.Current != null && old.Board.Current.LegacyStart && old.Board.Reviews.Count == 0 && old.Board.Contributions.Count == 0, "v6 기존 저장 마이그레이션");

        // Test quarter boundaries and year rollover separately with synthetic settled ledgers.
        DateTime from = date;
        for (int quarter = 1; quarter <= 4; quarter++)
        {
            for (int month = quarter * 3 - 2; month <= quarter * 3; month++)
                s.Finance.Reports.Add(new MonthlyFinanceReport { Year = year, Month = month, TotalExpenseEok = 25f, NetIncomeEok = -2f });
            var to = new DateTime(year, 1, 1).AddMonths(quarter * 3);
            board.Advance(s, from, to);
            board.Advance(s, from, to);
            Check(board.Reviews.Count == quarter && board.Reviews.Last().Quarter == quarter, "분기 평가 1회 적용");
            from = to;
        }
        Check(board.Reviews.Last().Final && board.Reviews.Last().NetEok == -24f && board.Reviews.Last().ExpensesEok == 300f, "연간 확정 결산");
        Check(board.Mandates.Count == 2 && board.Mandates[0].Closed && board.Current.Year == year + 1 &&
            board.Current.ReceivedEok == 0f && board.Contributions.Count == 1, "연도 전환 및 지원 한도 갱신");
        Check(board.Trust >= 0f && board.Trust <= 100f, "신임 범위");
        Debug.Log("Baseball Dynasty v0.25 owner board smoke test passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Owner board test: " + message);
    }
}
#endif
