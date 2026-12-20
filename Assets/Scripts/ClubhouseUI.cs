using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _clubhouseTab, _clubhouseFilter;
        private string _clubhouseNotice = "";

        private void OpenClubhouseCenter()
        {
            _clubhouseTab = 0; _clubhouseFilter = 0; _clubhouseNotice = "";
            _session.Clubhouse.CaptureRosters(_session, _session.Calendar.CurrentDate);
            ShowClubhouseCenter();
        }

        private void ShowClubhouseCenter()
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            var roster = RosterManagement.Players(s.Roster).Where(p => !p.Retired && p.DraftEntrySeason <= date.Year).ToList();
            var leaders = ClubhouseData.Leaders(s.Roster);
            int concerns = roster.Count(p => ClubhouseData.Profile(p).Unrest >= 35f);
            int requests = roster.Count(p => ClubhouseData.Profile(p).TradeRequest);
            var dialog = RosterDialog("Clubhouse", .075f, .045f);
            TradeLabel(dialog.transform, "선수단 분위기", 36, _white, .035f, .92f, .965f, .985f, true);
            TradeLabel(dialog.transform, "프런트 면담과 소통 관리 · 엔트리 및 경기 기용은 감독 권한", 21, _muted, .035f, .87f, .96f, .92f);
            AddMetricCard(dialog.transform, "1군 팀 케미스트리", ClubhouseData.Cohesion(s.Roster).ToString("0") + " / 100",
                ClubhouseData.MoraleLabel(ClubhouseData.Cohesion(s.Roster)), .035f, .735f, .25f, .865f);
            AddMetricCard(dialog.transform, "2군 팀 케미스트리", ClubhouseData.Cohesion(s.Roster, true).ToString("0") + " / 100",
                "육성 분위기", .265f, .735f, .48f, .865f);
            AddMetricCard(dialog.transform, "선수 불만", concerns + "명", "이적 요청 " + requests + "명", .495f, .735f, .71f, .865f);
            AddMetricCard(dialog.transform, "라커룸 리더", leaders.Count == 0 ? "-" : string.Join(" · ", leaders.Select(p => p.Name)),
                "베테랑 리더 그룹", .725f, .735f, .965f, .865f);

            RuntimeUI.Button(dialog.transform, "선수별 상태", _clubhouseTab == 0 ? s.ClubColor : _panel2, _white,
                new Vector2(.035f, .66f), new Vector2(.185f, .725f), Vector2.zero, Vector2.zero,
                () => { _clubhouseTab = 0; ShowClubhouseCenter(); });
            RuntimeUI.Button(dialog.transform, "면담·불만 기록", _clubhouseTab == 1 ? s.ClubColor : _panel2, _white,
                new Vector2(.195f, .66f), new Vector2(.365f, .725f), Vector2.zero, Vector2.zero,
                () => { _clubhouseTab = 1; ShowClubhouseCenter(); });
            if (_clubhouseTab == 0)
            {
                string[] labels = { "전체", "1군", "2군", "불만 선수" };
                RuntimeUI.Button(dialog.transform, labels[_clubhouseFilter], _panel2, _white,
                    new Vector2(.375f, .66f), new Vector2(.515f, .725f), Vector2.zero, Vector2.zero,
                    () => { _clubhouseFilter = (_clubhouseFilter + 1) % labels.Length; ShowClubhouseCenter(); });
            }
            string meetingProblem = s.Clubhouse.MeetingProblem(date);
            var meeting = RuntimeUI.Button(dialog.transform, meetingProblem == null ? "선수단 간담회" : "간담회 대기 중",
                _panel2, _white, new Vector2(.755f, .66f), new Vector2(.965f, .725f), Vector2.zero, Vector2.zero,
                () => ShowConfirmModal("선수단 간담회", "구단주·프런트가 공통 목표와 어려움을 공유합니다. 45일에 한 번 진행할 수 있습니다.", "진행", () =>
                {
                    string error = s.Clubhouse.TeamMeeting(s, date);
                    _clubhouseNotice = error ?? "선수단 간담회 완료 · 사기와 조직 분위기를 개선했습니다.";
                    ShowClubhouseCenter();
                }));
            meeting.interactable = meetingProblem == null;
            TradeLabel(dialog.transform, "개별 면담 " + s.Clubhouse.TalksRemaining(date) + " / 4회 남음", 19, _muted, .53f, .66f, .745f, .725f);
            if (_clubhouseTab == 0)
            {
                var players = roster.Where(p => _clubhouseFilter == 0 || _clubhouseFilter == 1 && s.Roster.FirstTeam.Contains(p) ||
                    _clubhouseFilter == 2 && s.Roster.SecondTeam.Contains(p) || _clubhouseFilter == 3 && ClubhouseData.Profile(p).Unrest >= 35f)
                    .OrderByDescending(p => ClubhouseData.Profile(p).TradeRequest).ThenByDescending(p => ClubhouseData.Profile(p).Unrest)
                    .ThenBy(p => p.JerseyNumber).ToList();
                string[] headers = { "선수", "성격", "기대 역할", "사기", "감독 관계", "불만", "최근 1/2군 G" };
                float[] bounds = { 0, .17f, .30f, .45f, .55f, .67f, .85f, 1f };
                var content = CareerTable(dialog.transform, headers, bounds, players.Count, .65f);
                for (int i = 0; i < players.Count; i++)
                {
                    var p = players[i]; var m = ClubhouseData.Profile(p);
                    var row = LeagueRow(content, i, m.TradeRequest, () => ShowClubhousePlayer(p, returnToList: RememberModalScroll(ShowClubhouseCenter)));
                    LeagueColumns(row.transform, new[] { "#" + p.JerseyNumber + " " + p.Name, ClubhouseData.PersonalityLabel(p), ClubhouseData.RoleLabel(m.Role),
                        ClubhouseData.MoraleLabel(m.Morale), ClubhouseData.TrustLabel(m.ManagerTrust), ClubhouseData.ConcernLabel(m),
                        m.LastFirstAppearances + "/" + m.LastFarmAppearances }, bounds, false, m.Unrest >= 62f ? new Color(1f, .66f, .43f) : _white);
                }
                if (players.Count == 0) TradeLabel(content, "해당하는 선수가 없습니다.", 23, _muted, .02f, .83f, .98f, .99f);
            }
            else
            {
                var events = s.Clubhouse.History.Where(e => e.ClubId == 0).Reverse().Take(150).ToList();
                float[] bounds = { 0, .15f, .34f, .53f, 1f };
                var content = CareerTable(dialog.transform, new[] { "날짜", "선수", "유형", "내용" }, bounds, events.Count, .65f);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    var row = LeagueRow(content, i, false);
                    LeagueColumns(row.transform, new[] { e.Date.ToString("yyyy.MM.dd"), e.Player?.Name ?? "선수단", e.Kind, e.Detail }, bounds);
                }
                if (events.Count == 0) TradeLabel(content, "아직 기록된 면담이나 불만이 없습니다.", 23, _muted, .02f, .83f, .98f, .99f);
            }
            TradeLabel(dialog.transform, _clubhouseNotice.Length == 0 ? "선수를 선택해 출전 기대 및 개별 면담을 확인하세요." : _clubhouseNotice,
                19, _muted, .035f, .025f, .76f, .095f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f),
                Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowClubhousePlayer(PlayerData player, string notice = "", Action returnToList = null)
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            s.Clubhouse.CaptureRosters(s, date);
            var m = ClubhouseData.Profile(player);
            var dialog = RosterDialog("PlayerPsychology", .13f, .055f);
            TradeLabel(dialog.transform, player.Name + " · " + player.PrimaryPosition + " · 심리 및 면담", 36, _white, .035f, .91f, .96f, .985f, true);
            TradeLabel(dialog.transform, ClubhouseData.RoleLabel(m.Role) + "   /   " + (s.Roster.FirstTeam.Contains(player) ? "1군 소속" : s.Roster.SecondTeam.Contains(player) ? "2군 소속" : "미소속"),
                23, _muted, .035f, .85f, .965f, .91f);
            AddMetricCard(dialog.transform, "성격", ClubhouseData.PersonalityLabel(player), "스카우트 관찰 성향", .035f, .70f, .255f, .83f);
            AddMetricCard(dialog.transform, "사기", ClubhouseData.MoraleLabel(m.Morale), "경기·훈련 컨디션", .27f, .70f, .49f, .83f);
            AddMetricCard(dialog.transform, "감독 신뢰", ClubhouseData.TrustLabel(m.ManagerTrust), "기용·소통 관계", .505f, .70f, .725f, .83f);
            AddMetricCard(dialog.transform, "불만 상태", m.TradeRequest ? "이적 요청" : m.Unrest >= 62f ? "심각" : m.Unrest >= 35f ? "불만" : "안정",
                ClubhouseData.ConcernLabel(m), .74f, .70f, .965f, .83f);
            var report = RuntimeUI.Panel(dialog.transform, "PsychReport", _panel2, new Vector2(.035f, .47f), new Vector2(.965f, .685f), Vector2.zero, Vector2.zero);
            TradeLabel(report.transform, "최근 정기 평가", 25, _white, .03f, .74f, .96f, .96f, true);
            string usage = "1군 " + m.LastFirstAppearances + "경기" + (player.IsPitcher && player.PrimaryPosition == "SP" ? " (선발 " + m.LastFirstStarts + ")" : "") +
                " / 건강한 1군 경기 " + m.LastFirstGames + "  ·  2군 " + m.LastFarmAppearances + "경기";
            TradeLabel(report.transform, usage, 22, _white, .03f, .48f, .97f, .72f);
            TradeLabel(report.transform, m.LastReport + " / " + ClubhouseData.ConcernLabel(m), 23, _muted, .03f, .19f, .97f, .47f);
            TradeLabel(report.transform, "최근 면담 " + (m.LastConversation == default ? "-" : m.LastConversation.ToString("yyyy.MM.dd")), 18, _muted, .03f, .02f, .96f, .20f);

            string[] names = { "격려", "출전 역할 면담", "육성 계획 공유", "감독과 중재" };
            string[] details = { "사기 회복", "기대 역할 조율", "성장 방향 논의", "감독 신뢰 회복" };
            for (int i = 0; i < names.Length; i++)
            {
                var action = (ClubhouseTalk)i; float x = .035f + .235f * i;
                var b = RuntimeUI.Button(dialog.transform, names[i], s.ClubColor, _white,
                    new Vector2(x, .32f), new Vector2(x + .22f, .42f), Vector2.zero, Vector2.zero, () =>
                    {
                        string error = s.Clubhouse.Talk(s, player, date, action, out string result);
                        ShowClubhousePlayer(player, error ?? result, returnToList);
                    });
                b.interactable = s.Clubhouse.TalkProblem(s, player, date, action) == null;
                TradeLabel(dialog.transform, details[i], 20, _muted, x, .265f, x + .22f, .32f);
            }
            string problem = s.Clubhouse.TalkProblem(s, player, date, ClubhouseTalk.Encourage);
            TradeLabel(dialog.transform, notice.Length > 0 ? notice : problem ?? "월 4회 · 동일 선수 30일 재면담 제한. 기용 약속이 아닌 대화와 관계 개선입니다.",
                21, _muted, .035f, .105f, .965f, .25f);
            RuntimeUI.Button(dialog.transform, returnToList == null ? "선수단 분위기" : "목록으로", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.28f, .095f),
                Vector2.zero, Vector2.zero, returnToList ?? (Action)ShowClubhouseCenter);
            RuntimeUI.Button(dialog.transform, "선수 정보", _panel2, _white, new Vector2(.55f, .025f), new Vector2(.75f, .095f),
                Vector2.zero, Vector2.zero, () => ShowPlayerDetail(player, returnToList));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.77f, .025f), new Vector2(.965f, .095f),
                Vector2.zero, Vector2.zero, returnToList ?? (Action)CloseModal);
        }
    }
}
