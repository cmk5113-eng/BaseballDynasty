using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _draftFilter;
        private int DraftScoutEvaluation => ScoutingData.FieldEvaluation(_session);
        private int DraftNegotiation => _session.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50;
        private string DraftBonus(float eok) => eok.ToString("0.00", CultureInfo.InvariantCulture) + "억";

        private void OpenDraftMarket()
        {
            _draftFilter = 0;
            ShowDraftMarket();
        }

        private void ShowDraftMarket()
        {
            ClearScreen();
            var draft = _session.Draft;
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "DraftTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "신인 드래프트", 28, _white, 0.03f, 0f, 0.42f, 1f, true);
            BindRecruitmentDateLabel(TradeLabel(top.transform, FormatDate(_session.Calendar.CurrentDate), 20, _muted, 0.36f, 0f, 0.63f, 1f), false);
            var classReport = RuntimeUI.Button(top.transform, "신인 분석", _panel2, _white,
                new Vector2(0.64f, 0.16f), new Vector2(0.80f, 0.84f), Vector2.zero, Vector2.zero,
                () => ShowModal(draft.ClassYear + " 신인 분석", draft.RemainingClassReport(DraftScoutEvaluation), "닫기"));
            classReport.GetComponentInChildren<Text>().fontSize = 22;
            RuntimeUI.Button(top.transform, "시장 복귀", _session.ClubColor, _white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowTransferMarket);

            var main = RuntimeUI.Panel(_screen.transform, "DraftMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));
            TradeLabel(main.transform, draft.ClassYear + " 신인 드래프트", 40, _white, 0.035f, 0.9f, 0.74f, 0.98f, true);
            string phase = draft.Complete ? "지명 종료 · 계약 협상 가능" : draft.InProgress ?
                draft.CurrentRound + "R / 전체 " + draft.NextOverall + "순위 / " + (draft.IsOwnTurn ? "우리 구단 차례" : draft.ClubName(draft.CurrentClub, _session.ClubName)) :
                FormatDate(DraftMarket.EventDate(draft.ClassYear - 1)) + " 개최 예정 · 사전 스카우팅";
            TradeLabel(main.transform, phase, 23, draft.IsOwnTurn ? _green : _muted, 0.035f, 0.84f, 0.74f, 0.90f);
            RuntimeUI.Button(main.transform, "지명 기록", _panel2, _white,
                new Vector2(0.72f, 0.88f), new Vector2(0.835f, 0.96f), Vector2.zero, Vector2.zero, () => ShowDraftHistory(false));
            int pending = draft.History.Count(p => p.IsOwn && p.Status == DraftPickStatus.Pending);
            RuntimeUI.Button(main.transform, "신인 계약 (" + pending + ")", _session.ClubColor, _white,
                new Vector2(0.845f, 0.88f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, () => ShowDraftHistory(true));

            AddMetricCard(main.transform, "잔여 유망주", draft.Prospects.Count + "명", "초기 200명", 0.035f, 0.71f, 0.255f, 0.82f);
            AddMetricCard(main.transform, "지명 진행", draft.PicksMade + " / 110", "11라운드 / 10구단", 0.272f, 0.71f, 0.492f, 0.82f);
            AddMetricCard(main.transform, "우리 지명순번", draft.OwnOrder + "번째", draft.OrderFromLeagueResults ? "직전 시즌 실제 순위 역순" : "초기 전력 기준 가상 순위", 0.509f, 0.71f, 0.729f, 0.82f);
            AddMetricCard(main.transform, "국내 선수단", DraftMarket.DomesticCount(_session.Roster) + " / 68명",
                "현금 " + FormatMoney(_session.Finance.CashEok), 0.746f, 0.71f, 0.965f, 0.82f);

            string[] filters = { "전체", "투수", "야수", "2세 선수" };
            for (int i = 0; i < filters.Length; i++)
            {
                int filter = i;
                float x = 0.035f + i * 0.12f;
                RuntimeUI.Button(main.transform, filters[i], _draftFilter == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.638f), new Vector2(x + 0.11f, 0.692f), Vector2.zero, Vector2.zero,
                    () => { _draftFilter = filter; ShowDraftMarket(); });
            }
            TradeLabel(main.transform, "추가 관찰 " + draft.ObservationPriceEok.ToString("0.000", CultureInfo.InvariantCulture) + "억 / 2회", 16, _muted, 0.52f, 0.64f, 0.715f, 0.692f);
            var header = RuntimeUI.Panel(main.transform, "DraftHeader", _panel2,
                new Vector2(0.035f, 0.578f), new Vector2(0.715f, 0.627f), Vector2.zero, Vector2.zero);
            TradeLabel(header.transform, "순위 / 선수", 18, _muted, 0.025f, 0, 0.28f, 1, true);
            TradeLabel(header.transform, "출신 / 나이", 18, _muted, 0.29f, 0, 0.50f, 1, true);
            TradeLabel(header.transform, "아마추어 성적", 18, _muted, 0.51f, 0, 0.79f, 1, true);
            TradeLabel(header.transform, "현재 / 잠재", 18, _muted, 0.80f, 0, 0.98f, 1, true);
            var prospects = draft.Prospects.FindAll(c => _draftFilter == 0 ||
                (_draftFilter == 1 && c.Player.IsPitcher) || (_draftFilter == 2 && !c.Player.IsPitcher) ||
                (_draftFilter == 3 && c.Player.LegacyFather != null));
            var content = RuntimeUI.ScrollArea(main.transform, "ProspectList",
                new Vector2(0.035f, 0.035f), new Vector2(0.715f, 0.57f), Vector2.zero, Vector2.zero, Mathf.Max(450f, prospects.Count * 64f));
            if (prospects.Count == 0)
                TradeLabel(content, _draftFilter == 3 ? "올해 남아 있는 야구인 2세 유망주가 없습니다." : "해당 유망주가 없습니다.",
                    22, _muted, .03f,.83f,.97f,.98f);
            for (int i = 0; i < prospects.Count; i++)
            {
                var c = prospects[i];
                float y = -i * 64f;
                var row = RuntimeUI.Button(content, "", i % 2 == 0 ? _panel : _panel2, _white,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 60f), new Vector2(0, y), () => ShowDraftProspect(c));
                var father = c.Player.LegacyFather;
                TradeLabel(row.transform, c.PublicRank + "  " + c.Player.Name + "  " + c.Player.PrimaryPosition +
                    (father == null ? "" : "\n" + father.Name + "의 아들"), father == null ? 20 : 17,
                    father == null ? _white : _green, 0.025f, 0, 0.28f, 1, true);
                TradeLabel(row.transform, c.School + " / " + c.Player.Age, 18, _muted, 0.29f, 0, 0.50f, 1);
                TradeLabel(row.transform, c.AmateurStats, 17, _muted, 0.51f, 0, 0.79f, 1);
                var rating = draft.StarRating(c, DraftScoutEvaluation);
                DrawScoutStars(row.transform, rating.Current, .80f, .50f, .98f, .98f);
                DrawScoutStars(row.transform, rating.Potential, .80f, .02f, .98f, .50f);
            }

            var rail = RuntimeUI.Panel(main.transform, "DraftOrder", _panel, new Vector2(0.73f, 0.035f), new Vector2(0.965f, 0.692f), Vector2.zero, Vector2.zero);
            TradeLabel(rail.transform, "라운드별 지명 순서", 25, _white, 0.06f, 0.89f, 0.94f, 0.99f, true);
            for (int i = 0; i < draft.Order.Count; i++)
            {
                var club = draft.Order[i];
                float upper = 0.87f - i * 0.052f;
                bool current = draft.InProgress && draft.PicksMade % DraftMarket.ClubCount == i;
                TradeLabel(rail.transform, (i + 1) + ". " + draft.ClubName(club, _session.ClubName),
                    19, current ? _green : club == null ? _white : _muted, 0.06f, upper - 0.05f, 0.94f, upper, current || club == null);
            }
            TradeLabel(rail.transform, "직전 지명", 22, _white, 0.06f, 0.27f, 0.94f, 0.344f, true);
            var last = draft.History.LastOrDefault(p => p.ClassYear == draft.ClassYear);
            string recent = last == null ? "대기 중" : last.Overall + "순위  " + (last.Prospect == null ? "패스" : last.Prospect.Player.Name + " " + last.Prospect.Player.PrimaryPosition) +
                "\n" + draft.ClubName(last.Club, _session.ClubName);
            TradeLabel(rail.transform, recent, 20, _muted, 0.06f, 0.17f, 0.94f, 0.27f);
            var delegateButton = RuntimeUI.Button(rail.transform, "남은 지명 단장 일임", _session.ClubColor, _white,
                new Vector2(0.05f, 0.09f), new Vector2(0.95f, 0.16f), Vector2.zero, Vector2.zero, ConfirmDraftDelegation);
            delegateButton.GetComponentInChildren<Text>().fontSize = 20;
            delegateButton.interactable = draft.IsOwnTurn;
            var pass = RuntimeUI.Button(rail.transform, "이번 순번 패스", _panel2, _white,
                new Vector2(0.05f, 0.015f), new Vector2(0.95f, 0.08f), Vector2.zero, Vector2.zero,
                () => ShowConfirmModal("지명권 포기", "이번 순번을 사용하지 않겠습니까?", "패스", () => { draft.PassOwn(); AutoSaveAfterDraft(); ShowDraftMarket(); }));
            pass.GetComponentInChildren<Text>().fontSize = 19;
            pass.interactable = draft.IsOwnTurn;
        }

        private void ConfirmDraftDelegation()
        {
            ShowConfirmModal("드래프트 위임", "남은 순번은 단장이 평가와 포지션 수요를 바탕으로 지명합니다.\n계약금은 신인 계약 화면에서 직접 승인합니다.", "일임",
                () => { _session.Draft.DelegateRemaining(DraftScoutEvaluation); AutoSaveAfterDraft(); ShowDraftMarket(); });
        }

        private void ShowDraftProspect(DraftProspect c)
        {
            CloseModal();
            var draft = _session.Draft;
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "ProspectDetail", _panel,
                new Vector2(0.20f, 0.13f), new Vector2(0.80f, 0.87f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, c.Player.Name + "  /  " + c.Player.PrimaryPosition, 38, _white, 0.05f, 0.88f, 0.95f, 0.97f, true);
            var father = c.Player.LegacyFather;
            DrawCandidatePortrait(dialog.transform,c.Player,.05f,father == null ? .59f : .65f,.26f,.88f);
            if (father != null)
                RuntimeUI.Button(dialog.transform, "부친 커리어", _panel2, _white,
                    new Vector2(.05f,.585f), new Vector2(.26f,.645f),Vector2.zero,Vector2.zero,
                    () => ShowCareerPlayer(father, false, () => ShowDraftProspect(c)));
            TradeLabel(dialog.transform, "공개 순위 " + c.PublicRank + "위  ·  " + c.School + " (" + c.Education + ")  ·  " +
                c.Player.Age + "세  ·  " + c.Player.HandednessLabel, 24, _muted, 0.29f, 0.80f, 0.95f, 0.88f);
            TradeLabel(dialog.transform, father == null ? "아마추어 시즌 성적" : "야구인 2세 · " + father.Name + "의 아들",
                24, father == null ? _white : _green, 0.29f, 0.70f, 0.95f, 0.79f, true);
            TradeLabel(dialog.transform, c.AmateurStats, 30, _white, 0.29f, 0.60f, 0.95f, 0.70f);
            var rating = draft.StarRating(c, DraftScoutEvaluation);
            StarCard(dialog.transform, "현재 기량 추정", rating.Current, "정확한 능력은 비공개", .05f, .42f, .32f, .57f);
            StarCard(dialog.transform, "잠재력 추정", rating.Potential, "성장 상한의 추정치", .365f, .42f, .635f, .57f);
            AddMetricCard(dialog.transform, "평가 신뢰도", draft.Confidence(c, DraftScoutEvaluation), "관찰 " + c.ObservationLevel + "/2", 0.68f, 0.42f, 0.95f, 0.57f);
            TradeLabel(dialog.transform, (father == null ? "" : c.Player.FamilySummary + "\n") +
                draft.DetailedGrades(c, DraftScoutEvaluation) + "\n특수능력: " + c.Player.SpecialSkillText +
                "\n\n추정치는 스카우트 능력과 관찰 횟수에 따라 실제 능력과 차이가 있습니다.", 22, _muted, 0.05f, 0.16f, 0.95f, 0.39f);
            var observe = RuntimeUI.Button(dialog.transform, "추가 관찰 " + draft.ObservationPriceEok.ToString("0.000", CultureInfo.InvariantCulture) + "억", _panel2, _white,
                new Vector2(0.05f, 0.045f), new Vector2(0.37f, 0.13f), Vector2.zero, Vector2.zero, () =>
                {
                    string failure = draft.Observe(c);
                    if (failure != null) { ShowModal("관찰 불가", failure, "확인"); return; }
                    ShowDraftProspect(c);
                });
            observe.interactable = !draft.Complete && c.ObservationLevel < 2;
            var pick = RuntimeUI.Button(dialog.transform, "지명 확정", _session.ClubColor, _white,
                new Vector2(0.45f, 0.045f), new Vector2(0.70f, 0.13f), Vector2.zero, Vector2.zero, () =>
                ShowConfirmModal("신인 지명", draft.CurrentRound + "라운드 / " + draft.NextOverall + "순위\n" + c.Player.Name +
                    " 선수를 지명하시겠습니까?\n선택 후 변경할 수 없습니다.", "지명", () =>
                    {
                        string error = draft.SelectOwn(c);
                        if (error == null) AutoSaveAfterDraft();
                        RefreshPagePreservingScroll(ShowDraftMarket);
                        if (error != null) ShowModal("지명 불가", error, "확인");
                    }));
            pick.interactable = draft.IsOwnTurn;
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.73f, 0.045f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero, () => RefreshPagePreservingScroll(ShowDraftMarket));
        }

        private void ShowDraftHistory(bool ownOnly)
        {
            CloseModal();
            var draft = _session.Draft;
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "DraftHistory", _panel,
                new Vector2(0.12f, 0.08f), new Vector2(0.88f, 0.92f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, ownOnly ? "우리 구단 신인 지명 및 계약" : "리그 전체 지명 기록", 34, _white, 0.04f, 0.89f, 0.96f, 0.98f, true);
            TradeLabel(dialog.transform, ownOnly ? "계약금 협상 후 훈련 선수단 2군에 합류 · 입단 연도부터 연봉 반영" : "최신 지명부터 표시 / 패스 및 계약 여부 포함",
                21, _muted, 0.04f, 0.82f, 0.96f, 0.89f);
            var records = draft.History.Where(p => !ownOnly || p.IsOwn).Reverse().ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "DraftRecords", new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.80f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, records.Count * 72f));
            if (records.Count == 0) TradeLabel(content, "아직 지명 기록이 없습니다.", 25, _muted, 0.02f, 0.82f, 0.98f, 1f);
            for (int i = 0; i < records.Count; i++)
            {
                var pick = records[i];
                float y = -i * 72f;
                var row = RuntimeUI.Panel(content, "DraftPickRow", i % 2 == 0 ? _panel2 : _bg, new Vector2(0, 1), new Vector2(1, 1),
                    new Vector2(0, y - 68f), new Vector2(0, y));
                TradeLabel(row.transform, pick.ClassYear + "  " + pick.Round + "R / " + pick.Overall + "번",
                    20, _muted, 0.02f, 0, 0.18f, 1, true);
                TradeLabel(row.transform, draft.ClubName(pick.Club, _session.ClubName), 20, _muted, 0.19f, 0, 0.37f, 1);
                TradeLabel(row.transform, pick.Prospect == null ? "패스" : pick.Prospect.Player.Name + "  " + pick.Prospect.Player.PrimaryPosition +
                    (pick.Prospect.Player.LegacyFather == null ? "" : " (2세)"),
                    22, _white, 0.38f, 0, 0.59f, 1, true);
                TradeLabel(row.transform, pick.Status == DraftPickStatus.Signed ? "계약금 " + DraftBonus(pick.PaidBonusEok) :
                    pick.Status == DraftPickStatus.Pending ? "희망 " + DraftBonus(pick.AskingBonusEok) : pick.StatusLabel, 20, _muted, 0.60f, 0, 0.79f, 1);
                if (pick.IsOwn && pick.Status == DraftPickStatus.Pending)
                    RuntimeUI.Button(row.transform, "계약 협상", _session.ClubColor, _white,
                        new Vector2(0.81f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero, () => ShowDraftContract(pick));
                else TradeLabel(row.transform, pick.StatusLabel, 20, pick.Status == DraftPickStatus.Signed ? _green : _muted, 0.81f, 0, 0.98f, 1);
            }
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.80f, 0.04f), new Vector2(0.96f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowDraftContract(DraftPick pick)
        {
            CloseModal();
            var draft = _session.Draft;
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "DraftContract", _panel,
                new Vector2(0.23f, 0.16f), new Vector2(0.77f, 0.84f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, pick.Prospect.Player.Name + " 입단 협상", 36, _white, 0.05f, 0.87f, 0.95f, 0.97f, true);
            TradeLabel(dialog.transform, pick.ClassYear + "년 신인 · " + pick.Round + "라운드 / 전체 " + pick.Overall + "순위\n희망 계약금 " +
                DraftBonus(pick.AskingBonusEok) + " / 신인 연봉 " + DraftBonus(DraftMarket.RookieSalaryEok) +
                "\n교섭권 기한: " + FormatDate(pick.RightsDeadline), 23, _muted, 0.05f, 0.62f, 0.95f, 0.85f);
            TradeLabel(dialog.transform, "제안 계약금 (억 원)", 21, _white, 0.05f, 0.53f, 0.95f, 0.61f, true);
            var input = RuntimeUI.Input(dialog.transform, "계약금", new Vector2(0.05f, 0.40f), new Vector2(0.50f, 0.52f), Vector2.zero, Vector2.zero);
            input.text = pick.AskingBonusEok.ToString("0.00", CultureInfo.InvariantCulture);
            TradeLabel(dialog.transform, "보유 현금 " + FormatMoney(_session.Finance.CashEok) +
                "\n국내 선수 " + DraftMarket.DomesticCount(_session.Roster) + "/68명", 21, _muted, 0.55f, 0.40f, 0.95f, 0.52f);
            var feedback = TradeLabel(dialog.transform, "계약금은 즉시 지급하고 입단 연도부터 연봉을 반영합니다.", 21, _muted, 0.05f, 0.17f, 0.95f, 0.37f);
            RuntimeUI.Button(dialog.transform, "제안 및 계약", _session.ClubColor, _white,
                new Vector2(0.05f, 0.04f), new Vector2(0.36f, 0.13f), Vector2.zero, Vector2.zero, () =>
                {
                    if (!float.TryParse(input.text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float bonus))
                    {
                        feedback.text = "계약금을 숫자로 입력하세요.";
                        return;
                    }
                    string error = draft.ReviewContract(pick, bonus, DraftNegotiation, _session.Calendar.CurrentDate);
                    if (error != null) { feedback.text = error; return; }
                    ShowConfirmModal("입단 계약 확정", pick.Prospect.Player.Name + " 선수와 계약금 " + DraftBonus(bonus) +
                        " 및 연봉 " + DraftBonus(DraftMarket.RookieSalaryEok) + "으로 계약하시겠습니까?", "확정", () =>
                        {
                            string result = draft.SignOwn(pick, bonus, DraftNegotiation, _session.Calendar.CurrentDate);
                            if (result != null) { ShowDraftContract(pick); return; }
                            string saved = QueueRecruitmentAutoSave();
                            ShowDraftMarket();
                            if (!TryShowJoiningCeremony(new[] { pick.Prospect.Player }, saved))
                                ShowModal("신인 계약 완료", pick.Prospect.Player.Name + " 선수가 2군에 합류했습니다.\n계약금: " + DraftBonus(bonus) + saved, "확인");
                        });
                });
            RuntimeUI.Button(dialog.transform, "교섭권 포기", _panel2, _white,
                new Vector2(0.40f, 0.04f), new Vector2(0.67f, 0.13f), Vector2.zero, Vector2.zero, () =>
                ShowConfirmModal("교섭권 포기", "이 선수의 계약교섭권을 포기하시겠습니까? 되돌릴 수 없습니다.", "포기",
                    () => { draft.DeclineOwn(pick); AutoSaveAfterDraft(); ShowDraftHistory(true); }));
            RuntimeUI.Button(dialog.transform, "목록", _panel2, _white,
                new Vector2(0.72f, 0.04f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero, () => ShowDraftHistory(true));
        }
    }
}
