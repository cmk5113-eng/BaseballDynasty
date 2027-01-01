using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _businessTab;
        private void OpenBusiness() { _businessTab = 0; ShowBusiness(); }

        private void ShowBusiness()
        {
            ClearScreen();
            var business = _session.Business;
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.Club, 4);
            var top = RuntimeUI.Panel(_screen.transform, "BusinessTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "사업 센터", 27, _white, 0.03f, 0, 0.34f, 1, true);
            DrawAdvanceDate(top.transform, 0.34f, 0.65f);
            TradeLabel(top.transform, "현금 " + FormatMoney(_session.Finance.CashEok), 21, _white, 0.65f, 0, 0.80f, 1);
            DrawAdvanceButtons(top.transform);
            var main = RuntimeUI.Panel(_screen.transform, "BusinessMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));
            TradeLabel(main.transform, _session.ClubName + " 사업 운영", 36, _white, 0.035f, 0.9f, 0.78f, 0.98f, true);
            RuntimeUI.Button(main.transform, "재무 현황", _panel2, _white, new Vector2(0.80f, 0.90f), new Vector2(0.965f, 0.97f),
                Vector2.zero, Vector2.zero, ShowFinance);
            string[] tabs = { "관중 / 팬", "가격 / 마케팅", "스폰서", "팬덤 전략" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i; float x = 0.035f + i * 0.235f;
                RuntimeUI.Button(main.transform, tabs[i], _businessTab == index ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.79f), new Vector2(x + 0.22f, 0.87f), Vector2.zero, Vector2.zero,
                    () => { _businessTab = index; ShowBusiness(); });
            }
            if (_businessTab == 0) DrawBusinessOverview(main.transform, business);
            else if (_businessTab == 1) DrawBusinessPolicies(main.transform, business);
            else if (_businessTab == 2) DrawSponsors(main.transform, business);
            else DrawFanStrategy(main.transform, business);
        }

        private void DrawBusinessOverview(Transform parent, BusinessData business)
        {
            int year = _session.Calendar.CurrentDate.Year;
            var own = business.Own; var annual = business.YearTotals(year);
            var previous=_session.Calendar.CurrentDate.AddMonths(-1);
            var prior=business.ActualMonth(previous.Year,previous.Month);
            bool comparable=prior.FansEnd>0;
            string fanTrend=comparable?"전월 말 대비 "+(own.FanCount-prior.FansEnd).ToString("+#,0;-#,0;0")+"명":"지속적인 팬 관리 필요";
            string sentimentTrend=comparable?"전월비 인기 "+(own.Popularity-prior.PopularityEnd).ToString("+0.0;-0.0;0.0")+
                " / 충성 "+(own.Loyalty-prior.LoyaltyEnd).ToString("+0.0;-0.0;0.0"):"지속적인 팬 관리 필요";
            AddMetricCard(parent, "팬 규모", own.FanCount.ToString("N0") + "명", fanTrend, 0.035f, 0.64f, 0.245f, 0.77f);
            AddMetricCard(parent, "인기도 / 충성도", own.Popularity.ToString("0.0") + " / " + own.Loyalty.ToString("0.0"),
                sentimentTrend, 0.265f, 0.64f, 0.475f, 0.77f);
            AddMetricCard(parent, "시즌 홈 관중", annual.Attendance.ToString("N0") + "명", annual.HomeGames + "경기 / 매진 " + annual.Sellouts + "회", 0.495f, 0.64f, 0.705f, 0.77f);
            AddMetricCard(parent, "평균 관중 / 점유율", annual.AverageAttendance.ToString("N0"), (annual.Occupancy * 100f).ToString("0.0") + "% / " + own.Capacity.ToString("N0") + "석", 0.725f, 0.64f, 0.965f, 0.77f);
            TradeLabel(parent, year + "년 홈경기 · 스타 관중 +" + (PlayerPopularity.AttendanceBonus(_session.Roster) * 100f).ToString("0.0") + "%p" +
                " / 상품 +" + ((PlayerPopularity.MerchandiseMultiplier(_session.Roster) * TeamCulture.FranchiseMerchandise(_session.Roster, _session.Calendar.CurrentDate) - 1f) * 100f).ToString("0.0") + "%", 22, _white, 0.035f, 0.565f, 0.75f, 0.625f, true);
            RuntimeUI.Button(parent, "리그 관중 순위", _panel2, _white, new Vector2(0.77f, 0.565f), new Vector2(0.965f, 0.625f),
                Vector2.zero, Vector2.zero, ShowAttendanceRanking);
            string[] headers = { "월", "상태", "홈경기", "총 관중", "평균", "매진", "입장", "상품", "스폰서" };
            float[] bounds = { 0f, .085f, .19f, .30f, .425f, .54f, .62f, .745f, .87f, 1f };
            var content = LeagueTable(parent, headers, bounds, 12, 0.55f);
            for (int month = 1; month <= 12; month++)
            {
                var m = business.ActualMonth(year, month);
                bool settled = _session.Finance.GetReport(year, month) != null;
                bool future = new DateTime(year, month, 1) > _session.Calendar.CurrentDate;
                string[] values = { month + "월", settled ? "결산" : future ? "예정" : "진행",
                    future ? "-" : m.HomeGames.ToString(), future ? "-" : m.Attendance.ToString("N0"),
                    future || m.HomeGames == 0 ? "-" : m.AverageAttendance.ToString("N0"), future ? "-" : m.Sellouts.ToString(),
                    future ? "-" : Money2(m.TicketRevenueEok), future ? "-" : Money2(m.MerchandiseRevenueEok), future ? "-" : Money2(m.SponsorshipRevenueEok) };
                var row = LeagueRow(content, month - 1, month == _session.Calendar.CurrentDate.Month);
                LeagueColumns(row.transform, values, bounds);
            }
        }

        private void DrawBusinessPolicies(Transform parent, BusinessData business)
        {
            var own = business.Own;
            var price = RuntimeUI.Panel(parent, "PricePolicy", _panel, new Vector2(0.035f, 0.475f), new Vector2(0.49f, 0.77f), Vector2.zero, Vector2.zero);
            TradeLabel(price.transform, "평균 유료 티켓 가격", 25, _white, 0.055f, 0.78f, 0.96f, 0.95f, true);
            TradeLabel(price.transform, own.TicketPriceWon.ToString("N0") + "원", 42, _white, 0.055f, 0.50f, 0.96f, 0.75f, true);
            RuntimeUI.Button(price.transform, "− 1,000", _panel2, _white, new Vector2(0.055f, 0.31f), new Vector2(0.46f, 0.48f), Vector2.zero, Vector2.zero,
                () => { business.SetTicketPrice(Math.Max(8000, own.TicketPriceWon - 1000)); ShowBusiness(); }).interactable = own.TicketPriceWon > 8000;
            RuntimeUI.Button(price.transform, "+ 1,000", _panel2, _white, new Vector2(0.54f, 0.31f), new Vector2(0.945f, 0.48f), Vector2.zero, Vector2.zero,
                () => { business.SetTicketPrice(Math.Min(30000, own.TicketPriceWon + 1000)); ShowBusiness(); }).interactable = own.TicketPriceWon < 30000;
            var estimate = business.ForecastNextHome(_session.Calendar.CurrentDate);
            TradeLabel(price.transform, estimate == null ? "확정된 다음 홈경기 없음" :
                "다음 홈경기 예상 " + estimate.Attendance.ToString("N0") + "명 / " + Money2(estimate.TicketRevenueEok),
                20, _muted, 0.055f, 0.10f, 0.945f, 0.28f);
            var marketing = RuntimeUI.Panel(parent, "MarketingBudget", _panel, new Vector2(0.51f, 0.475f), new Vector2(0.965f, 0.77f), Vector2.zero, Vector2.zero);
            TradeLabel(marketing.transform, "월 마케팅 예산", 25, _white, 0.055f, 0.78f, 0.96f, 0.95f, true);
            TradeLabel(marketing.transform, Money2(business.MonthlyMarketingBudget), 42, _white, 0.055f, 0.50f, 0.96f, 0.75f, true);
            RuntimeUI.Button(marketing.transform, "− 0.5억", _panel2, _white, new Vector2(0.055f, 0.31f), new Vector2(0.46f, 0.48f), Vector2.zero, Vector2.zero,
                () => { business.SetMarketingBudget(Math.Max(0.5f, business.MonthlyMarketingBudget - 0.5f)); ShowBusiness(); }).interactable = business.MonthlyMarketingBudget > 0.5f;
            RuntimeUI.Button(marketing.transform, "+ 0.5억", _panel2, _white, new Vector2(0.54f, 0.31f), new Vector2(0.945f, 0.48f), Vector2.zero, Vector2.zero,
                () => { business.SetMarketingBudget(Math.Min(5f, business.MonthlyMarketingBudget + 0.5f)); ShowBusiness(); }).interactable = business.MonthlyMarketingBudget < 5f;
            var date = _session.Calendar.CurrentDate;
            var month = business.ActualMonth(date.Year, date.Month);
            TradeLabel(marketing.transform, "당월 집행 " + Money2(month.MarketingExpenseEok) + " / 일할 정산 · 팬 이탈 방지 및 유입 촉진", 19, _muted, 0.055f, 0.09f, 0.945f, 0.28f);
            var active = business.Campaign;
            TradeLabel(parent, active == null ? "14일 마케팅 캠페인 · 진행 중인 행사 없음" : "진행 중  " + active.Terms.Name + "  /  " + active.End.AddDays(-1).ToString("MM.dd") + "까지",
                24, active == null ? _white : _green, 0.035f, 0.39f, 0.965f, 0.46f, true);
            for (int i = 0; i < business.Campaigns.Length; i++)
            {
                var c = business.Campaigns[i]; float x = 0.035f + i * 0.31f;
                var panel = RuntimeUI.Panel(parent, "Campaign", _panel, new Vector2(x, 0.085f), new Vector2(x + 0.29f, 0.38f), Vector2.zero, Vector2.zero);
                TradeLabel(panel.transform, c.Name, 24, _white, 0.06f, 0.74f, 0.94f, 0.93f, true);
                TradeLabel(panel.transform, c.Description, 20, _muted, 0.06f, 0.51f, 0.94f, 0.73f);
                TradeLabel(panel.transform, "비용 " + Money2(c.CostEok) + " / 월말 정산", 21, _white, 0.06f, 0.33f, 0.94f, 0.50f, true);
                var button = RuntimeUI.Button(panel.transform, active == null ? "캠페인 시작" : "다른 행사 진행 중", _session.ClubColor, _white,
                    new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.29f), Vector2.zero, Vector2.zero,
                    () => ShowConfirmModal(c.Name + " 시작", c.Description + "\n14일간 진행되며 " + Money2(c.CostEok) + " 비용은 해당 월 결산에 반영됩니다.", "시작", () =>
                    {
                        bool success = business.TryLaunchCampaign(c, _session.Calendar.CurrentDate, out string reason);
                        ShowBusiness();
                        ShowModal(success ? "캠페인 시작" : "집행 불가", success ? c.Name + "이 시작되었습니다." : reason, "확인");
                    }));
                button.interactable = active == null;
            }
        }

        private void DrawSponsors(Transform parent, BusinessData business)
        {
            var date = _session.Calendar.CurrentDate;
            var active = business.ActiveSponsors(date).ToList();
            var month = business.ActualMonth(date.Year, date.Month);
            AddMetricCard(parent, "현재 고정 계약 총액", Money2(active.Sum(s => s.Terms.MonthlyGuaranteeEok)), "월 기본 보장액", 0.035f, 0.64f, 0.325f, 0.77f);
            AddMetricCard(parent, "당월 발생 수익", Money2(month.SponsorshipRevenueEok), "관중 보너스 " + Money2(month.SponsorBonusEok), 0.345f, 0.64f, 0.635f, 0.77f);
            AddMetricCard(parent, "계약 슬롯", active.Count + " / 3", "만료 시 재계약 또는 새 기업", 0.655f, 0.64f, 0.965f, 0.77f);
            for (int i = 0; i < 3; i++)
            {
                var slot = (SponsorSlot)i; var contract = business.ActiveSponsor(slot, date); float top = 0.62f - i * 0.155f;
                var row = RuntimeUI.Panel(parent, "SponsorSlot", _panel, new Vector2(0.035f, top - 0.135f), new Vector2(0.965f, top), Vector2.zero, Vector2.zero);
                TradeLabel(row.transform, BusinessData.SlotName(slot), 23, _muted, 0.03f, 0.52f, 0.26f, 0.90f, true);
                TradeLabel(row.transform, contract == null ? "계약 공석" : contract.Terms.Brand, 26, _white, 0.03f, 0.09f, 0.28f, 0.50f, true);
                TradeLabel(row.transform, contract == null ? "현재 제안 중에서 계약을 체결할 수 있습니다." :
                    Money2(contract.Terms.MonthlyGuaranteeEok) + " / 월" + (contract.Terms.AttendanceBonusEok > 0 ? " + 관중 보너스" : ""),
                    22, _white, 0.30f, 0.52f, 0.75f, 0.90f);
                TradeLabel(row.transform, contract == null ? "구단 인기도와 단장 협상 능력에 따라 조건 변동" :
                    contract.Start.ToString("yyyy.MM.dd") + " ~ " + contract.End.AddDays(-1).ToString("yyyy.MM.dd"),
                    20, _muted, 0.30f, 0.08f, 0.75f, 0.49f);
                RuntimeUI.Button(row.transform, contract == null ? "계약 제안" : "상세", contract == null ? _session.ClubColor : _panel2, _white,
                    new Vector2(0.78f, 0.19f), new Vector2(0.97f, 0.81f), Vector2.zero, Vector2.zero,
                    () => { if (contract == null) ShowSponsorOffers(slot); else ShowSponsorDetail(contract); });
            }
            RuntimeUI.Button(parent, "전체 계약 이력", _panel2, _white, new Vector2(0.76f, 0.055f), new Vector2(0.965f, 0.13f),
                Vector2.zero, Vector2.zero, ShowSponsorHistory);
            RuntimeUI.Button(parent, "지역 중계권", _panel2, _white, new Vector2(.035f,.055f),new Vector2(.32f,.13f),Vector2.zero,Vector2.zero,OpenMediaRights);
            TradeLabel(parent, "고정 계약금 일할 발생", 20, _muted, 0.34f, 0.055f, 0.74f, 0.13f);
        }

        private void ShowSponsorOffers(SponsorSlot slot)
        {
            var business = _session.Business;
            var dialog = RosterDialog("SponsorOffers", 0.09f, 0.14f);
            TradeLabel(dialog.transform, BusinessData.SlotName(slot) + " 계약 제안", 34, _white, 0.035f, 0.87f, 0.96f, 0.97f, true);
            TradeLabel(dialog.transform, "당월 제안을 비교하세요. 계약 기간에는 다른 업체로 교체할 수 없습니다.", 21, _muted, 0.035f, 0.79f, 0.96f, 0.87f);
            var offers = business.GetOffers(slot, _session.Calendar.CurrentDate);
            var feedback = TradeLabel(dialog.transform,"",20,_muted,.035f,.035f,.79f,.12f);
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i]; float x = 0.035f + i * 0.31f;
                var card = RuntimeUI.Panel(dialog.transform, "SponsorOffer", _panel2, new Vector2(x, 0.15f), new Vector2(x + 0.29f, 0.77f), Vector2.zero, Vector2.zero);
                TradeLabel(card.transform, offer.Strategy, 22, _muted, 0.06f, 0.84f, 0.94f, 0.96f, true);
                TradeLabel(card.transform, offer.Brand, 29, _white, 0.06f, 0.64f, 0.94f, 0.84f, true);
                var guarantee = TradeLabel(card.transform, offer.Months + "개월 / 월 " + Money2(offer.MonthlyGuaranteeEok), 23, _white, 0.06f, 0.46f, 0.94f, 0.63f, true);
                TradeLabel(card.transform, offer.AttendanceBonusEok == 0 ? "추가 관중 조건 없음" :
                    "홈 관중 " + offer.AttendanceThreshold.ToString("N0") + "명 이상\n경기당 " + Money2(offer.AttendanceBonusEok) + " 보너스",
                    20, _muted, 0.06f, 0.23f, 0.94f, 0.45f);
                Button negotiate=null;
                negotiate=RuntimeUI.Button(card.transform, offer.Negotiated ? "협상 완료" : "보장액 협상", _panel, _white,
                    new Vector2(.06f,.06f),new Vector2(.48f,.20f),Vector2.zero,Vector2.zero,()=>
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                        var clock=System.Diagnostics.Stopwatch.StartNew();
#endif
                        bool before=offer.Negotiated;
                        string result=business.NegotiateSponsor(offer,_session.Calendar.CurrentDate,_session.Owner.BusinessBonus);
                        if(!before&&offer.Negotiated)QueueRecruitmentAutoSave(false);
                        guarantee.text=offer.Months+"개월 / 월 "+Money2(offer.MonthlyGuaranteeEok);
                        negotiate.interactable=!offer.Negotiated;
                        if(offer.Negotiated)negotiate.GetComponentInChildren<Text>().text="협상 완료";
                        feedback.text=(result??"보장액 증액 합의")+(offer.Negotiated?" · 저장 대기":"");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                        Debug.Log("[Interaction] sponsor negotiation "+clock.ElapsedMilliseconds+" ms");
#endif
                    });
                negotiate.interactable=!offer.Negotiated;
                RuntimeUI.Button(card.transform, "계약 체결", _session.ClubColor, _white, new Vector2(0.50f, 0.06f), new Vector2(0.94f, 0.20f), Vector2.zero, Vector2.zero,
                    () => ShowConfirmModal("스폰서 계약", offer.Brand + " / " + offer.Months + "개월\n월 기본 보장액 " + Money2(offer.MonthlyGuaranteeEok) +
                        (offer.AttendanceBonusEok > 0 ? "\n관중 보너스 경기당 " + Money2(offer.AttendanceBonusEok) : ""), "체결", () =>
                        {
                            bool success = business.TrySign(offer, _session.Calendar.CurrentDate, out string reason);
                            if(success)QueueRecruitmentAutoSave(false);
                            ShowBusiness();
                            ShowModal(success ? "계약 체결 완료" : "계약 불가", success ? offer.Brand + "와 계약을 체결했습니다. · 저장 대기" : reason, "확인");
                        }));
            }
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(0.82f, 0.035f), new Vector2(0.965f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowSponsorDetail(SponsorContract c)
        {
            var t = c.Terms;
            ShowModal(t.Brand + " 계약", BusinessData.SlotName(t.Slot) + "\n" + c.Start.ToString("yyyy.MM.dd") + " ~ " + c.End.AddDays(-1).ToString("yyyy.MM.dd") +
                "\n월 기본액 " + Money2(t.MonthlyGuaranteeEok) + "\n관중 보너스 " + (t.AttendanceBonusEok == 0 ? "없음" : t.AttendanceThreshold.ToString("N0") + "명 이상 / " + Money2(t.AttendanceBonusEok)) +
                "\n\n계약 누적 발생액 " + Money2(c.FixedReceivedEok + c.BonusReceivedEok) + "\n그중 관중 보너스 " + Money2(c.BonusReceivedEok), "닫기");
        }

        private void ShowSponsorHistory()
        {
            var business = _session.Business; var date = _session.Calendar.CurrentDate;
            var dialog = RosterDialog("SponsorHistory", 0.13f, 0.10f);
            TradeLabel(dialog.transform, "스폰서 계약 이력", 34, _white, 0.035f, 0.88f, 0.965f, 0.98f, true);
            string[] headers = { "기업", "슬롯", "기간", "누적 발생", "상태" };
            float[] bounds = { 0f, .19f, .38f, .72f, .86f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "SponsorHeader", _panel2, new Vector2(0.035f, 0.77f), new Vector2(0.965f, 0.84f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, headers, bounds, true);
            var contracts = business.Contracts.OrderByDescending(c => c.Start).ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "SponsorHistoryRows", new Vector2(0.035f, 0.14f), new Vector2(0.965f, 0.76f), Vector2.zero, Vector2.zero, Mathf.Max(370f, contracts.Count * 59f));
            for (int i = 0; i < contracts.Count; i++)
            {
                var c = contracts[i]; var row = LeagueRow(content, i, c.Active(date), () => ShowSponsorDetail(c));
                LeagueColumns(row.transform, new[] { c.Terms.Brand, BusinessData.SlotName(c.Terms.Slot), c.Start.ToString("yy.MM.dd") + " ~ " + c.End.AddDays(-1).ToString("yy.MM.dd"),
                    Money2(c.FixedReceivedEok + c.BonusReceivedEok), c.Active(date) ? "계약 중" : "만료" }, bounds);
            }
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(0.82f, 0.035f), new Vector2(0.965f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowAttendanceRanking()
        {
            int year = _session.Calendar.CurrentDate.Year;
            var business = _session.Business;
            var dialog = RosterDialog("AttendanceRanking", 0.12f, 0.09f);
            TradeLabel(dialog.transform, year + "년 리그 홈 관중 순위", 34, _white, 0.035f, 0.88f, 0.965f, 0.98f, true);
            string[] headers = { "순위", "구단", "홈경기", "누적 관중", "평균", "점유율", "매진" };
            float[] bounds = { 0f, .075f, .28f, .39f, .56f, .72f, .86f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "RankingHeader", _panel2, new Vector2(0.035f, 0.77f), new Vector2(0.965f, 0.84f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, headers, bounds, true);
            var entries = business.Clubs.Select(c => business.YearTotals(year, c.ClubId)).OrderByDescending(m => m.AverageAttendance).ThenByDescending(m => m.Attendance).ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "AttendanceRows", new Vector2(0.035f, 0.13f), new Vector2(0.965f, 0.76f),
                Vector2.zero, Vector2.zero, Mathf.Max(490f, entries.Count * 59f));
            for (int i = 0; i < entries.Count; i++)
            {
                var m = entries[i]; var row = LeagueRow(content, i, m.ClubId == 0);
                LeagueColumns(row.transform, new[] { m.HomeGames == 0 ? "-" : (i + 1).ToString(), LeagueName(_session.League.Clubs[m.ClubId]), m.HomeGames.ToString(),
                    m.Attendance.ToString("N0"), m.AverageAttendance.ToString("N0"), (m.Occupancy * 100).ToString("0.0") + "%", m.Sellouts.ToString() }, bounds);
            }
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(0.82f, 0.035f), new Vector2(0.965f, 0.11f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void OpenFinanceHistory()
        {
            int year=Math.Min(_session.Calendar.CurrentDate.Year,DynastyEnding.LastYearFor(_session));
            ShowIncomeStatementHistory(false,year);
        }

        private void ShowIncomeStatementHistory(bool annual,int year)
        {
            var finance=_session.Finance;
            var now=_session.Calendar.CurrentDate;
            int currentYear=Math.Min(now.Year,DynastyEnding.LastYearFor(_session));
            var years=finance.Reports.Select(r=>r.Year).Concat(new[]{currentYear}).Distinct().OrderBy(y=>y).ToList();
            if(!years.Contains(year))year=years.Last();
            int index=years.IndexOf(year);
            var dialog=RosterDialog("FinanceHistory",.065f,.055f);
            TradeLabel(dialog.transform,"손익계산서",36,_white,.035f,.90f,.55f,.98f,true);
            RuntimeUI.Button(dialog.transform,"월별",!annual?_session.ClubColor:_panel2,_white,new Vector2(.59f,.91f),new Vector2(.765f,.98f),
                Vector2.zero,Vector2.zero,()=>ShowIncomeStatementHistory(false,year));
            RuntimeUI.Button(dialog.transform,"연별",annual?_session.ClubColor:_panel2,_white,new Vector2(.78f,.91f),new Vector2(.965f,.98f),
                Vector2.zero,Vector2.zero,()=>ShowIncomeStatementHistory(true,year));
            TradeLabel(dialog.transform,"실제 월간 결산 기준 · 행을 선택하면 항목별 수익·비용과 별도 현금 흐름을 확인",21,_muted,.035f,.835f,.965f,.90f);
            if(!annual)
            {
                var prev=RuntimeUI.Button(dialog.transform,"◀ 이전 연도",_panel2,_white,new Vector2(.035f,.755f),new Vector2(.22f,.825f),
                    Vector2.zero,Vector2.zero,()=>ShowIncomeStatementHistory(false,years[index-1]));
                var next=RuntimeUI.Button(dialog.transform,"다음 연도 ▶",_panel2,_white,new Vector2(.42f,.755f),new Vector2(.605f,.825f),
                    Vector2.zero,Vector2.zero,()=>ShowIncomeStatementHistory(false,years[index+1]));
                prev.interactable=index>0;next.interactable=index+1<years.Count;
                TradeLabel(dialog.transform,year+"년",25,_white,.245f,.755f,.405f,.825f,true);
                var ytd=finance.GetAnnualReport(year,out int settled);
                if(ytd!=null)
                    RuntimeUI.Button(dialog.transform,"연간 누계 "+StatementSigned(ytd.NetIncomeEok),_session.ClubColor,_white,new Vector2(.62f,.755f),new Vector2(.965f,.825f),
                        Vector2.zero,Vector2.zero,()=>ShowIncomeStatementDetail(ytd,true,settled,()=>ShowIncomeStatementHistory(false,year)));
                else TradeLabel(dialog.transform,"아직 결산 내역 없음",20,_muted,.62f,.755f,.965f,.825f);
            }
            else TradeLabel(dialog.transform,"연도별 결산 누계 · 12개월 미만은 해당 연도의 부분 실적",23,_white,.035f,.755f,.965f,.825f,true);

            string[] headers={annual?"연도":"월","결산 상태","영업수익","영업비용","영업손익","시설 투자","결산 현금"};
            float[] bounds={0f,.14f,.28f,.42f,.56f,.71f,.845f,1f};
            var header=RuntimeUI.Panel(dialog.transform,"FinanceHeader",_panel2,new Vector2(.035f,.68f),new Vector2(.965f,.74f),Vector2.zero,Vector2.zero);
            LeagueColumns(header.transform,headers,bounds,true);
            int count=annual?years.Count:12;
            var content=RuntimeUI.ScrollArea(dialog.transform,"FinanceRows",new Vector2(.035f,.13f),new Vector2(.965f,.67f),
                Vector2.zero,Vector2.zero,Mathf.Max(400f,count*59f));
            for(int i=0;i<count;i++)
            {
                int rowYear=annual?years[years.Count-1-i]:year;
                int month=annual?0:i+1;
                int settledMonths=0;
                var r=annual?finance.GetAnnualReport(rowYear,out settledMonths):finance.GetReport(rowYear,month);
                string period=annual?rowYear+"년":month+"월";
                string status=annual?settledMonths+"/12개월":
                    r!=null?"결산":new DateTime(rowYear,month,1)>now?"예정":rowYear==now.Year&&month==now.Month?"미결산":"기록 없음";
                Action detail=r==null?null:(Action)(()=>ShowIncomeStatementDetail(r,annual,annual?settledMonths:1,()=>ShowIncomeStatementHistory(annual,year)));
                var row=LeagueRow(content,i,false,detail);
                LeagueColumns(row.transform,new[]{period,status,r==null?"-":Money2(r.TotalRevenueEok),r==null?"-":Money2(r.TotalExpenseEok),
                    r==null?"-":StatementSigned(r.NetIncomeEok),r==null?"-":Money2(r.FacilityCapitalInvestmentEok),r==null?"-":Money2(r.CashAfterEok)},bounds,false,
                    r==null?_muted:r.NetIncomeEok>=0?_green:_white);
            }
            TradeLabel(dialog.transform,"시설 투자는 자본지출 · 영업손익과 별도",19,_muted,.035f,.025f,.76f,.10f);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.79f,.025f),new Vector2(.965f,.10f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private static string Money2(float v) => v.ToString("0.00") + "억";
        private static string StatementSigned(float v) => v.ToString("+0.00;-0.00;0.00")+"억";

        // Compact one-line metrics avoid the truncated values of shallow cards.
        private void DrawFinanceSummaryStrip(Transform parent,FinancePeriodBreakdown data,float bottom,float top)
        {
            string[] labels={"영업수익 "+Money2(data.OperatingRevenue),"영업비용 "+Money2(data.OperatingExpense),
                (data.IncludesUnsettled?"잠정 영업손익 ":"영업손익 ")+StatementSigned(data.OperatingNet)};
            for(int i=0;i<labels.Length;i++)
            {
                float x=.035f+i*.313f;
                var panel=RuntimeUI.Panel(parent,"FinanceMetric"+i,_panel2,new Vector2(x,bottom),new Vector2(x+.303f,top),Vector2.zero,Vector2.zero);
                var label=RuntimeUI.Label(panel.transform,labels[i],23,i==2?(data.OperatingNet>=0f?_green:new Color(1f,.60f,.48f)):_white,
                    TextAnchor.MiddleCenter,FontStyle.Bold,new Vector2(.025f,0),new Vector2(.975f,1),Vector2.zero,Vector2.zero);
                label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=23;
            }
        }

        private void DrawFinanceBreakdownList(Transform parent,string title,IReadOnlyList<FinanceBreakdownLine> operating,
            IReadOnlyList<FinanceBreakdownLine> direct,bool income,float left,float right,float bottom,float top)
        {
            var panel=RuntimeUI.Panel(parent,"Breakdown_"+title,_panel,new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero);
            TradeLabel(panel.transform,title,27,_white,.045f,.875f,.95f,.985f,true);
            var rows=new List<(string Label,float Amount,bool Header)>();
            void Section(string name,IReadOnlyList<FinanceBreakdownLine> items)
            {
                // Omit inactive and zero-value items instead of showing an
                // accounting list full of empty entries.
                var active=items.Where(x=>Math.Abs(x.AmountEok)>=.005f).OrderByDescending(x=>Math.Abs(x.AmountEok)).ToList();
                if(active.Count==0)return;
                rows.Add((name,items.Sum(x=>x.AmountEok),true));
                rows.AddRange(active.Select(x=>(x.Label,x.AmountEok,false)));
            }
            Section(income?"영업수익 합계":"영업비용 합계",operating);
            Section(income?"별도 현금 유입 합계":"별도 직접·투자 지출 합계",direct);
            if(rows.Count==0){TradeLabel(panel.transform,"해당 기간 기록 없음",22,_muted,.045f,.70f,.95f,.85f);return;}
            const float height=45f;
            var content=RuntimeUI.ScrollArea(panel.transform,"FinanceBreakdownRows",new Vector2(.025f,.025f),new Vector2(.975f,.865f),
                Vector2.zero,Vector2.zero,Mathf.Max(1f,rows.Count*height));
            for(int i=0;i<rows.Count;i++)
            {
                var item=rows[i];float y=-i*height;
                var row=RuntimeUI.Panel(content,"BreakdownRow"+i,item.Header?_panel2:i%2==0?_panel:_bg,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(0,y-height+2f),new Vector2(0,y));
                var name=TradeLabel(row.transform,item.Label,item.Header?21:20,item.Header?_white:_muted,item.Header ? .025f : .055f,0,.69f,1,item.Header);
                var amount=RuntimeUI.Label(row.transform,Money2(item.Amount),22,income?_green:_white,TextAnchor.MiddleRight,FontStyle.Bold,
                    new Vector2(.70f,0),new Vector2(.97f,1),Vector2.zero,Vector2.zero);
                name.resizeTextForBestFit=true;name.resizeTextMinSize=15;name.resizeTextMaxSize=item.Header?21:20;
                amount.resizeTextForBestFit=true;amount.resizeTextMinSize=15;amount.resizeTextMaxSize=22;
            }
        }

        private void ShowFinanceDetail(MonthlyFinanceReport r)
            =>ShowIncomeStatementDetail(r,false,1,()=>ShowIncomeStatementHistory(false,r.Year));

        private void ShowIncomeStatementDetail(MonthlyFinanceReport r,bool annual,int settledMonths,Action back)
        {
            var dialog=RosterDialog("IncomeStatement",.075f,.045f);
            string period=annual?r.Year+"년":r.MonthLabel;
            string coverage=annual?"결산된 "+settledMonths+"/12개월 합계"+(settledMonths<12?" (부분 실적)":""):"확정 월간 결산";
            TradeLabel(dialog.transform,period+" 손익계산서",36,_white,.035f,.90f,.965f,.98f,true);
            TradeLabel(dialog.transform,coverage+" · 단위: 억 원",22,_muted,.035f,.84f,.965f,.90f);
            DateTime from=new DateTime(r.Year,annual?1:r.Month,1);
            DateTime through=annual?new DateTime(r.Year,12,31):from.AddMonths(1).AddDays(-1);
            var breakdown=_session.Finance.PeriodBreakdown(_session,from,through,false,true);
            DrawFinanceSummaryStrip(dialog.transform,breakdown,.755f,.83f);
            DrawFinanceBreakdownList(dialog.transform,"수익 항목",breakdown.Revenue,breakdown.DirectIncome,true,.035f,.49f,.17f,.743f);
            DrawFinanceBreakdownList(dialog.transform,"지출 항목",breakdown.Expense,breakdown.DirectExpense,false,.505f,.965f,.17f,.743f);
            string note="결산 후 현금 "+Money2(r.CashAfterEok)+" · 별도 현금 흐름은 영업손익 제외";
            if(breakdown.IncompleteReceiptHistory)note+="\n이전 저장의 원장 시작 전 거래 일부는 미집계될 수 있습니다.";
            TradeLabel(dialog.transform,note,19,_muted,.035f,.10f,.965f,.16f);
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.79f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

    }
}

