using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenBudget()
        {
            var s = _session;
            s.Board.Ensure(s, s.Calendar.CurrentDate);
            s.Finance.Budget.Ensure(s.Calendar.CurrentDate.Year, s.Finance.AnnualOperatingBudgetEok);
            ShowBudgetYear(s.Calendar.CurrentDate.Year);
        }
        private void ShowBudgetYear(int year)
        {
            var s = _session; var date = s.Calendar.CurrentDate; var finance = s.Finance; var budget = finance.Budget;
            var plan = budget.Plan(year);
            if (plan == null) { OpenBudget(); return; }
            bool current = year == date.Year;
            var actual = budget.Actual(finance, year, current ? date : new DateTime(year, 12, 31));
            var forecast = current ? budget.Forecast(finance, s.Roster, s.Staff, year, date) : actual;
            var dialog = RosterDialog("AnnualBudget", .065f, .045f);
            TradeLabel(dialog.transform, year + "년 부서별 예산 편성", 36, _white, .035f, .91f, .72f, .985f, true);
            var years = budget.Plans.Select(p => p.Year).OrderBy(y => y).ToList();
            int index = years.IndexOf(year);
            var prev = RuntimeUI.Button(dialog.transform, "◀ 이전", _panel2, _white, new Vector2(.75f, .92f), new Vector2(.85f, .98f), Vector2.zero, Vector2.zero, () => ShowBudgetYear(years[index - 1]));
            var next = RuntimeUI.Button(dialog.transform, "다음 ▶", _panel2, _white, new Vector2(.86f, .92f), new Vector2(.965f, .98f), Vector2.zero, Vector2.zero, () => ShowBudgetYear(years[index + 1]));
            prev.interactable = index > 0; next.interactable = index + 1 < years.Count;
            TradeLabel(dialog.transform, "모기업 승인 총액 · 부서별 미집행액 이체 · 현금과 별도 관리", 21, _muted, .035f, .855f, .965f, .91f);
            AddMetricCard(dialog.transform, "연간 승인 예산", Money2(plan.TotalEok), "모기업 경영 방침", .035f, .72f, .25f, .845f);
            AddMetricCard(dialog.transform, "집행액", Money2(actual.Sum()), "정산·발생·직접 지출", .265f, .72f, .48f, .845f);
            AddMetricCard(dialog.transform, "미집행 잔액", Money2(plan.TotalEok - actual.Sum()), "현금 잔액과 다름", .495f, .72f, .71f, .845f);
            AddMetricCard(dialog.transform, current ? "연말 지출 전망" : "연간 집행액", Money2(forecast.Sum()), current ? "미래 신규 계약 제외" : "종료 연도", .725f, .72f, .965f, .845f);
            float[] bounds = { 0f, .25f, .40f, .55f, .70f, .85f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "BudgetHeader", _panel2, new Vector2(.035f, .65f), new Vector2(.965f, .71f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, new[] { "부서", "배정액", "집행액", "잔액", "연말 전망", "상태" }, bounds, true);
            for (int i = 0; i < BudgetData.Labels.Length; i++)
            {
                float top = .645f - i * .065f;
                var row = RuntimeUI.Panel(dialog.transform, "BudgetRow" + i, i % 2 == 0 ? _panel : _panel2, new Vector2(.035f, top - .06f), new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                string state = actual[i] > plan.Allocations[i] + .001f ? "초과 집행" : forecast[i] > plan.Allocations[i] + .001f ? "초과 예상" : "정상";
                LeagueColumns(row.transform, new[] { BudgetData.Labels[i], Money2(plan.Allocations[i]), Money2(actual[i]),
                    Money2(plan.Allocations[i] - actual[i]), Money2(forecast[i]), state }, bounds);
            }
            string note = "예산은 평가 기준입니다. 초과 지출은 허용되지만 모기업 총예산 평가에 반영됩니다.";
            if (budget.TrackingSince.Year == year && budget.TrackingSince > new DateTime(year, 1, 1))
                note += "\n이전 저장: " + budget.TrackingSince.ToString("M/d") + " 이전 직접 지출 일부는 집계되지 않습니다.";
            TradeLabel(dialog.transform, note, 19, _muted, .035f, .115f, .965f, .19f);
            var transfer = RuntimeUI.Button(dialog.transform, "예산 이체", _session.ClubColor, _white, new Vector2(.035f, .025f), new Vector2(.25f, .10f), Vector2.zero, Vector2.zero, () => ShowBudgetTransfer(BudgetCategory.Reserve, BudgetCategory.Recruitment));
            transfer.interactable = current;
            RuntimeUI.Button(dialog.transform, "직접 지출·이체 내역", _panel2, _white, new Vector2(.265f, .025f), new Vector2(.54f, .10f), Vector2.zero, Vector2.zero, () => ShowBudgetHistory(year));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.78f, .025f), new Vector2(.965f, .10f), Vector2.zero, Vector2.zero, CloseModal);
        }
        private void ShowBudgetTransfer(BudgetCategory from, BudgetCategory to, string notice = "")
        {
            var s = _session; var date = s.Calendar.CurrentDate; var budget = s.Finance.Budget;
            var plan = budget.Plan(date.Year); var actual = budget.Actual(s.Finance, date.Year, date);
            var dialog = RosterDialog("BudgetTransfer", .14f, .08f);
            TradeLabel(dialog.transform, "부서 간 예산 이체", 35, _white, .045f, .89f, .955f, .98f, true);
            TradeLabel(dialog.transform, "미집행 배정액만 이동합니다. 현금·총예산은 변하지 않습니다.", 22, _muted, .045f, .80f, .955f, .89f);
            TradeLabel(dialog.transform, "보낼 부서", 24, _white, .045f, .72f, .47f, .79f, true);
            TradeLabel(dialog.transform, "받을 부서", 24, _white, .53f, .72f, .955f, .79f, true);
            for (int i = 0; i < BudgetData.Labels.Length; i++)
            {
                var category = (BudgetCategory)i; float top = .715f - i * .069f;
                RuntimeUI.Button(dialog.transform, BudgetData.Labels[i] + " · " + Money2(plan.Allocations[i] - actual[i]), from == category ? _session.ClubColor : _panel2, _white,
                    new Vector2(.045f, top - .062f), new Vector2(.47f, top), Vector2.zero, Vector2.zero, () => ShowBudgetTransfer(category, to));
                RuntimeUI.Button(dialog.transform, BudgetData.Labels[i], to == category ? _session.ClubColor : _panel2, _white,
                    new Vector2(.53f, top - .062f), new Vector2(.955f, top), Vector2.zero, Vector2.zero, () => ShowBudgetTransfer(from, category));
            }
            TradeLabel(dialog.transform, "이체 금액 (억 원)", 22, _muted, .045f, .16f, .38f, .23f);
            var amount = RuntimeUI.Input(dialog.transform, "이체액", new Vector2(.39f, .16f), new Vector2(.65f, .23f), Vector2.zero, Vector2.zero);
            amount.text = "5";
            TradeLabel(dialog.transform, notice, 19, _muted, .045f, .105f, .955f, .16f);
            RuntimeUI.Button(dialog.transform, "이체 확정", _session.ClubColor, _white, new Vector2(.68f, .16f), new Vector2(.955f, .23f), Vector2.zero, Vector2.zero, () =>
            {
                if (!float.TryParse(amount.text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float value))
                { ShowBudgetTransfer(from, to, "숫자를 입력하세요."); return; }
                string error = budget.Transfer(s.Finance, date, from, to, value);
                if (error != null) { ShowBudgetTransfer(from, to, error); return; }
                string saved = AutoSaveReport();
                ShowBudgetYear(date.Year);
                ShowModal("예산 이체 완료", BudgetData.Label(from) + " → " + BudgetData.Label(to) + " / " + Money2(value) + saved, "확인");
            });
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white, new Vector2(.75f, .025f), new Vector2(.955f, .10f), Vector2.zero, Vector2.zero, () => ShowBudgetYear(date.Year));
        }
        private void ShowBudgetHistory(int year)
        {
            var s = _session; var budget = s.Finance.Budget;
            var payments = budget.Payments.Where(p => p.Date.Year == year).Select(p => (Date: p.Date, Text: BudgetData.Label(p.Category) + " · " + p.Description, Amount: Money2(p.AmountEok)));
            var facilities = s.Facilities.Projects.Where(p => p.Start.Year == year).Select(p => (Date: p.Start, Text: "시설 · " + s.Facilities.Definition(p.Kind).Name + " 착공", Amount: Money2(p.CostEok)));
            var transfers = budget.Transfers.Where(p => p.Date.Year == year).Select(p => (Date: p.Date, Text: "예산 이체 · " + BudgetData.Label(p.From) + " → " + BudgetData.Label(p.To), Amount: Money2(p.AmountEok)));
            var rows = payments.Concat(facilities).Concat(transfers).OrderByDescending(p => p.Date).ToList();
            var dialog = RosterDialog("BudgetHistory", .10f, .07f);
            TradeLabel(dialog.transform, year + "년 직접 지출·예산 이체", 34, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "월별·연별 운영비는 재무 손익계산서에서 확인합니다. 이체는 실제 지출이 아닙니다.", 21, _muted, .035f, .83f, .965f, .91f);
            float[] bounds = { 0f, .18f, .78f, 1f };
            var content = CareerTable(dialog.transform, new[] { "일자", "내용", "금액" }, bounds, rows.Count, .81f);
            for (int i = 0; i < rows.Count; i++)
            {
                var item = rows[i]; var row = LeagueRow(content, i, false);
                LeagueColumns(row.transform, new[] { item.Date.ToString("yyyy.MM.dd"), item.Text, item.Amount }, bounds);
            }
            if (rows.Count == 0) TradeLabel(content, "아직 기록이 없습니다.", 23, _muted, .02f, .82f, .98f, .98f);
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white, new Vector2(.75f, .035f), new Vector2(.965f, .11f), Vector2.zero, Vector2.zero, () => ShowBudgetYear(year));
        }
    }
}
