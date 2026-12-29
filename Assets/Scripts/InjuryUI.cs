using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private bool _medicalHistory;
        private Color MedicalWarning => new Color(1f, 0.66f, 0.38f);

        private void ShowInjuryCenter()
        {
            DateTime date = _session.Calendar.CurrentDate;
            var medical = _session.Injuries;
            var active = medical.OwnActive(date).OrderBy(e => e.ExpectedReturn).ToList();
            var history = medical.History.Where(e => e.ClubIdAtInjury == 0 || medical.CurrentClubId(e.Player) == 0)
                .OrderByDescending(e => e.Start).ToList();
            var rows = _medicalHistory ? history : active;
            var dialog = CreateWorkspacePage(MainSection.Roster, 3, "MedicalCenter", "선수단 / 메디컬");
            RecordTutorial(TutorialAction.Medical);
            TradeLabel(dialog.transform, "메디컬센터", 36, _white, 0.04f, 0.91f, 0.96f, 0.98f, true);
            var director = _session.Staff.GetByRole(StaffRole.MedicalDirector);
            TradeLabel(dialog.transform, FormatDate(date) + "  ·  시설 Lv." + _session.Facilities.LevelAt(FacilityKind.Medical, date) +
                "  ·  의료팀장 " + (director == null ? "공석" : director.Name), 22, _muted, 0.04f, 0.85f, 0.96f, 0.91f);
            AddMetricCard(dialog.transform, "출전 불가", active.Count + "명", "치료 및 등록 대기", 0.04f, 0.68f, 0.335f, 0.84f);
            AddMetricCard(dialog.transform, "부상자 명단", active.Count(e => e.OnInjuredList(date)) + "명", "정규시즌 등록 인정", 0.352f, 0.68f, 0.647f, 0.84f);
            AddMetricCard(dialog.transform, "시즌 복귀", history.Count(e => e.ActualReturn.HasValue && e.ActualReturn.Value.Year == date.Year && e.ActualReturn.Value <= date) + "건",
                "출전 가능 판정", 0.665f, 0.68f, 0.96f, 0.84f);

            RuntimeUI.Button(dialog.transform, "현재 부상", !_medicalHistory ? _session.ClubColor : _panel2, _white,
                new Vector2(0.04f, 0.59f), new Vector2(0.22f, 0.665f), Vector2.zero, Vector2.zero,
                () => { _medicalHistory = false; ShowInjuryCenter(); });
            RuntimeUI.Button(dialog.transform, "전체 이력", _medicalHistory ? _session.ClubColor : _panel2, _white,
                new Vector2(0.23f, 0.59f), new Vector2(0.41f, 0.665f), Vector2.zero, Vector2.zero,
                () => { _medicalHistory = true; ShowInjuryCenter(); });
            SupportButton(dialog.transform,"특별 회복 프로그램",.65f,.59f,.96f,.665f,()=>OpenPremiumSupportCenter(0,ShowInjuryCenter));
            TradeLabel(dialog.transform,"선택 시 재활 기록",19,_muted,.43f,.59f,.64f,.665f);
            var header = RuntimeUI.Panel(dialog.transform, "MedicalHeader", _panel2, new Vector2(0.04f, 0.525f),
                new Vector2(0.96f, 0.58f), Vector2.zero, Vector2.zero);
            float[] bounds = { 0f, 0.19f, 0.40f, 0.52f, 0.66f, 0.81f, 1f };
            LeagueColumns(header.transform, new[] { "선수", "진단", "발생", "복귀", "상태", "방침" }, bounds, true, _muted);
            var content = RuntimeUI.ScrollArea(dialog.transform, "MedicalRows", new Vector2(0.04f, 0.12f),
                new Vector2(0.96f, 0.52f), Vector2.zero, Vector2.zero, Mathf.Max(360f, rows.Count * 59f));
            if (rows.Count == 0) TradeLabel(content, _medicalHistory ? "부상 이력이 없습니다." : "현재 출전 불가 선수가 없습니다.", 23, _muted, 0.025f, 0.82f, 0.97f, 0.98f);
            for (int i = 0; i < rows.Count; i++)
            {
                var e = rows[i];
                bool unavailable = e.Unavailable(date);
                string state = unavailable ? (!e.NeedsRehab(date) ? "복귀 대기" : e.OnInjuredList(date) ? "부상자 명단" : "치료·재활") : "복귀 완료";
                var row = LeagueRow(content, i, unavailable, () => ShowInjuryDetail(e));
                LeagueColumns(row.transform, new[] { DisplayPlayerName(e.Player) + " " + e.Player.PrimaryPosition,
                    e.Diagnosis + " / " + InjuryData.SeverityLabel(e.Severity), e.Start.ToString("yy/M/d"),
                    (e.ActualReturn ?? e.ExpectedReturn).ToString("yy/M/d"), state, InjuryData.PlanLabel(e.Plan) }, bounds, false, unavailable ? MedicalWarning : _white);
            }
            RuntimeUI.Button(dialog.transform, "1군", _session.ClubColor, _white,
                new Vector2(0.79f, 0.025f), new Vector2(0.96f, 0.095f), Vector2.zero, Vector2.zero, () => SetRosterLevel(RosterLevel.FirstTeam));
        }

        private void ShowInjuryDetail(InjuryEpisode episode, Action back = null)
        {
            DateTime date = _session.Calendar.CurrentDate;
            var medical = _session.Injuries;
            bool current = episode.Unavailable(date);
            bool manageable = current && episode.NeedsRehab(date) && medical.CurrentClubId(episode.Player) == 0;
            var dialog = RosterDialog("MedicalDetail", 0.16f, 0.10f);
            TradeLabel(dialog.transform, DisplayPlayerName(episode.Player) + "  ·  " + episode.Player.PrimaryPosition, 37, _white, 0.05f, 0.89f, 0.95f, 0.98f, true);
            TradeLabel(dialog.transform, episode.Diagnosis + "  /  " + InjuryData.SeverityLabel(episode.Severity) + "  /  " +
                InjuryData.OriginLabel(episode.Origin) + (episode.Recurrence ? "  ·  재부상" : ""), 26, MedicalWarning, 0.05f, 0.80f, 0.95f, 0.89f, true);
            string il = episode.ListDays == 0 ? "해당 없음" : episode.ListDays + "일  (" + episode.ILStart.Value.ToString("M/d") + " ~ " + episode.ILEnd.Value.AddDays(-1).ToString("M/d") + ")";
            AddMetricCard(dialog.transform, "부상 발생", episode.Start.ToString("yyyy-MM-dd"), InjuryData.OriginLabel(episode.Origin) + " 중 발생", 0.05f, 0.63f, 0.33f, 0.79f);
            AddMetricCard(dialog.transform, current ? "복귀 예정" : "복귀 가능일", (episode.ActualReturn ?? episode.ExpectedReturn).ToString("yyyy-MM-dd"),
                current ? "치료 및 명단 기간 반영" : "치료·등록 조건 충족", 0.36f, 0.63f, 0.64f, 0.79f);
            AddMetricCard(dialog.transform, "치료 진행률", Mathf.RoundToInt(episode.Progress * 100f) + "%", InjuryData.PlanLabel(episode.Plan), 0.67f, 0.63f, 0.95f, 0.79f);
            TradeLabel(dialog.transform, "부상자 명단: " + il + "  ·  " + (current ? medical.Status(episode.Player, date) : "복귀 완료"), 22, _white, 0.05f, 0.54f, 0.95f, 0.62f);
            TradeLabel(dialog.transform, "치료 완료 예정 " + episode.ExpectedMedicalReturn.ToString("yyyy-MM-dd") +
                "  ·  " + (current ? "재부상 위험 " + medical.RecurrenceRiskLabel(episode.Player, date) : "복귀 기록") +
                "  ·  최근 3년 부상 부담 " + PlayerAging.BurdenLabel(PlayerAging.Burden(episode.Player, medical, date)), 20, _muted, 0.05f, 0.47f, 0.95f, 0.54f);
            TradeLabel(dialog.transform, "재활 방침", 25, _white, 0.05f, 0.39f, 0.95f, 0.47f, true);
            var plans = new[] { RehabPlan.Protection, RehabPlan.Standard, RehabPlan.Intensive };
            string[] descriptions = { "복귀는 늦지만 재부상 위험 감소", "회복 속도와 위험의 균형", "복귀 단축 · 재부상 위험 증가" };
            for (int i = 0; i < plans.Length; i++)
            {
                var plan = plans[i];
                float x = 0.05f + i * 0.305f;
                var button = RuntimeUI.Button(dialog.transform, InjuryData.PlanLabel(plan), episode.Plan == plan ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.29f), new Vector2(x + 0.285f, 0.38f), Vector2.zero, Vector2.zero,
                    () => { if (medical.TrySetPlan(episode.Player, plan, date, out string reason)) { AutoSaveReport(); ShowInjuryDetail(episode,back); }
                            else ShowModal("방침 변경 불가", reason, "확인"); });
                button.interactable = manageable;
                TradeLabel(dialog.transform, descriptions[i], 18, _muted, x, 0.20f, x + 0.285f, 0.29f);
            }
            TradeLabel(dialog.transform, manageable ? "부상자 명단 기간이 끝나도 치료가 남으면 출전할 수 없습니다. 복귀 후 1군 편성은 감독이 결정합니다." :
                "치료가 종료되었거나 소속 선수가 아니므로 재활 방침을 변경할 수 없습니다.", 19, _muted, 0.05f, 0.11f, 0.95f, 0.19f);
            RuntimeUI.Button(dialog.transform, back==null?"메디컬 목록":"선수 프로필", _session.ClubColor, _white,
                new Vector2(0.74f, 0.025f), new Vector2(0.95f, 0.105f), Vector2.zero, Vector2.zero, back??(Action)(() => RefreshPagePreservingScroll(ShowInjuryCenter)));
        }
    }
}
