using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int RosterNegotiation => _session.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50;
        private static string ExactEok(float value) => value.ToString("0.00", CultureInfo.InvariantCulture) + "억";

        private GameObject RosterDialog(string name, float left = 0.18f, float bottom = 0.12f)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            return RuntimeUI.Panel(_modalLayer.transform, name, _panel, new Vector2(left, bottom),
                new Vector2(1f - left, 1f - bottom), Vector2.zero, Vector2.zero);
        }

        private void ShowRosterControl()
        {
            var management = _session.RosterManagement;
            var dialog = RosterDialog("RosterControl");
            var manager = _session.Staff.GetByRole(StaffRole.Manager);
            var development = _session.Staff.GetByRole(StaffRole.DevelopmentDirector);
            TradeLabel(dialog.transform, "선수단 운영", 36, _white, 0.05f, 0.88f, 0.95f, 0.97f, true);
            TradeLabel(dialog.transform, "감독: " + (manager == null ? "공석 / 대행 체제" : manager.Name + "  평가 " + manager.GetGrade(manager.PlayerEvaluation)) +
                "  ·  육성팀장: " + (development == null ? "공석" : development.Name + "  육성 " + development.GetGrade(development.Development)),
                24, _muted, 0.05f, 0.80f, 0.95f, 0.88f);
            AddMetricCard(dialog.transform, "1군 등록", _session.Roster.FirstTeam.Count + " / " + RosterManagement.FirstTeamLimit(_session.Calendar.CurrentDate),
                "감독이 편성", 0.05f, 0.64f, 0.33f, 0.78f);
            AddMetricCard(dialog.transform, "국내 선수", RosterManagement.DomesticCount(_session.Roster) + " / 68", "국내 소속 선수", 0.36f, 0.64f, 0.64f, 0.78f);
            AddMetricCard(dialog.transform, "연봉 협상", management.PendingCount + "명", "만료 계약 대상", 0.67f, 0.64f, 0.95f, 0.78f);
            TradeLabel(dialog.transform, "구단 육성 방침", 26, _white, 0.05f, 0.55f, 0.95f, 0.63f, true);
            var policies = new[] { DevelopmentPolicy.Balanced, DevelopmentPolicy.Youth, DevelopmentPolicy.Recovery };
            string[] notes = { "표준 훈련과 피로 관리", "젊은 선수 성장 및 기회 확대", "피로 회복과 기량 유지 우선" };
            for (int i = 0; i < policies.Length; i++)
            {
                var selected = policies[i];
                float x = 0.05f + i * 0.305f;
                RuntimeUI.Button(dialog.transform, RosterManagement.PolicyLabel(selected), management.Policy == selected ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.44f), new Vector2(x + 0.285f, 0.54f), Vector2.zero, Vector2.zero,
                    () => { management.Policy = selected; ShowRosterControl(); });
                TradeLabel(dialog.transform, notes[i], 18, _muted, x, 0.36f, x + 0.285f, 0.44f);
            }
            TradeLabel(dialog.transform, "감독은 기량 추정, 피로, 포지션 수요를 판단해 1군을 구성합니다. 선수 배치는 감독 권한이며 구단주는 육성 방침을 설정합니다.",
                21, _muted, 0.05f, 0.23f, 0.95f, 0.34f);
            RuntimeUI.Button(dialog.transform, "감독 재편 요청", _session.ClubColor, _white,
                new Vector2(0.05f, 0.12f), new Vector2(0.33f, 0.22f), Vector2.zero, Vector2.zero, () =>
                {
                    string result = management.ReviewOwn(_session.Calendar.CurrentDate);
                    ShowRoster();
                    ShowModal("감독 보고", result, "확인");
                });
            RuntimeUI.Button(dialog.transform, "연봉 협상 목록", _panel2, _white,
                new Vector2(0.36f, 0.12f), new Vector2(0.64f, 0.22f), Vector2.zero, Vector2.zero, ShowRenewalList);
            RuntimeUI.Button(dialog.transform, "운영 기록", _panel2, _white,
                new Vector2(0.67f, 0.12f), new Vector2(0.95f, 0.22f), Vector2.zero, Vector2.zero, ShowRosterHistory);
            RuntimeUI.Button(dialog.transform, "퓨처스리그", _panel2, _white,
                new Vector2(0.05f, 0.025f), new Vector2(0.33f, 0.10f), Vector2.zero, Vector2.zero, OpenFutures);
            RuntimeUI.Button(dialog.transform, "육성 센터", _panel2, _white,
                new Vector2(0.36f, 0.025f), new Vector2(0.64f, 0.10f), Vector2.zero, Vector2.zero, OpenDevelopmentCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.77f, 0.025f), new Vector2(0.95f, 0.10f), Vector2.zero, Vector2.zero, () => ShowRoster());
        }

        private void ShowPlayerTraining(PlayerData player)
        {
            if (!_session.RosterManagement.Owns(player)) return;
            var dialog = RosterDialog("PlayerTraining");
            TradeLabel(dialog.transform, player.Name + " 육성 리포트", 35, _white, 0.05f, 0.88f, 0.95f, 0.97f, true);
            TradeLabel(dialog.transform, player.PrimaryPosition + " / " + player.Age + "세  ·  팀 육성 방침: " +
                RosterManagement.PolicyLabel(_session.RosterManagement.Policy), 24, _muted, 0.05f, 0.79f, 0.95f, 0.88f);
            AddMetricCard(dialog.transform, "컨디션", RosterManagement.ConditionLabel(player), "일정 진행에 따라 변화", 0.05f, 0.62f, 0.33f, 0.77f);
            AddMetricCard(dialog.transform, "최근 훈련", player.LatestTrainingReport, "수치 대신 정성 평가", 0.36f, 0.62f, 0.64f, 0.77f);
            AddMetricCard(dialog.transform, "훈련 중점", RosterManagement.FocusLabel(player), "코치 훈련 배분", 0.67f, 0.62f, 0.95f, 0.77f);
            TradeLabel(dialog.transform, player.GetVisibleSummary() + "\n" + player.GetScoutingComment(), 22, _muted, 0.05f, 0.40f, 0.95f, 0.60f);
            TradeLabel(dialog.transform, "개인별 훈련 요청", 25, _white, 0.05f, 0.31f, 0.95f, 0.39f, true);
            var choices = RosterManagement.FocusOptions(player);
            for (int i = 0; i < choices.Length; i++)
            {
                int focus = i;
                float x = 0.05f + i * 0.184f;
                var button = RuntimeUI.Button(dialog.transform, choices[i],
                    player.TrainingFocus == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.19f), new Vector2(x + 0.168f, 0.30f), Vector2.zero, Vector2.zero,
                    () => { player.TrainingFocus = focus; AutoSaveReport(); ShowPlayerTraining(player); });
                button.GetComponentInChildren<Text>().fontSize = 22;
            }
            RuntimeUI.Button(dialog.transform, "훈련 강도·이력", _panel2, _white,
                new Vector2(0.05f, 0.04f), new Vector2(0.42f, 0.13f), Vector2.zero, Vector2.zero, () => ShowDevelopmentProgram(player));
            var move = RuntimeUI.Button(dialog.transform, _session.Roster.FirstTeam.Contains(player) ? "강등 검토 요청" : "승격 검토 요청", _session.ClubColor, _white,
                new Vector2(0.45f, 0.04f), new Vector2(0.73f, 0.13f), Vector2.zero, Vector2.zero, () =>
                {
                    string result = _session.RosterManagement.RequestPlayerMove(player, _session.Calendar.CurrentDate);
                    ShowPlayerTraining(player);
                    ShowModal("감독 결정", result, "확인");
                });
            move.GetComponentInChildren<Text>().fontSize = 22;
            RuntimeUI.Button(dialog.transform, "선수 상세", _panel2, _white,
                new Vector2(0.75f, 0.04f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero, () => ShowPlayerDetail(player));
        }

        private void ShowRenewalList()
        {
            var dialog = RosterDialog("RenewalList", 0.14f, 0.09f);
            TradeLabel(dialog.transform, "비FA 연봉 협상", 36, _white, 0.045f, 0.89f, 0.95f, 0.97f, true);
            TradeLabel(dialog.transform, "1년 계약 갱신 · 최저연봉 0.33억 · 개막일까지 미협상 선수는 단장이 자동 갱신합니다.",
                22, _muted, 0.045f, 0.82f, 0.95f, 0.89f);
            var management = _session.RosterManagement;
            var pending = RosterManagement.Players(_session.Roster).Where(p => p.RenewalPendingSeason > 0).OrderByDescending(p => p.SalaryEok).ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "RenewalRows", new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.80f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, pending.Count * 64f));
            if (pending.Count == 0)
                TradeLabel(content, "현재 협상할 만료 계약이 없습니다.", 25, _muted, 0.025f, 0.83f, 0.95f, 1f);
            for (int i = 0; i < pending.Count; i++)
            {
                var p = pending[i];
                float y = -i * 64f;
                var row = RuntimeUI.Panel(content, "RenewalRow", i % 2 == 0 ? _panel2 : _bg,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 60f), new Vector2(0, y));
                TradeLabel(row.transform, p.Name + "  " + p.PrimaryPosition + " / " + p.Age + "세", 22, _white, 0.025f, 0, 0.40f, 1, true);
                TradeLabel(row.transform, p.RenewalPendingSeason + "년 / 기존 " + p.SalaryLabel, 20, _muted, 0.40f, 0, 0.68f, 1);
                TradeLabel(row.transform, "희망 " + ExactEok(RosterManagement.AskingSalary(p)), 20, _white, 0.68f, 0, 0.82f, 1);
                var button = RuntimeUI.Button(row.transform, "협상", _session.ClubColor, _white,
                    new Vector2(0.84f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero, () => ShowPlayerRenewal(p));
                button.GetComponentInChildren<Text>().fontSize = 22;
            }
            var auto = RuntimeUI.Button(dialog.transform, "남은 협상 일임", _session.ClubColor, _white,
                new Vector2(0.045f, 0.035f), new Vector2(0.30f, 0.12f), Vector2.zero, Vector2.zero,
                () => ShowConfirmModal("일괄 연봉 갱신", "단장이 미협상 선수의 희망 연봉으로 1년 계약을 갱신합니다.", "일임", () =>
                {
                    int count = management.AutoRenewAll(_session.Calendar.CurrentDate);
                    ShowRoster();
                    ShowModal("연봉 협상 완료", count + "명과 1년 계약을 갱신했습니다.", "확인");
                }));
            auto.interactable = pending.Count > 0;
            RuntimeUI.Button(dialog.transform, "운영 메뉴", _panel2, _white,
                new Vector2(0.77f, 0.035f), new Vector2(0.955f, 0.12f), Vector2.zero, Vector2.zero, ShowRosterControl);
        }

        private void ShowPlayerRenewal(PlayerData player)
        {
            if (!_session.RosterManagement.Owns(player)) return;
            var dialog = RosterDialog("PlayerRenewal", 0.23f, 0.17f);
            TradeLabel(dialog.transform, player.Name + " 연봉 협상", 36, _white, 0.05f, 0.87f, 0.95f, 0.97f, true);
            float asking = RosterManagement.AskingSalary(player);
            TradeLabel(dialog.transform, player.RenewalPendingSeason + "년 1년 계약\n현재 연봉 " + player.SalaryLabel +
                " / 희망 연봉 " + ExactEok(asking) + "\n직전 시즌 등록 " + player.LastSeasonRegistrationDays + "일",
                25, _muted, 0.05f, 0.63f, 0.95f, 0.85f);
            TradeLabel(dialog.transform, "제안 연봉 (억 원)", 22, _white, 0.05f, 0.53f, 0.95f, 0.62f, true);
            var input = RuntimeUI.Input(dialog.transform, "연봉", new Vector2(0.05f, 0.40f), new Vector2(0.48f, 0.52f), Vector2.zero, Vector2.zero);
            input.text = asking.ToString("0.00", CultureInfo.InvariantCulture);
            TradeLabel(dialog.transform, "단장 협상 능력에 따라 희망 연봉보다 낮은 제안도 수락할 수 있습니다.", 20, _muted,
                0.53f, 0.40f, 0.95f, 0.52f);
            var feedback = TradeLabel(dialog.transform, "연봉은 월별 재무 정산에 반영됩니다.", 22, _muted, 0.05f, 0.17f, 0.95f, 0.37f);
            RuntimeUI.Button(dialog.transform, "협상 요청", _session.ClubColor, _white,
                new Vector2(0.05f, 0.04f), new Vector2(0.34f, 0.135f), Vector2.zero, Vector2.zero, () =>
                {
                    if (!float.TryParse(input.text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float salary))
                    {
                        feedback.text = "연봉을 숫자로 입력하세요.";
                        return;
                    }
                    string failure = _session.RosterManagement.ReviewRenewal(player, salary, RosterNegotiation, _session.Calendar.CurrentDate);
                    if (failure != null) { feedback.text = failure; return; }
                    ShowConfirmModal("계약 갱신", player.Name + " 선수와 연봉 " + ExactEok(salary) + "으로 1년 계약을 갱신합니다.", "확정", () =>
                    {
                        string result = _session.RosterManagement.Renew(player, salary, RosterNegotiation, _session.Calendar.CurrentDate);
                        ShowRoster();
                        ShowModal(result == null ? "연봉 재계약 완료" : "재계약 실패", result ?? player.Name + " / " + ExactEok(salary), "확인");
                    });
                });
            RuntimeUI.Button(dialog.transform, "선수 상세", _panel2, _white,
                new Vector2(0.38f, 0.04f), new Vector2(0.65f, 0.135f), Vector2.zero, Vector2.zero, () => ShowPlayerDetail(player));
            RuntimeUI.Button(dialog.transform, "협상 목록", _panel2, _white,
                new Vector2(0.68f, 0.04f), new Vector2(0.95f, 0.135f), Vector2.zero, Vector2.zero, ShowRenewalList);
        }

        private void ConfirmPlayerRelease(PlayerData player)
        {
            var management = _session.RosterManagement;
            string failure = management.CanRelease(player, _session.Calendar.CurrentDate);
            if (failure != null)
            {
                ShowModal("방출 불가", failure, "확인");
                return;
            }
            float cost = management.ReleaseCost(player, _session.Calendar.CurrentDate);
            ShowConfirmModal("선수 방출", player.Name + " 선수의 계약을 종료하시겠습니까?\n잔여 보장연봉 정산 " + ExactEok(cost) +
                "\n" + (player.IsForeignPlayer ? "외국인 보유 슬롯이 해제됩니다." : "선수는 트라이아웃 시장에 편입됩니다.") +
                "\n※ 프로토타입은 잔여 보장연봉 전액 정산 방식을 사용합니다.", "방출", () =>
                {
                    string result = management.Release(player, _session.Calendar.CurrentDate);
                    ShowRoster();
                    ShowModal(result == null ? "방출 완료" : "방출 실패", result ?? player.Name + " 계약 종료 / " + ExactEok(cost) + " 정산", "확인");
                });
        }

        private void ShowRosterHistory()
        {
            var dialog = RosterDialog("RosterHistory", 0.15f, 0.09f);
            TradeLabel(dialog.transform, "선수단 운영 기록", 36, _white, 0.045f, 0.89f, 0.95f, 0.97f, true);
            var history = _session.RosterManagement.History;
            var content = RuntimeUI.ScrollArea(dialog.transform, "RosterHistoryRows", new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.87f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, history.Count * 96f));
            if (history.Count == 0) TradeLabel(content, "아직 운영 기록이 없습니다.", 24, _muted, 0.02f, 0.82f, 0.95f, 1);
            for (int i = 0; i < history.Count; i++)
            {
                var record = history[history.Count - i - 1];
                float y = -i * 96f;
                var row = RuntimeUI.Panel(content, "RosterHistoryRow", _panel2,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 90f), new Vector2(0, y));
                TradeLabel(row.transform, FormatDate(record.Date) + "  ·  " + record.Title, 22, _white, 0.025f, 0.52f, 0.98f, 1f, true);
                TradeLabel(row.transform, record.Detail, 20, _muted, 0.025f, 0.06f, 0.98f, 0.52f);
            }
            RuntimeUI.Button(dialog.transform, "운영 메뉴", _panel2, _white,
                new Vector2(0.77f, 0.035f), new Vector2(0.955f, 0.12f), Vector2.zero, Vector2.zero, ShowRosterControl);
        }
    }
}
