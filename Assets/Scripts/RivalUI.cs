using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _rivalTab, _rivalFocus = -1;
        private void OpenRivalCenter()
        {
            _rivalTab = 0; _rivalFocus = -1;
            ShowRivalCenter();
        }

        private void ShowRivalCenter()
        {
            var dialog = RosterDialog("RivalOperations", .075f, .055f);
            TradeLabel(dialog.transform, "상대 구단 운영 센터", 38, _white, .035f, .91f, .96f, .985f, true);
            TradeLabel(dialog.transform, "리그의 경쟁 구단 9개 · 성적·재정·부상에 따른 월별 전략 및 영입 판단", 22, _muted, .035f, .855f, .96f, .91f);
            string[] tabs = { "구단 전략", "월별 재정", "선수단 변동", "세대교체" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i; float x = .035f + .16f * i;
                RuntimeUI.Button(dialog.transform, tabs[i], tab == _rivalTab ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, .77f), new Vector2(x + .15f, .84f), Vector2.zero, Vector2.zero, () =>
                    {
                        _rivalTab = tab; ShowRivalCenter();
                    });
            }
            if (_rivalTab == 1 || _rivalTab == 2)
            {
                RuntimeUI.Button(dialog.transform, _rivalFocus < 0 ? "전체 구단" : _session.League.Clubs[_rivalFocus].Rival.Name,
                    _panel2, _white, new Vector2(.68f, .77f), new Vector2(.965f, .84f), Vector2.zero, Vector2.zero,
                    () => { _rivalFocus = _rivalFocus >= 9 ? -1 : _rivalFocus < 0 ? 1 : _rivalFocus + 1; ShowRivalCenter(); });
            }
            if (_rivalTab == 0) DrawRivalStrategies(dialog.transform);
            else if (_rivalTab == 1) DrawRivalFinances(dialog.transform);
            else if (_rivalTab == 2) DrawRivalMoves(dialog.transform);
            else DrawSupply(dialog.transform);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f),
                Vector2.zero, Vector2.zero, CloseModal);
        }

        private void DrawSupply(Transform parent)
        {
            var market = _session.Tryouts;
            var supply = market.Supply;
            TradeLabel(parent, "실제 신인 유입 " + supply.History.Count + "명 / 시장 잔류 " + supply.ActiveCount(market) +
                "명 · 국내 선수 연령 구성", 21, _muted, .035f, .70f, .965f, .755f);
            string[] headers = { "구단", "국내", "24세 이하", "25~32세", "33세 이상", "평균 나이", "세대교체" };
            float[] borders = { 0, .20f, .29f, .42f, .55f, .68f, .80f, 1f };
            var content = CareerTable(parent, headers, borders, _session.League.Clubs.Count);
            foreach (var team in _session.League.Clubs)
            {
                var players = RosterManagement.Players(team.Roster).Where(p => !p.Retired && !p.IsForeignPlayer).ToList();
                var row = LeagueRow(content, team.Id, false);
                LeagueColumns(row.transform, new[] { LeagueName(team), players.Count.ToString(),
                    players.Count(p => p.Age <= 24).ToString(), players.Count(p => p.Age >= 25 && p.Age <= 32).ToString(),
                    players.Count(p => p.Age >= 33).ToString(), players.Count == 0 ? "-" : players.Average(p => p.Age).ToString("0.0"),
                    PlayerSupply.GenerationStatus(team.Roster) }, borders);
            }
            TradeLabel(parent, "미지명 신인은 다음 1월 최대 24명 유입 · 미계약 신인은 교섭권 종료 후 유입", 17, _muted, .035f, .025f, .77f, .09f);
        }

        private void DrawRivalStrategies(Transform parent)
        {
            TradeLabel(parent, "구단 선택 → 월별 재정. 연봉 예산은 현금 및 최근 손익을 반영한 운용 목표입니다.", 21, _muted, .035f, .70f, .965f, .755f);
            string[] headers = { "구단", "순위", "운영 전략", "우선 보강", "국내 인원", "평균 나이", "연봉/예산(억)", "현금 / 상태" };
            float[] borders = { 0, .18f, .25f, .39f, .49f, .59f, .69f, .85f, 1f };
            var content = CareerTable(parent, headers, borders, 9);
            var ranked = _session.League.Current.Ranked();
            foreach (var team in _session.League.Clubs.Skip(1))
            {
                var c = team.Rival;
                int id = team.Id;
                int rank = ranked.FindIndex(x => x.Club.Id == id) + 1;
                var row = LeagueRow(content, id - 1, false, () => { _rivalFocus = id; _rivalTab = 1; ShowRivalCenter(); });
                LeagueColumns(row.transform, new[] { c.Name, _session.League.Current.Standings[id].Games == 0 ? "-" : rank + "위",
                    c.Strategy, c.PriorityPosition, RosterManagement.DomesticCount(c.Roster) + "명", RivalOperations.MeanAge(c).ToString("0.0"),
                    RivalOperations.Payroll(c).ToString("0.0") + " / " + c.PayrollBudgetEok.ToString("0.0"), c.CashEok.ToString("0.0") + " / " + RivalOperations.FinancialHealth(c) }, borders);
            }
        }

        private void DrawRivalFinances(Transform parent)
        {
            TradeLabel(parent, "영업손익과 회생 부채 별도 관리 · 행 선택 시 수익·지출 상세보기", 20, _muted, .035f, .70f, .965f, .755f);
            var list = _session.Rivals.Reports.AsEnumerable().Reverse()
                .Where(r => _rivalFocus < 0 || r.ClubId == _rivalFocus).Take(108).ToList();
            string[] headers = { "월", "구단", "수입", "선수 연봉", "운영비", "영업손익", "현금/부채" };
            float[] borders = { 0, .13f, .33f, .46f, .59f, .72f, .85f, 1f };
            var content = CareerTable(parent, headers, borders, list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                var row = LeagueRow(content, i, false, () => DrawRivalFinanceDetail(r));
                LeagueColumns(row.transform, new[] { r.Year + "." + r.Month.ToString("00"), _session.League.Clubs[r.ClubId].Rival.Name,
                    r.RevenueEok.ToString("0.0"), r.PayrollEok.ToString("0.0"), r.OtherExpenseEok.ToString("0.0"),
                    r.NetEok.ToString("+0.0;-0.0;0.0"), r.CashAfterEok.ToString("0.0") + " / " + r.DetailDebtAfterEok.ToString("0.0") }, borders, false, r.NetEok < 0 ? new Color(1f, .66f, .43f) : _white);
            }
            if (list.Count == 0) TradeLabel(content, "아직 월별 재정 정산이 없습니다. 일정을 진행하세요.", 24, _muted, .02f, .83f, .98f, .99f);
            TradeLabel(parent, "단위: 억 원 · 최근 최대 108건", 18, _muted, .04f, .025f, .70f, .09f);
        }

        private void DrawRivalFinanceDetail(RivalMonthReport report)
        {
            // The existing centre is a modal; show a single textual breakdown without
            // opening nested modals or mutating the finance ledger.
            var club = _session.League.Clubs[report.ClubId];
            var dialog = RosterDialog("RivalFinanceDetail", .075f, .055f);
            var body = dialog.transform;
            TradeLabel(body, club.Rival.Name + " · 월간 손익", 38, _white, .035f, .91f, .96f, .985f, true);
            bool legacy = Math.Abs(report.DetailTicketEok + report.DetailMerchandiseEok + report.DetailVenueEok +
                report.DetailSponsorEok + report.DetailMediaEok - report.RevenueEok) > .05f;
            string detail = report.Year + "년 " + report.Month + "월 (억 원)\n" +
                (legacy ? "구버전 기록: 세부 항목은 저장되지 않았습니다. 합계만 유효합니다.\n" : "\n") +
                "입장료 " + report.DetailTicketEok.ToString("0.00") + " / 상품 " + report.DetailMerchandiseEok.ToString("0.00") +
                "\n구장사업 " + report.DetailVenueEok.ToString("0.00") + " / 스폰서 " + report.DetailSponsorEok.ToString("0.00") +
                "\n중계권 " + report.DetailMediaEok.ToString("0.00") + " / 총수익 " + report.RevenueEok.ToString("0.00") +
                "\n\n선수 급여 " + report.PayrollEok.ToString("0.00") + " / 시설 유지 " + report.DetailFacilityEok.ToString("0.00") +
                "\n마케팅 " + report.DetailMarketingEok.ToString("0.00") + " / 기타 " + report.DetailOtherEok.ToString("0.00") +
                "\n영업손익 " + report.NetEok.ToString("+0.00;-0.00;0.00") +
                "\n\n회생 지원 " + report.DetailRecoveryFundingEok.ToString("0.00") + " / 부채 상환 " + report.DetailDebtRepaymentEok.ToString("0.00") +
                "\n정산 후 부채 " + report.DetailDebtAfterEok.ToString("0.00") + " / 현재 부채 " + club.Rival.RecoveryDebtEok.ToString("0.00");
            TradeLabel(body, detail, 25, _white, .05f, .15f, .95f, .83f);
            RuntimeUI.Button(body, "목록으로", _panel2, _white, new Vector2(.79f,.025f), new Vector2(.965f,.095f),
                Vector2.zero, Vector2.zero, ShowRivalCenter);
        }

        private void DrawRivalMoves(Transform parent)
        {
            TradeLabel(parent, "선수 영입·계약 종료·전략 변경·구단 간 트레이드 · FA 계약은 FA 거래 내역에서도 확인", 21, _muted, .035f, .70f, .965f, .755f);
            var list = _session.Rivals.Moves.Where(m => _rivalFocus < 0 || m.ClubId == _rivalFocus || m.OtherClubId == _rivalFocus)
                .AsEnumerable().Reverse().Take(150).ToList();
            string[] headers = { "날짜", "구단", "유형", "내용" };
            float[] borders = { 0, .14f, .32f, .50f, 1f };
            var content = CareerTable(parent, headers, borders, list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                var row = LeagueRow(content, i, false);
                LeagueColumns(row.transform, new[] { m.Date.ToString("yyyy.MM.dd"), _session.League.Clubs[m.ClubId].Rival.Name, m.Kind, m.Detail }, borders);
            }
            if (list.Count == 0) TradeLabel(content, "아직 경쟁 구단의 변동 이력이 없습니다.", 24, _muted, .02f, .83f, .98f, .99f);
        }
    }
}

