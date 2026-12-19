using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenManagerCenter()
        {
            var dialog = RosterDialog("ManagerCenter", .075f, .055f);
            TradeLabel(dialog.transform, "감독 전술 및 경기 운용", 38, _white, .035f, .92f, .965f, .985f, true);
            TradeLabel(dialog.transform, "구단주가 감독을 선임합니다. 실제 타순·투수 운용·작전 선택은 감독의 권한입니다.", 22, _muted, .035f, .86f, .965f, .92f);
            var league = _session.League;
            var plan = ManagerTactics.ForClub(league.Clubs[0], _session.Staff);
            AddMetricCard(dialog.transform, "우리 감독", plan.ManagerName, plan.StyleLabel, .035f, .71f, .265f, .84f);
            AddMetricCard(dialog.transform, "선발 운용", plan.RotationSize + "인 로테이션", "선발 인내 " + ManagerTactics.Rate(plan.StarterPatience), .28f, .71f, .5f, .84f);
            AddMetricCard(dialog.transform, "불펜·대타", ManagerTactics.Rate(plan.BullpenAggression), "야수 교체 " + ManagerTactics.Rate(plan.BenchUse), .515f, .71f, .73f, .84f);
            AddMetricCard(dialog.transform, "주루·번트", ManagerTactics.Rate(plan.Steal), "희생번트 " + ManagerTactics.Rate(plan.Bunt), .745f, .71f, .965f, .84f);
            string[] headers = { "구단", "감독 유형", "선발", "교체", "매치업", "도루", "번트", "장타" };
            float[] bounds = { 0, .21f, .40f, .49f, .60f, .70f, .80f, .90f, 1f };
            var content = CareerTable(dialog.transform, headers, bounds, league.Clubs.Count, .69f);
            for (int i = 0; i < league.Clubs.Count; i++)
            {
                var team = league.Clubs[i]; var m = ManagerTactics.ForClub(team, _session.Staff);
                var row = LeagueRow(content, i, team.Id == 0, () => ShowManagerTeam(team));
                LeagueColumns(row.transform, new[] { LeagueName(team), m.StyleLabel, m.RotationSize + "인",
                    ManagerTactics.Rate(m.BenchUse), ManagerTactics.Rate(m.Platoon), ManagerTactics.Rate(m.Steal),
                    ManagerTactics.Rate(m.Bunt), ManagerTactics.Rate(m.Power) }, bounds);
            }
            TradeLabel(dialog.transform, "구단 선택 → 최근 경기와 감독의 실제 결정을 확인", 20, _muted, .035f, .025f, .75f, .095f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowManagerTeam(LeagueClub team)
        {
            var plan = ManagerTactics.ForClub(team, _session.Staff);
            var dialog = RosterDialog("ManagerTeam", .075f, .055f);
            TradeLabel(dialog.transform, LeagueName(team) + " · " + plan.ManagerName, 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, plan.StyleLabel + " / " + plan.RotationSize + "인 선발 / 선발 인내 " + ManagerTactics.Rate(plan.StarterPatience) +
                " / 불펜 " + ManagerTactics.Rate(plan.BullpenAggression), 22, _muted, .035f, .845f, .965f, .91f);
            var regular = _session.League.Seasons.SelectMany(s => s.Schedule.Concat(s.Postseason?.Series.SelectMany(x => x.Games) ?? Enumerable.Empty<BallGame>()));
            var games = regular.Where(g => g.Played && g.Involves(team.Id) && g.TacticalReport != null)
                .OrderByDescending(g => g.Date).Take(30).ToList();
            int changes = games.Sum(g => g.TacticalReport.Events.Count(e => e.ClubId == team.Id && e.Kind == "투수 교체"));
            int bench = games.Sum(g => g.TacticalReport.Events.Count(e => e.ClubId == team.Id && (e.Kind == "대타" || e.Kind == "대주자" || e.Kind == "대수비")));
            int tactics = games.Sum(g => g.TacticalReport.Events.Count(e => e.ClubId == team.Id && (e.Kind == "도루" || e.Kind == "도루 실패" || e.Kind == "희생번트" || e.Kind == "고의4구")));
            AddMetricCard(dialog.transform, "표본 경기", games.Count + "경기", "최근 최대 30경기", .035f, .705f, .25f, .835f);
            AddMetricCard(dialog.transform, "투수 교체", changes + "회", "실제 경기 기록", .265f, .705f, .48f, .835f);
            AddMetricCard(dialog.transform, "야수 교체", bench + "회", "대타·대주자·수비", .495f, .705f, .71f, .835f);
            AddMetricCard(dialog.transform, "작전 실행", tactics + "회", "도루·번트·고의4구", .725f, .705f, .965f, .835f);
            string[] headers = { "일자", "상대", "결과", "선발 투수", "선발 이닝 / 투구", "교체·작전" };
            float[] bounds = { 0, .15f, .35f, .46f, .65f, .82f, 1f };
            var content = CareerTable(dialog.transform, headers, bounds, games.Count, .69f);
            for (int i = 0; i < games.Count; i++)
            {
                var g = games[i]; bool home = g.Home.Id == team.Id;
                var pitcher = (home ? g.HomePitchers : g.AwayPitchers).FirstOrDefault(x => x.Starts > 0);
                int ownRuns = home ? g.HomeRuns : g.AwayRuns, otherRuns = home ? g.AwayRuns : g.HomeRuns;
                var row = LeagueRow(content, i, ownRuns > otherRuns, () => ShowTacticsReport(g));
                LeagueColumns(row.transform, new[] { g.Date.ToString("yyyy.MM.dd"), LeagueName(home ? g.Away : g.Home), ownRuns + ":" + otherRuns,
                    pitcher?.Player.Name ?? "-", pitcher == null ? "-" : pitcher.IP + "IP / " + pitcher.Pitches,
                    g.TacticalReport.Events.Count(e => e.ClubId == team.Id) + "건" }, bounds);
            }
            if (games.Count == 0) TradeLabel(content, "v0.23 이후 진행된 경기가 없습니다.", 24, _muted, .02f, .83f, .98f, .99f);
            RuntimeUI.Button(dialog.transform, "감독 비교", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.23f, .095f), Vector2.zero, Vector2.zero, OpenManagerCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowTacticsReport(BallGame game)
        {
            if (game.TacticalReport == null) { ShowModal("전술 기록 없음", "v0.23 이전 경기입니다.", "확인"); return; }
            var report = game.TacticalReport;
            var dialog = RosterDialog("GameTactics", .075f, .055f);
            TradeLabel(dialog.transform, LeagueName(game.Away) + "  " + game.AwayRuns + " : " + game.HomeRuns + "  " + LeagueName(game.Home),
                36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, game.Date.ToString("yyyy.MM.dd") + " · " + (game.IsFutures ? "퓨처스" : "1군") + " · 실제 전술 기록",
                22, _muted, .035f, .85f, .965f, .91f);
            AddMetricCard(dialog.transform, "원정 감독", report.Away?.StyleLabel ?? "-", report.Away?.ManagerName ?? "-", .035f, .705f, .48f, .835f);
            AddMetricCard(dialog.transform, "홈 감독", report.Home?.StyleLabel ?? "-", report.Home?.ManagerName ?? "-", .495f, .705f, .965f, .835f);
            float[] bounds = { 0, .10f, .27f, .43f, .52f, 1f };
            var content = CareerTable(dialog.transform, new[] { "이닝", "구단", "결정", "점수차", "내용" }, bounds, report.Events.Count, .69f);
            for (int i = 0; i < report.Events.Count; i++)
            {
                var e = report.Events[i]; var row = LeagueRow(content, i, e.ClubId == 0);
                LeagueColumns(row.transform, new[] { e.Inning + (e.Top ? "초" : "말"), LeagueName(_session.League.Clubs[e.ClubId]),
                    e.Kind, e.Lead.ToString("+0;-0;0"), e.Detail }, bounds);
            }
            if (report.Events.Count == 0) TradeLabel(content, "기록할 교체나 작전이 없었습니다.", 23, _muted, .02f, .83f, .98f, .99f);
            RuntimeUI.Button(dialog.transform, "박스스코어", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.23f, .095f), Vector2.zero, Vector2.zero, () => ShowBoxScore(game));
            RuntimeUI.Button(dialog.transform, "감독 비교", _panel2, _white, new Vector2(.25f, .025f), new Vector2(.44f, .095f), Vector2.zero, Vector2.zero, OpenManagerCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
