using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private IEnumerable<BallGame> DashboardGames(LeagueSeason season)
        {
            foreach (var game in season.Schedule.Where(g => g.Involves(0))) yield return game;
            var bracket = season.Postseason;
            if (bracket == null) yield break;
            foreach (var game in bracket.Tiebreakers.Where(g => g.Involves(0))) yield return game;
            foreach (var series in bracket.Series)
                foreach (var game in series.Games.Where(g => g.Involves(0))) yield return game;
            if (bracket.NextTiebreaker != null && bracket.NextTiebreaker.Involves(0)) yield return bracket.NextTiebreaker;
            var next = bracket.Current?.NextGame;
            if (next != null && next.Involves(0)) yield return next;
        }

        private string Opponent(BallGame game) => LeagueName(game.Home.Id == 0 ? game.Away : game.Home);
        private string OwnScore(BallGame game) => (game.Home.Id == 0 ? game.HomeRuns : game.AwayRuns) + " : " +
            (game.Home.Id == 0 ? game.AwayRuns : game.HomeRuns);

        private GameObject DashboardCard(Transform parent, string name, string title, float x1, float y1, float x2, float y2,
            string action, Action onClick)
        {
            var card = RuntimeUI.Panel(parent, name, _panel, new Vector2(x1, y1),
                new Vector2(x2, y2), Vector2.zero, Vector2.zero);
            TradeLabel(card.transform, title, 30, _white, .05f, .80f, name=="NextMatch"?.40f:.68f, .96f, true);
            if (onClick != null)
            {
                var b = RuntimeUI.Button(card.transform, action, _panel2, _white,
                    new Vector2(.70f, .82f), new Vector2(.95f, .95f), Vector2.zero, Vector2.zero, onClick);
                b.GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 20;
            }
            return card;
        }

        private void DrawDashboard()
        {
            if (DynastyEnding.IsComplete(_session)) { DrawDynastyArchive(); return; }
            var date = _session.Calendar.CurrentDate;
            _session.Newsroom.Synchronize(_session, date);
            _session.Board.Ensure(_session, date);
            var page = CreateWorkspacePage(MainSection.Home, -1, "Dashboard", "홈");
            TradeLabel(page.transform, _session.ClubName + "  /  " + date.Year + " 시즌 · " + _session.Calendar.GetPhaseLabel(),
                36, _white, .035f, .90f, .965f, .985f, true);
            var nextCard = DashboardCard(page.transform, "NextMatch", "다음 경기", .035f, .50f, .49f, .885f,
                "일정", OpenLeagueSchedule);
            SupportButton(nextCard.transform,"특별지원",.42f,.82f,.69f,.95f,
                ()=>OpenPremiumSupportCenter(3,()=>{CloseModal();ShowHome();}));
            var resultCard = DashboardCard(page.transform, "RecentResults", "최근 경기 결과", .51f, .50f, .965f, .885f,
                "경기 기록", OpenLeagueSchedule);
            var eventsCard = DashboardCard(page.transform, "UpcomingEvents", "주요 일정", .035f, .055f, .49f, .475f,
                "시즌 일정", ShowSeasonMilestones);
            var expiryCard = DashboardCard(page.transform, "ExpiringContracts", "곧 만료되는 계약", .51f, .055f, .965f, .475f,
                "전체 보기", ShowExpiringContracts);

            var season = _session.League.Current;
            var next = DashboardGames(season).Where(g => !g.Played && g.Date >= date).OrderBy(g => g.Date).FirstOrDefault();
            if (next != null)
            {
                TradeLabel(nextCard.transform, next.Date.ToString("yyyy.MM.dd") + "  /  " + (next.Home.Id == 0 ? "홈" : "원정"),
                    24, _muted, .05f, .61f, .95f, .79f);
                var crest = ClubEmblems.ForClub(next.Home.Id == 0 ? next.Away : next.Home, _session.ClubName);
                if (crest != null) ClubEmblems.Add(nextCard.transform, crest, .74f, .34f, .95f, .62f);
                var opponent = TradeLabel(nextCard.transform, "vs  " + Opponent(next), 40, _white, .05f, .35f, crest == null ? .95f : .72f, .61f, true);
                opponent.resizeTextForBestFit = true; opponent.resizeTextMinSize = 23; opponent.resizeTextMaxSize = 40;
                bool ownHome=next.Home.Id==0;
                TradeLabel(nextCard.transform,"선발  우리 "+MatchStarterLabel(next,ownHome)+"  /  상대 "+MatchStarterLabel(next,!ownHome),
                    22,_green,.05f,.20f,.95f,.35f);
            }
            else
            {
                TradeLabel(nextCard.transform, "예정된 1군 경기가 없습니다.", 28, _white, .05f, .42f, .95f, .72f, true);
                TradeLabel(nextCard.transform, "새 시즌 및 포스트시즌 일정은 진행에 따라 확정됩니다.", 21, _muted,
                    .05f, .20f, .95f, .42f);
            }
            var nextTurn = _session.Calendar.GetTurnThrough(SeasonTurnRunner.NextGameTurnDate(_session));
            TradeLabel(nextCard.transform, _session.Draft.InProgress ? "드래프트 진행 중 · 지명 종료 후 진행 가능" :
                "일반진행 → " + nextTurn.Date.ToString("MM.dd") + " · " + (nextTurn.Phase == SeasonPhase.GameTurn ? "경기 종료 후" : nextTurn.Title), 20, _muted,
                .05f, .04f, .95f, .19f);

            // Seasons are chronological. Inspect the newest season first and only
            // visit an earlier one if the four dashboard slots are not yet filled.
            var recent = new List<BallGame>(4);
            var seasons = _session.League.Seasons;
            for (int i = seasons.Count - 1; i >= 0 && recent.Count < 4; i--)
                recent.AddRange(DashboardGames(seasons[i]).Where(g => g.Played)
                    .Distinct().OrderByDescending(g => g.Date).Take(4 - recent.Count));
            if (recent.Count == 0)
                TradeLabel(resultCard.transform, "아직 완료된 경기가 없습니다.", 24, _muted, .05f, .40f, .95f, .72f);
            for (int i = 0; i < recent.Count; i++)
            {
                var game = recent[i];
                float y = .61f - i * .145f;
                string result = game.ResultFor(0) > 0 ? "승" : game.ResultFor(0) < 0 ? "패" : "무";
                var row = RuntimeUI.Button(resultCard.transform, "", _panel2, _white, new Vector2(.05f, y),
                    new Vector2(.95f, y + .13f), Vector2.zero, Vector2.zero, () => ShowBoxScore(game));
                TradeLabel(row.transform, game.Date.ToString("MM.dd"), 19, _muted, .03f, 0, .19f, 1);
                var honor = PlayerHonors.Match(game);
                TradeLabel(row.transform, Opponent(game), 20, _white, .21f, .46f, .62f, 1);
                TradeLabel(row.transform, honor == null ? "수훈선수 없음" : "★ " + honor.Player.Name, 17, honor != null && honor.ClubId == 0 ? _green : _muted, .21f, 0, .62f, .50f);
                TradeLabel(row.transform, OwnScore(game), 23, _white, .64f, 0, .83f, 1, true);
                TradeLabel(row.transform, result, 22, result == "승" ? _green : result == "패" ? new Color(1f, .45f, .45f) : _muted,
                    .85f, 0, .97f, 1, true);
            }

            var events = _session.Calendar.GetSchedule(date.Year).Concat(_session.Calendar.GetSchedule(date.Year + 1))
                .Where(m => m.Date > date).OrderBy(m => m.Date).Take(5).ToList();
            for (int i = 0; i < events.Count; i++)
            {
                var item = events[i]; float y = .63f - i * .13f;
                var line = RuntimeUI.Panel(eventsCard.transform, "Event", _panel2, new Vector2(.05f, y),
                    new Vector2(.95f, y + .116f), Vector2.zero, Vector2.zero);
                TradeLabel(line.transform, item.Date.ToString("yy.MM.dd"), 19, _muted, .03f, 0, .25f, 1);
                TradeLabel(line.transform, item.Title, 23, _white, .27f, 0, .97f, 1, true);
            }

            var players = ExpiringPlayers(date).ToList();
            int pending = players.Count(p => p.RenewalPendingSeason > 0);
            TradeLabel(expiryCard.transform, "선수 " + players.Count + "명  /  연봉 협상 대기 " + pending + "명",
                24, _white, .05f, .60f, .95f, .78f, true);
            var staff = _session.Staff.Members.Where(p => p.ContractYears <= 1).ToList();
            var staffButton = RuntimeUI.Button(expiryCard.transform,
                "프런트 " + staff.Count + "명 · " + (staff.Count == 0 ? "만료 예정 없음" : string.Join(", ", staff.Take(2).Select(s => s.Name)) + (staff.Count > 2 ? " 외" : "")),
                _panel2, _white, new Vector2(.05f, .44f), new Vector2(.95f, .58f), Vector2.zero, Vector2.zero, ShowFrontOffice);
            staffButton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 21;
            var contracts = _session.Business.Contracts.Where(s => s.Active(date)).OrderBy(s => s.End).ToList();
            var sponsor = contracts.FirstOrDefault();
            int soon = contracts.Count(s => s.End <= date.AddDays(90));
            var sponsorButton = RuntimeUI.Button(expiryCard.transform, sponsor == null ? "스폰서 활성 계약 없음" :
                "스폰서 90일 이내 " + soon + "건 · " + sponsor.Terms.Brand + " " + sponsor.End.ToString("yy.MM.dd"),
                _panel2, _white, new Vector2(.05f, .27f), new Vector2(.95f, .41f), Vector2.zero, Vector2.zero, OpenBusiness);
            sponsorButton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 20;
            TradeLabel(expiryCard.transform, players.Count == 0 ? "선수 만료 예정 없음" : "대상: " +
                string.Join(", ", players.OrderByDescending(p => p.RenewalPendingSeason > 0).Take(4).Select(p => p.Name)) +
                (players.Count > 4 ? " 외 " + (players.Count - 4) + "명" : ""), 20, _muted, .05f, .06f, .95f, .24f);
        }
        private IEnumerable<PlayerData> ExpiringPlayers(DateTime date) =>
            RosterManagement.Players(_session.Roster).Where(p => !p.Retired && p.DraftEntrySeason <= date.Year &&
                (p.RenewalPendingSeason > 0 || p.ContractYears <= 1));

        private void ShowExpiringContracts()
        {
            var date = _session.Calendar.CurrentDate;
            var dialog = RosterDialog("ExpiringContracts", .12f, .055f);
            TradeLabel(dialog.transform, "곧 만료되는 계약", 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "선수·프런트 잔여 1년 이하 및 협상 대기 / 활성 스폰서 90일 이내", 22, _muted,
                .035f, .83f, .965f, .91f);
            var rows = new List<string[]>();
            foreach (var p in ExpiringPlayers(date).OrderByDescending(p => p.RenewalPendingSeason > 0).ThenBy(p => p.Name))
                rows.Add(new[] { "선수", p.Name + " · " + p.PrimaryPosition,
                    p.RenewalPendingSeason > 0 ? "협상 대기" : "잔여 " + p.ContractYears + "년", p.SalaryLabel });
            foreach (var staff in _session.Staff.Members.Where(p => p.ContractYears <= 1).OrderBy(p => p.Name))
                rows.Add(new[] { "프런트", staff.Name, "잔여 " + staff.ContractYears + "년", "인사 관리" });
            foreach (var sponsor in _session.Business.Contracts.Where(p => p.Active(date) && p.End <= date.AddDays(90)).OrderBy(p => p.End))
                rows.Add(new[] { "사업", sponsor.Terms.Brand, sponsor.End.ToString("yyyy.MM.dd"), "스폰서" });
            float[] bounds = { 0, .17f, .53f, .78f, 1f };
            var content = CareerTable(dialog.transform, new[] { "구분", "대상", "만료 / 협상", "비고" }, bounds, rows.Count, .81f);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = LeagueRow(content, i, false);
                LeagueColumns(row.transform, rows[i], bounds);
            }
            if (rows.Count == 0) TradeLabel(content, "만료 예정 계약이 없습니다.", 24, _muted, .02f, .83f, .98f, .98f);
            RuntimeUI.Button(dialog.transform, "연봉 협상", _session.ClubColor, _white, new Vector2(.035f, .02f), new Vector2(.24f, .09f),
                Vector2.zero, Vector2.zero, ShowRenewalList);
            RuntimeUI.Button(dialog.transform, "프런트", _panel2, _white, new Vector2(.26f, .02f), new Vector2(.44f, .09f),
                Vector2.zero, Vector2.zero, ShowFrontOffice);
            RuntimeUI.Button(dialog.transform, "사업", _panel2, _white, new Vector2(.46f, .02f), new Vector2(.64f, .09f),
                Vector2.zero, Vector2.zero, OpenBusiness);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.78f, .02f), new Vector2(.965f, .09f),
                Vector2.zero, Vector2.zero, ShowHome);
        }
    }
}
