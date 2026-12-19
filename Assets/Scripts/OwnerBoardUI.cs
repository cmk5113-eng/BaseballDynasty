using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenOwnerBoard()
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            s.Board.Ensure(s, date);
            var board = s.Board; var m = board.Current;
            var r = board.Snapshot(s, m, date, (date.Month - 1) / 3 + 1, false);
            var dialog = RosterDialog("OwnerBoard", .08f, .055f);
            TradeLabel(dialog.transform, "모기업 / 경영 평가", 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, m.Year + "년 · " + DifficultyRules.Name(s.Difficulty) + " · " + _session.SeasonGoal + "  /  " + (m.PlanLocked ? "시즌 목표 확정" : "1~2월 목표 협의 가능"),
                22, _muted, .035f, .845f, .965f, .91f);
            AddMetricCard(dialog.transform, "모기업 신임", board.Trust.ToString("0") + " / 100", OwnerBoardData.TrustLabel(board.Trust), .035f, .70f, .25f, .835f);
            AddMetricCard(dialog.transform, "현재 경영 평가", OwnerBoardData.Grade(r.Score) + " · " + r.Score.ToString("0") + "점", "확정 전 전망 포함", .265f, .70f, .48f, .835f);
            AddMetricCard(dialog.transform, "추가 지원 잔액", FormatMoney(m.RemainingSupportEok), "연간 한도 " + FormatMoney(m.SupportLimitEok), .495f, .70f, .71f, .835f);
            AddMetricCard(dialog.transform, "연말 현금 전망", FormatMoney(board.ForecastCash(s)), "영업손익 전망 기준", .725f, .70f, .965f, .835f);
            var goals = RuntimeUI.Panel(dialog.transform, "BoardGoals", _panel, new Vector2(.035f, .245f), new Vector2(.965f, .685f), Vector2.zero, Vector2.zero);
            TradeLabel(goals.transform, "시즌 경영 목표 및 현재 실적", 27, _white, .025f, .84f, .975f, .98f, true);
            float[] boundaries = { 0, .27f, .56f, .88f, 1f };
            var header = RuntimeUI.Panel(goals.transform, "GoalHeader", _panel2, new Vector2(.025f, .73f), new Vector2(.975f, .84f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, new[] { "평가 항목", "목표", "실적 / 전망", "비중" }, boundaries, true);
            string[,] values = {
                { "리그 최종 순위", m.TargetRank + "위 이내", r.Games < 10 ? "10경기 전 평가 유보" : r.Rank + "위", "45%" },
                { "연간 영업손익", FormatSignedMoney(m.TargetNetEok), FormatSignedMoney(r.EvaluatedNetEok) + " (전망)", "20%" },
                { "평가 예산", FormatMoney(m.OperatingBudgetEok), FormatMoney(r.ExpensesEok) + " / " + r.SettledMonths + "개월", "20%" },
                { "팬 규모", m.TargetFans.ToString("N0") + "명", s.FanCount.ToString("N0") + "명", "15%" }
            };
            for (int i = 0; i < 4; i++)
            {
                var row = RuntimeUI.Panel(goals.transform, "GoalRow" + i, i % 2 == 0 ? _panel : _panel2,
                    new Vector2(.025f, .58f - i * .135f), new Vector2(.975f, .71f - i * .135f), Vector2.zero, Vector2.zero);
                LeagueColumns(row.transform, new[] { values[i, 0], values[i, 1], values[i, 2], values[i, 3] }, boundaries);
            }
            TradeLabel(dialog.transform, "분기별 실적 평가 · 연말 최종 결산 후 다음 해 지원 한도 재산정. 예산은 영업비용·시설 투자·기록된 직접 지출의 평가 기준이며 지출 강제 제한은 아닙니다.",
                19, _muted, .035f, .14f, .965f, .23f);
            RuntimeUI.Button(dialog.transform, "경영 목표 협의", _panel2, _white, new Vector2(.035f, .035f), new Vector2(.25f, .125f), Vector2.zero, Vector2.zero, ShowOwnerPlans);
            RuntimeUI.Button(dialog.transform, "추가 지원 요청", _session.ClubColor, _white, new Vector2(.265f, .035f), new Vector2(.48f, .125f), Vector2.zero, Vector2.zero, () => ShowOwnerSupport());
            RuntimeUI.Button(dialog.transform, "평가 / 지원 내역", _panel2, _white, new Vector2(.495f, .035f), new Vector2(.71f, .125f), Vector2.zero, Vector2.zero, () => ShowOwnerBoardHistory());
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.78f, .035f), new Vector2(.965f, .125f), Vector2.zero, Vector2.zero, ShowClubStatus);
        }

        private void ShowOwnerPlans()
        {
            var s = _session; var board = s.Board;
            string problem = board.PlanProblem(s);
            var dialog = RosterDialog("BoardPlans", .10f, .055f);
            TradeLabel(dialog.transform, "시즌 경영 목표 협의", 35, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, problem ?? "1~2월 중 한 번 확정할 수 있습니다. 선택하지 않으면 3월에 균형 경영을 확정합니다.",
                22, _muted, .035f, .83f, .965f, .91f);
            BoardPlan[] plans = { BoardPlan.Stability, BoardPlan.Balanced, BoardPlan.Ambitious };
            for (int i = 0; i < plans.Length; i++)
            {
                var plan = plans[i]; var m = board.PreviewPlan(s, plan);
                float top = .815f - i * .225f;
                var card = RuntimeUI.Panel(dialog.transform, "Mandate" + i, _panel2, new Vector2(.035f, top - .205f), new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                TradeLabel(card.transform, OwnerBoardData.PlanLabel(plan) + (board.Current.Plan == plan ? " · 현재 방침" : ""), 28, _white, .025f, .63f, .78f, .95f, true);
                TradeLabel(card.transform, "목표 순위 " + m.TargetRank + "위 이내  /  팬 " + m.TargetFans.ToString("N0") + "명",
                    22, _white, .025f, .33f, .78f, .63f);
                TradeLabel(card.transform, "평가 예산 " + FormatMoney(m.OperatingBudgetEok) + "  /  영업손익 목표 " + FormatSignedMoney(m.TargetNetEok),
                    22, _muted, .025f, .07f, .78f, .33f);
                var choose = RuntimeUI.Button(card.transform, "확정", _session.ClubColor, _white, new Vector2(.81f, .19f), new Vector2(.975f, .81f),
                    Vector2.zero, Vector2.zero, () => ShowConfirmModal("경영 목표 확정", OwnerBoardData.PlanLabel(plan) + "을 확정하면 이번 시즌 동안 변경할 수 없습니다.", "확정", () =>
                    {
                        string err = board.ChoosePlan(s, plan);
                        if (err != null) { OpenOwnerBoard(); ShowModal("협의 불가", err, "확인"); return; }
                        string save = AutoSaveReport();
                        OpenOwnerBoard(); ShowModal("경영 목표 확정", s.SeasonGoal + save, "확인");
                    }));
                choose.interactable = problem == null;
            }
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white, new Vector2(.76f, .035f), new Vector2(.965f, .115f), Vector2.zero, Vector2.zero, OpenOwnerBoard);
        }

        private void ShowOwnerSupport(string notice = "")
        {
            var s = _session; var board = s.Board; var m = board.Current;
            float forecast = board.ForecastCash(s);
            var dialog = RosterDialog("BoardSupport", .10f, .055f);
            TradeLabel(dialog.transform, "모기업 추가 자본 지원", 35, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "현재 현금 " + FormatMoney(s.Finance.CashEok) + "  /  연말 현금 전망 " + FormatMoney(forecast) +
                "  /  올해 남은 지원 " + FormatMoney(m.RemainingSupportEok), 22, _white, .035f, .83f, .965f, .91f);
            TradeLabel(dialog.transform, "현금 또는 연말 전망 " + DifficultyRules.SupportCashThreshold(s.Difficulty).ToString("0") + "억 미만 · 영업수익과 별도 · 지원 간격 " + DifficultyRules.SupportCooldownDays(s.Difficulty) + "일",
                20, _muted, .035f, .755f, .965f, .83f);
            float[] amounts = { 5f, 10f, 20f };
            for (int i = 0; i < amounts.Length; i++)
            {
                float amount = amounts[i], top = .74f - i * .195f;
                string problem = board.SupportProblem(s, amount, forecast);
                var card = RuntimeUI.Panel(dialog.transform, "Contribution" + i, _panel2, new Vector2(.035f, top - .18f), new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                TradeLabel(card.transform, FormatMoney(amount) + " 자본 지원", 28, _white, .025f, .57f, .76f, .95f, true);
                TradeLabel(card.transform, "필요 신임 " + DifficultyRules.SupportRequiredTrust(s.Difficulty, amount).ToString("0") + "점  /  지급 시 신임 -" + DifficultyRules.SupportTrustPenalty(s.Difficulty, amount).ToString("0") + "점", 20, _muted, .025f, .31f, .76f, .57f);
                TradeLabel(card.transform, problem ?? "지급 조건 충족", 18, problem == null ? _white : _muted, .025f, .05f, .76f, .31f);
                var button = RuntimeUI.Button(card.transform, problem == null ? "신청" : "신청 불가", _session.ClubColor, _white,
                    new Vector2(.79f, .16f), new Vector2(.975f, .84f), Vector2.zero, Vector2.zero, () => ShowConfirmModal(
                        "모기업 지원 신청", FormatMoney(amount) + "을 지급받습니다. 연간 지원 한도를 사용하고 모기업 신임이 하락합니다.", "신청", () =>
                        {
                            string error = board.RequestSupport(s, amount);
                            ShowOwnerSupport(error ?? ("지원 완료 · " + FormatMoney(amount) + " 지급" + AutoSaveReport()));
                        }));
                button.interactable = problem == null;
            }
            if (!string.IsNullOrWhiteSpace(notice)) TradeLabel(dialog.transform, notice.Trim(), 19, _white, .035f, .095f, .74f, .165f);
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white, new Vector2(.76f, .035f), new Vector2(.965f, .115f), Vector2.zero, Vector2.zero, OpenOwnerBoard);
        }

        private void ShowOwnerBoardHistory(bool support = false)
        {
            var board = _session.Board;
            var dialog = RosterDialog("BoardHistory", .085f, .055f);
            TradeLabel(dialog.transform, "모기업 경영 기록", 35, _white, .035f, .91f, .965f, .985f, true);
            RuntimeUI.Button(dialog.transform, "분기·연말 평가", !support ? _session.ClubColor : _panel2, _white,
                new Vector2(.035f, .82f), new Vector2(.25f, .90f), Vector2.zero, Vector2.zero, () => ShowOwnerBoardHistory(false));
            RuntimeUI.Button(dialog.transform, "지원금 원장", support ? _session.ClubColor : _panel2, _white,
                new Vector2(.265f, .82f), new Vector2(.48f, .90f), Vector2.zero, Vector2.zero, () => ShowOwnerBoardHistory(true));
            if (!support)
            {
                var entries = board.Reviews.OrderByDescending(x => x.Date).ToList();
                float[] bounds = { 0, .20f, .37f, .49f, .60f, .78f, .90f, 1f };
                var content = CareerTable(dialog.transform, new[] { "평가일", "유형", "등급", "순위", "신임 변화", "점수", "상세" }, bounds, entries.Count, .80f);
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i]; var row = LeagueRow(content, i, e.Final, () => ShowOwnerReview(e));
                    LeagueColumns(row.transform, new[] { e.Date.ToString("yyyy.MM.dd"), e.Final ? "연간 평가" : e.Quarter + "분기", OwnerBoardData.Grade(e.Score),
                        e.Games < 10 ? "-" : e.Rank.ToString(), e.TrustBefore.ToString("0") + " → " + e.TrustAfter.ToString("0"), e.Score.ToString("0"), "보기" }, bounds);
                }
                if (entries.Count == 0) TradeLabel(content, "아직 분기 평가가 없습니다.", 22, _muted, .02f, .82f, .98f, .97f);
            }
            else
            {
                var entries = board.Contributions.OrderByDescending(x => x.Date).ToList();
                float[] bounds = { 0, .25f, .45f, .72f, 1f };
                var content = CareerTable(dialog.transform, new[] { "지급일", "지원액", "지급 후 현금", "신임 변화" }, bounds, entries.Count, .80f);
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i]; var row = LeagueRow(content, i, false);
                    LeagueColumns(row.transform, new[] { e.Date.ToString("yyyy.MM.dd"), FormatMoney(e.AmountEok), FormatMoney(e.CashAfterEok),
                        e.TrustBefore.ToString("0") + " → " + e.TrustAfter.ToString("0") }, bounds);
                }
                if (entries.Count == 0) TradeLabel(content, "아직 지급된 자본 지원금이 없습니다.", 22, _muted, .02f, .82f, .98f, .97f);
            }
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white, new Vector2(.76f, .035f), new Vector2(.965f, .115f), Vector2.zero, Vector2.zero, OpenOwnerBoard);
        }

        private void ShowOwnerReview(BoardReview e)
        {
            var m = _session.Board.Mandates.FirstOrDefault(x => x.Year == e.Year);
            var dialog = RosterDialog("BoardReview", .16f, .12f);
            TradeLabel(dialog.transform, e.Year + "년 " + (e.Final ? "연간" : e.Quarter + "분기") + " 경영 평가", 35, _white, .04f, .86f, .96f, .98f, true);
            TradeLabel(dialog.transform, OwnerBoardData.Grade(e.Score) + " 등급 · " + e.Score.ToString("0") + "점  /  신임 " + e.TrustBefore.ToString("0") + " → " + e.TrustAfter.ToString("0"),
                26, _white, .04f, .73f, .96f, .85f, true);
            TradeLabel(dialog.transform, e.Detail + "\n\n예산 평가: " + FormatMoney(e.ExpensesEok) + " / 기준 " + FormatMoney(e.BudgetReferenceEok) +
                "\n팬 규모: " + e.Fans.ToString("N0") + "명 / 시점 기준 " + e.FanReference.ToString("N0") + "명" +
                "\n실제 누적 영업손익: " + FormatSignedMoney(e.NetEok) + "\n연간 영업손익 목표: " + (m == null ? "-" : FormatSignedMoney(m.TargetNetEok)) +
                "\n" + (e.Final ? "연간 확정 점수로 다음 시즌 지원 한도에 반영됩니다." : "중간 평가로 연간 손익 전망을 포함합니다."),
                23, _muted, .04f, .17f, .96f, .72f);
            RuntimeUI.Button(dialog.transform, "기록으로", _panel2, _white, new Vector2(.76f, .035f), new Vector2(.965f, .13f), Vector2.zero, Vector2.zero, () => ShowOwnerBoardHistory());
        }
    }
}
