using System;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void ShowRecentPlayerGames(PlayerData player, int scope, Action back, int limit = 10)
        {
            var dialog = RosterDialog("RecentPlayerGames", .055f, .05f);
            if (_session.RosterManagement.Owns(player)) RecordTutorial(TutorialAction.RecentGames);
            TradeLabel(dialog.transform, player.Name + " · 최근 경기별 성적", 36, _white, .035f, .91f, .965f, .985f, true);
            string[] filters = { "전체", "1군 정규시즌", "2군", "포스트시즌" };
            for (int i = 0; i < filters.Length; i++)
            {
                int index = i;
                float x = .035f + i * .17f;
                var b = RuntimeUI.Button(dialog.transform, filters[i], scope == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, .82f), new Vector2(x + .16f, .90f), Vector2.zero, Vector2.zero,
                    () => ShowRecentPlayerGames(player, index, back, limit));
                b.GetComponentInChildren<Text>().fontSize = 22;
            }
            RuntimeUI.Button(dialog.transform, limit == 10 ? "최근 10경기" : "최근 30경기", _panel2, _white,
                new Vector2(.74f, .82f), new Vector2(.965f, .90f), Vector2.zero, Vector2.zero,
                () => ShowRecentPlayerGames(player, scope, back, limit == 10 ? 30 : 10));
            var games = RecentPlayerGames.Find(_session.League, player, _session.Calendar.CurrentDate, scope, limit);
            TradeLabel(dialog.transform, "실제 출전 경기 " + games.Count + "건 · ★ 수훈선수 · 최근순 · 경기 당시 소속 기준", 21, _muted, .035f, .75f, .965f, .815f);
            string[] headers = player.IsPitcher
                ? new[] { "일자", "리그", "소속 / 상대", "결과", "IP", "H", "HR", "BB", "K", "R", "ER", "판정" }
                : new[] { "일자", "리그", "소속 / 상대", "결과", "PA", "AB", "H", "HR", "RBI", "R", "BB", "K", "SB", "OPS" };
            float[] bounds = player.IsPitcher
                ? new[] { 0, .11f, .19f, .39f, .48f, .55f, .61f, .67f, .73f, .79f, .85f, .91f, 1f }
                : new[] { 0, .105f, .18f, .37f, .46f, .515f, .57f, .625f, .68f, .735f, .79f, .845f, .90f, .945f, 1f };
            var content = CareerTable(dialog.transform, headers, bounds, games.Count, .735f);
            for (int i = 0; i < games.Count; i++)
            {
                var a = games[i]; var game = a.Game;
                var honor = PlayerHonors.Match(game);
                bool mvp = honor != null && ReferenceEquals(honor.Player, player);
                string league = (game.IsFutures ? "2군" : game.PostseasonStage != -1 ? "PS" : "1군") + (mvp ? " ★" : "");
                string result = (a.Result > 0 ? "승 " : a.Result < 0 ? "패 " : "무 ") +
                    (a.Home ? game.HomeRuns + ":" + game.AwayRuns : game.AwayRuns + ":" + game.HomeRuns);
                string[] prefix = { game.Date.ToString("yy.MM.dd"), league,
                    LeagueName(a.Club) + " / " + LeagueName(a.Opponent), result };
                var p = a.Pitching; var b = a.Batting;
                string[] line = player.IsPitcher
                    ? (p == null ? new[] { "-", "-", "-", "-", "-", "-", "-", "-" }
                        : new[] { p.IP, p.H.ToString(), p.HR.ToString(), p.BB.ToString(), p.K.ToString(), p.R.ToString(), p.ER.ToString(),
                            p.W > 0 ? "승" : p.L > 0 ? "패" : p.Saves > 0 ? "S" : p.Holds > 0 ? "H" : "-" })
                    : (b == null ? new[] { "-", "-", "-", "-", "-", "-", "-", "-", "-", "-" }
                        : new[] { b.PA.ToString(), b.AB.ToString(), b.H.ToString(), b.HR.ToString(), b.RBI.ToString(), b.R.ToString(),
                            b.BB.ToString(), b.K.ToString(), b.SB.ToString(), b.PA > 0 ? b.OPS.ToString("0.000") : "-" });
                var values = new string[prefix.Length + line.Length];
                Array.Copy(prefix, values, prefix.Length); Array.Copy(line, 0, values, prefix.Length, line.Length);
                var row = LeagueRow(content, i, mvp || a.Club.Id == 0, () => ShowBoxScore(game, RememberModalScroll(() => ShowRecentPlayerGames(player, scope, back, limit))));
                LeagueColumns(row.transform, values, bounds);
            }
            if (games.Count == 0) TradeLabel(content, "아직 해당 리그에서 실제 출전한 경기 기록이 없습니다.", 24, _muted, .02f, .83f, .98f, .98f);
            RuntimeUI.Button(dialog.transform, "선수 창으로", _session.ClubColor, _white, new Vector2(.75f, .025f), new Vector2(.965f, .09f),
                Vector2.zero, Vector2.zero, back);
        }
    }
}
