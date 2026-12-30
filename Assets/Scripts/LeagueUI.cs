using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _leagueTab;
        private int _leagueSeasonIndex;
        private int _leagueMonth, _leagueSchedulePage;
        private bool _leagueOwnOnly;
        private bool _viewFutures;
        private bool _advancedLeagueStats;
        private int _teamSort;
        private bool _teamDescending;
        private readonly int[] _leagueStatColumn = { 8, 9, 9, 4 };
        private readonly bool[] _leagueStatDescending = { true, false, true, false };
        private int _fieldingSort = 7;
        private bool _fieldingDescending = true;
        private int _popularitySort = 3;
        private bool _popularityDescending = true;

        private void OpenLeague()
        {
            _viewFutures = false;
            _leagueSeasonIndex = _session.League.Seasons.Count - 1;
            _leagueTab = 0; _leagueMonth = 0; _leagueOwnOnly = false;
            ShowLeague();
        }

        private void OpenLeagueSchedule()
        {
            _viewFutures = false;
            _leagueSeasonIndex = _session.League.Seasons.Count - 1;
            _leagueTab = 1; _leagueMonth = 0; _leagueSchedulePage = 0; _leagueOwnOnly = true;
            ShowLeague();
        }

        private LeagueSeason ViewedSeason => _viewFutures ? _session.League.Futures.Seasons[_leagueSeasonIndex] : _session.League.Seasons[_leagueSeasonIndex];
        private string LeagueName(LeagueClub c) => c.Name(_session.ClubName);
        private static string BaseballRate(float value) => value.ToString("0.000");
        private static string WinLine(ClubStanding t) => t.Wins + "승 " + t.Losses + "패 " + t.Ties + "무";
        private string LatestTeamSummary(LeagueSeason season)
        {
            var record = season.Standings[0];
            int rank = (season.IsFutures ? season.DivisionRanked(FuturesLeague.Division(record.Club)) : season.Ranked()).FindIndex(x => x.Club.Id == 0) + 1;
            return record.Games == 0 ? "개막 대기" : (season.IsFutures ? FuturesLeague.DivisionName(FuturesLeague.Division(record.Club)) + " " : "") + rank + "위  /  " + WinLine(record) + "  /  승률 " + BaseballRate(record.WinPct);
        }

        private void ShowLeague()
        {
            ClearScreen();
            var season = ViewedSeason;
            if (!_viewFutures && _leagueTab == 1) RecordTutorial(TutorialAction.Schedule);
            if (!_viewFutures && _leagueTab == 0) RecordTutorial(TutorialAction.Standings);
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.League, LeagueNavigationIndex());

            var top = RuntimeUI.Panel(_screen.transform, "LeagueTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, _viewFutures ? "퓨처스리그" : "리그 센터", 28, _white, 0.03f, 0, 0.23f, 1, true);
            RuntimeUI.Button(top.transform, _viewFutures ? "1군 리그" : "퓨처스리그", _panel2, _white,
                new Vector2(0.23f, 0.16f), new Vector2(0.395f, 0.84f), Vector2.zero, Vector2.zero,
                () => { _viewFutures = !_viewFutures; _leagueTab = 0; _leagueMonth = 0; _leagueSchedulePage = 0; _leagueOwnOnly = false; ShowLeague(); });
            DrawAdvanceDate(top.transform, 0.40f, 0.74f);
            DrawAdvanceButtons(top.transform);

            var main = RuntimeUI.Panel(_screen.transform, "LeagueMain", _bg, new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));
            if (_leagueTab == 7)
            {
                TradeLabel(main.transform, "올타임 베스트 라인업", 37, _white, .035f,.89f,.965f,.98f,true);
                TradeLabel(main.transform, "역대 1군 정규시즌 기록 · 누적된 전체 시즌 기준", 23, _muted,.035f,.83f,.965f,.89f);
            }
            else
            {
                TradeLabel(main.transform, season.Year + (_viewFutures ? " 퓨처스" : " 시즌") + "  /  " + season.GamesPlayed + "·" + season.Schedule.Count + "경기", 37, _white, 0.035f, 0.89f, 0.55f, 0.98f, true);
                TradeLabel(main.transform, LatestTeamSummary(season), 23, _muted, 0.035f, 0.83f, 0.72f, 0.89f);
                var previous = RuntimeUI.Button(main.transform, "◀", _panel2, _white,
                    new Vector2(0.64f, 0.89f), new Vector2(0.70f, 0.96f), Vector2.zero, Vector2.zero,
                    () => { _leagueSeasonIndex--; _leagueSchedulePage = 0; ShowLeague(); });
                previous.interactable = _leagueSeasonIndex > 0;
                var next = RuntimeUI.Button(main.transform, "▶", _panel2, _white,
                    new Vector2(0.71f, 0.89f), new Vector2(0.77f, 0.96f), Vector2.zero, Vector2.zero,
                    () => { _leagueSeasonIndex++; _leagueSchedulePage = 0; ShowLeague(); });
                next.interactable = _leagueSeasonIndex < _session.League.Seasons.Count - 1;
                RuntimeUI.Button(main.transform, "주요 일정", _panel2, _white,
                    new Vector2(0.79f, 0.89f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, ShowSeasonMilestones);
            }

            int group = LeagueNavigationIndex();
            string[] tabs;
            int[] indices;
            if (group == 0)
            {
                tabs = _viewFutures ? new[] { "정규시즌", "전체 경기 / 우리 경기", "구장·날씨" } : new[] { "정규시즌", "포스트시즌", "전체 경기 / 우리 경기", "구장·날씨" };
                indices = _viewFutures ? new[] { 1, -1, 10 } : new[] { 1, 4, -1, 10 };
            }
            else if (group == 1) { tabs = new[] { _viewFutures ? "권역 순위" : "정규시즌 팀 순위" }; indices = new[] { 0 }; }
            else if (group == 2)
            {
                tabs = _viewFutures ? new[] { "타자 기록", "투수 기록", "수비 기록", "유망주", "WAR 순위" } : new[] { "타자 기록", "투수 기록", "수비 기록", "WAR 순위", "인기 순위" };
                indices = _viewFutures ? new[] { 2, 3, 9, 4, 8 } : new[] { 2, 3, 9, 8, 11 };
            }
            else
            {
                tabs = new[] { "시즌별 수상자", "올타임 베스트", "국제대회", "통산 기록" };
                indices = new[] { 5, 7, 6, -2 };
            }
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = indices[i]; float width = .93f / tabs.Length; float x = .035f + i * width;
                string label = index == -1 ? (_leagueOwnOnly ? "우리 경기 ▾" : "전체 경기 ▾") : tabs[i];
                var button = RuntimeUI.Button(main.transform, label, _leagueTab == index ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, .74f), new Vector2(x + width - .01f, .82f), Vector2.zero, Vector2.zero,
                    () =>
                    {
                        if (index == -2) { OpenCareerCenter(); return; }
                        if (index == -1) { _leagueOwnOnly = !_leagueOwnOnly; _leagueTab = 1; _leagueSchedulePage = 0; }
                        else _leagueTab = index;
                        ShowLeague();
                    });
                button.GetComponentInChildren<Text>().fontSize = 23;
            }
            if (_leagueTab == 0) DrawStandings(main.transform, season);
            else if (_leagueTab == 7) DrawHistoricLineup(main.transform);
            else if (_leagueTab == 1) DrawLeagueGames(main.transform, season);
            else if (_leagueTab == 10) DrawParkCenter(main.transform, season);
            else if (_leagueTab == 2) DrawStatistics(main.transform, season, false);
            else if (_leagueTab == 3) DrawStatistics(main.transform, season, true);
            else if (_leagueTab == 8) DrawWarRanking(main.transform, season);
            else if (_leagueTab == 9) DrawFieldingRanking(main.transform, season);
            else if (_leagueTab == 11) DrawPopularityRanking(main.transform);
            else if (_viewFutures) DrawFuturesProspects(main.transform, season);
            else if (_leagueTab == 4) DrawPlayoff(main.transform, season);
            else if (_leagueTab == 5) DrawAwards(main.transform, season);
            else DrawInternational(main.transform, season.Year);
        }

        private void LeagueColumns(Transform parent, string[] values, float[] boundaries, bool header = false, Color? color = null)
        {
            for (int i = 0; i < values.Length; i++)
            {
                bool first = i == 0 || i == 1;
                bool dense = values.Length >= 13;
                var label = RuntimeUI.Label(parent, values[i], header ? 19 : 21, color ?? (header ? _muted : _white),
                    first ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, header || first ? FontStyle.Bold : FontStyle.Normal,
                    new Vector2(boundaries[i] + (dense ? .004f : .012f), 0), new Vector2(boundaries[i + 1] - (dense ? .004f : .008f), 1), Vector2.zero, Vector2.zero);
                if (dense) { label.resizeTextForBestFit = true; label.resizeTextMinSize = 13; label.resizeTextMaxSize = header ? 19 : 21; }
            }
        }

        private RectTransform LeagueTable(Transform parent, string[] headers, float[] boundaries, int rows, float top = 0.72f, Action<int> sort = null, int active = -1, bool descending = true)
        {
            var head = RuntimeUI.Panel(parent, "LeagueHeader", _panel2,
                new Vector2(0.035f, top - 0.06f), new Vector2(0.965f, top), Vector2.zero, Vector2.zero);
            if (sort == null) LeagueColumns(head.transform, headers, boundaries, true);
            else SortColumns(head.transform, headers, boundaries, active, descending, sort);
            return RuntimeUI.ScrollArea(parent, "LeagueRows", new Vector2(0.035f, 0.055f), new Vector2(0.965f, top - 0.07f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, rows * 59f));
        }

        private GameObject LeagueRow(RectTransform content, int index, bool own, Action click = null)
        {
            float y = -index * 59f;
            Color bg = own ? new Color(0.10f, 0.20f, 0.31f) : index % 2 == 0 ? _panel : _panel2;
            if (click != null)
                return RuntimeUI.Button(content, "", bg, _white, new Vector2(0, 1), new Vector2(1, 1),
                    new Vector2(0, y - 55f), new Vector2(0, y), click).gameObject;
            return RuntimeUI.Panel(content, "LeagueRow", bg, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 55f), new Vector2(0, y));
        }

        private void DrawStandings(Transform parent, LeagueSeason season)
        {
            string[] cols = { "순위", "구단", "경기", "승", "패", "무", "승률", "게임차", "득점", "실점", "득실" };
            float[] bounds = { 0, .07f, .29f, .38f, .45f, .52f, .59f, .68f, .78f, .85f, .92f, 1f };
            var ranked = season.IsFutures ? season.DivisionRanked(0).Concat(season.DivisionRanked(1)).ToList() : season.Ranked();
            var official = ranked.Select((t, index) => new { Team = t, Rank = index }).ToDictionary(t => t.Team.Club.Id, t => t.Rank);
            var sorted = (_teamSort == 1 ? ByText(ranked, t => LeagueName(t.Club), _teamDescending)
                : ByNumber(ranked, t => _teamSort switch
                {
                    2 => t.Games, 3 => t.Wins, 4 => t.Losses, 5 => t.Ties, 6 => t.Games > 0 ? (double?)t.WinPct : null,
                    7 => season.GamesPlayed > 0 ? (double?)season.GamesBehind(t) : null, 8 => t.Runs, 9 => t.RunsAllowed,
                    10 => t.RunDiff, _ => official[t.Club.Id]
                }, _teamDescending)).ToList();
            var content = LeagueTable(parent, cols, bounds, sorted.Count, .72f, next =>
            {
                ChangeSort(ref _teamSort, ref _teamDescending, next, next >= 2 && next != 7);
                ShowLeague();
            }, _teamSort, _teamDescending);
            for (int i = 0; i < sorted.Count; i++)
            {
                var t = sorted[i]; int rankIndex = official[t.Club.Id];
                string rank = season.IsFutures ? (rankIndex < 5 ? "북" : "남") + (season.GamesPlayed == 0 ? "-" : (rankIndex % 5 + 1).ToString()) : season.GamesPlayed == 0 ? "-" : (rankIndex + 1).ToString();
                string[] vals = { rank, LeagueName(t.Club), t.Games.ToString(), t.Wins.ToString(), t.Losses.ToString(),
                    t.Ties.ToString(), t.Games == 0 ? "-" : BaseballRate(t.WinPct),
                    season.GamesPlayed == 0 ? "-" : season.GamesBehind(t).ToString("0.0"),
                    t.Runs.ToString(), t.RunsAllowed.ToString(), t.RunDiff.ToString("+#;-#;0") };
                var row = LeagueRow(content, i, t.Club.Id == 0,()=>OpenClubHistory(t.Club.Id));
                var crest = ClubEmblems.ForClub(t.Club, _session.ClubName);
                Color rowColor = season.Complete && (season.IsFutures ? rankIndex % 5 == 0 : rankIndex < 5) ? _green : _white;
                if (crest != null) vals[1] = "";
                LeagueColumns(row.transform, vals, bounds, false, rowColor);
                if (crest != null)
                {
                    ClubEmblems.Add(row.transform, crest, .075f, .06f, .12f, .94f);
                    var clubLabel = TradeLabel(row.transform, LeagueName(t.Club), 21, rowColor, .125f, 0f, .282f, 1f, true);
                    clubLabel.resizeTextForBestFit = true; clubLabel.resizeTextMinSize = 13; clubLabel.resizeTextMaxSize = 21;
                }
            }
        }

        private void DrawLeagueGames(Transform parent, LeagueSeason season)
        {
            float x = 0.035f;
            var monthChoices = new[] { 0, 3, 4, 5, 6, 7, 8, 9 };
            foreach (int value in monthChoices)
            {
                int month = value;
                var button = RuntimeUI.Button(parent, month == 0 ? "전체" : month + "월", _leagueMonth == month ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.66f), new Vector2(x + 0.083f, 0.718f), Vector2.zero, Vector2.zero,
                    () => { _leagueMonth = month; _leagueSchedulePage = 0; ShowLeague(); });
                button.GetComponentInChildren<Text>().fontSize = 21;
                x += 0.09f;
            }
            var games = (_leagueOwnOnly ? season.OwnGames : season.Schedule.AsEnumerable()).Where(g => _leagueMonth == 0 || g.Date.Month == _leagueMonth).ToList();
            // 진행한 경기는 산하 월간 전적으로 집계하고, 미래 경기는 날짜순 유지한다.
            if (_leagueMonth == 0) games = games.OrderBy(g => g.Played ? 0 : 1).ThenBy(g => g.Played ? -g.Date.Ticks : g.Date.Ticks).ToList();
            var played = games.Where(g => g.Played).ToList();
            string summary = _leagueOwnOnly ? played.Count(g => g.ResultFor(0) > 0) + "승 " + played.Count(g => g.ResultFor(0) < 0) + "패 " +
                played.Count(g => g.ResultFor(0) == 0) + "무" : played.Count + " / " + games.Count + "경기";
            TradeLabel(parent, summary, 22, _green, .77f, .66f, .965f, .718f, true);
            string[] heads = _leagueOwnOnly
                ? new[] { "일자", "상대 구단", "구분", "스코어", "결과", "안타", "우리 선발", "상대 선발", "수훈선수" }
                : new[] { "일자", "원정", "홈", "스코어", "결과", "안타", "원정 선발", "홈 선발", "수훈선수" };
            float[] bounds = _leagueOwnOnly ? new[] { 0, .073f, .235f, .30f, .40f, .47f, .55f, .70f, .85f, 1f }
                : new[] { 0, .07f, .20f, .33f, .42f, .49f, .56f, .705f, .85f, 1f };
            const int pageSize = 45;
            int pages = Math.Max(1, (games.Count + pageSize - 1) / pageSize);
            _leagueSchedulePage = Mathf.Clamp(_leagueSchedulePage, 0, pages - 1);
            var previous = RuntimeUI.Button(parent, "이전", _panel2, _white, new Vector2(.035f, .006f), new Vector2(.18f, .049f),
                Vector2.zero, Vector2.zero, () => { _leagueSchedulePage--; ShowLeague(); });
            previous.interactable = _leagueSchedulePage > 0;
            var nextPage = RuntimeUI.Button(parent, "다음", _panel2, _white, new Vector2(.82f, .006f), new Vector2(.965f, .049f),
                Vector2.zero, Vector2.zero, () => { _leagueSchedulePage++; ShowLeague(); });
            nextPage.interactable = _leagueSchedulePage + 1 < pages;
            TradeLabel(parent, (_leagueSchedulePage + 1) + " / " + pages + "쪽", 19, _muted, .43f, .006f, .62f, .049f);
            games = games.Skip(_leagueSchedulePage * pageSize).Take(pageSize).ToList();
            var content = LeagueTable(parent, heads, bounds, games.Count, .65f);
            for (int i = 0; i < games.Count; i++)
            {
                var g = games[i]; bool home = g.Home.Id == 0;
                bool own = g.Involves(0);
                string score = g.Played ? (_leagueOwnOnly && home ? g.HomeRuns + " : " + g.AwayRuns : g.AwayRuns + " : " + g.HomeRuns) : "예정";
                if(g.Forfeit) score += " 몰수";
                string result = !g.Played ? "-" : _leagueOwnOnly
                    ? (g.ResultFor(0) > 0 ? "승" : g.ResultFor(0) < 0 ? "패" : "무")
                    : (g.HomeRuns == g.AwayRuns ? "무" : g.HomeRuns > g.AwayRuns ? "홈 승" : "원정 승");
                string[] values = { g.Date.ToString("MM.dd"), LeagueName(_leagueOwnOnly && home ? g.Away : _leagueOwnOnly ? g.Home : g.Away),
                    _leagueOwnOnly ? (home ? "홈" : "원정") : LeagueName(g.Home), score, result,
                    g.Played ? (_leagueOwnOnly && home ? g.HomeHits + " / " + g.AwayHits : g.AwayHits + " / " + g.HomeHits) : "-",
                    MatchStarterLabel(g,_leagueOwnOnly && home), MatchStarterLabel(g,!(_leagueOwnOnly && home)), PlayerHonors.Match(g)?.Player.Name ?? "-" };
                var row = LeagueRow(content, i, own && (!_leagueOwnOnly || (g.Played && g.ResultFor(0) > 0)), g.Played ? (Action)(() => ShowBoxScore(g)) : null);
                LeagueColumns(row.transform, values, bounds);
            }
        }

        private string MatchStarterLabel(BallGame game,bool home)
        {
            var player=_session.League.GameStarter(game,home,_session.Calendar.CurrentDate);
            return player==null?(game.Played?"-":"미정"):(game.Played?player.Name:player.Name+" (예상)");
        }

        private void DrawParkCenter(Transform parent, LeagueSeason season)
        {
            var date=_session.Calendar.CurrentDate;
            TradeLabel(parent,date.ToString("yyyy.MM.dd")+" · 현재 구장 및 가상 지역 날씨 · PF 100 = 중립",22,_muted,.035f,.66f,.965f,.718f);
            string[] headers={"구단","연고지 / 권역","날씨","풍속","득점 PF","홈런 PF","비HR 안타","2루타 PF","3루타 PF"};
            float[] bounds={0,.16f,.36f,.48f,.57f,.67f,.76f,.84f,.92f,1f};
            var content=LeagueTable(parent,headers,bounds,_session.League.Clubs.Count,.65f);
            for(int i=0;i<_session.League.Clubs.Count;i++)
            {
                var club=_session.League.Clubs[i];
                var env=ParkWeatherModel.Create(club,_session.Facilities,date,season.IsFutures);
                var row=LeagueRow(content,i,club.Id==0,()=>ShowModal("구장·날씨",env.Detail+"\n\n가상 기후이며, 우천 경기도 일정대로 진행합니다.","확인"));
                LeagueColumns(row.transform,new[]{LeagueName(club),env.City+" / "+ParkWeatherModel.RegionName(env.Region),
                    env.WeatherShort,env.WindMps.ToString("0.0")+"m/s",(env.ParkRuns*100).ToString("0"),(env.ParkHR*100).ToString("0"),
                    (env.ParkHits*100).ToString("0"),(env.ParkDoubles*100).ToString("0"),(env.ParkTriples*100).ToString("0")},bounds);
            }
        }

        private bool _qualifiedLeagueStats;
        private void DrawStatistics(Transform parent, LeagueSeason season, bool pitching)
        {
            RuntimeUI.Button(parent, _leagueOwnOnly ? "우리 구단" : "전체 선수", _panel2, _white,
                new Vector2(.035f, .66f), new Vector2(.19f, .718f), Vector2.zero, Vector2.zero,
                () => { _leagueOwnOnly = !_leagueOwnOnly; ShowLeague(); });
            RuntimeUI.Button(parent, _advancedLeagueStats ? "고급 기록" : "기본 기록", _panel2, _white,
                new Vector2(.20f, .66f), new Vector2(.36f, .718f), Vector2.zero, Vector2.zero,
                () => { _advancedLeagueStats = !_advancedLeagueStats; ShowLeague(); });
            RuntimeUI.Button(parent, (_qualifiedLeagueStats ? "☑ " : "☐ ") + (pitching ? "규정이닝 충족" : "규정타석 충족"),
                _qualifiedLeagueStats ? _session.ClubColor : _panel2, _white,
                new Vector2(.37f,.66f),new Vector2(.65f,.718f),Vector2.zero,Vector2.zero,
                ()=>{_qualifiedLeagueStats=!_qualifiedLeagueStats;ShowLeague();});
            TradeLabel(parent, pitching ? "팀 경기당 1이닝 · 열 클릭 정렬" : "팀 경기당 3.1타석 · 열 클릭 정렬", 18, _muted,.66f,.66f,.965f,.718f);
            var analytics = new LeagueAnalytics(season);
            bool advanced = _advancedLeagueStats;
            var war = advanced ? new LeagueWarModel(season, analytics) : null;
            int group = (advanced ? 2 : 0) + (pitching ? 1 : 0);
            int column = _leagueStatColumn[group]; bool desc = _leagueStatDescending[group];
            string[] headers = advanced
                ? (pitching ? new[] { "선수", "구단", "IP", "ERA", "FIP*", "ERA-", "K/9", "BB/9", "HR/9", "K/BB", "~WAR" }
                    : new[] { "선수", "구단", "PA", "OBP", "SLG", "ISO", "BABIP", "BB%", "K%", "~wRC+", "~WAR" })
                : (pitching ? new[] { "선수", "구단", "G", "GS", "IP", "W", "L", "SV", "HLD", "ERA", "WHIP", "K", "BB" }
                    : new[] { "선수", "구단", "G", "PA", "AVG", "HR", "RBI", "SB", "OPS", "~wRC+" });
            float[] bounds = !advanced && pitching
                ? new[] { 0, .13f, .26f, .32f, .38f, .45f, .51f, .57f, .63f, .69f, .78f, .86f, .93f, 1f }
                : advanced ? new[] { 0, .145f, .285f, .36f, .44f, .52f, .60f, .68f, .76f, .84f, .92f, 1f }
                : new[] { 0, .16f, .32f, .405f, .49f, .575f, .65f, .735f, .82f, .905f, 1f };
            var stats = season.Players.Values.Where(r => (pitching ? r.PitchingGames > 0 : r.BattingGames > 0) && (!_leagueOwnOnly || r.LastClubId == 0));
            if(_qualifiedLeagueStats)
            {
                var gamesByClub=season.Standings.ToDictionary(t=>t.Club.Id,t=>t.Games);
                stats=stats.Where(r=>gamesByClub.TryGetValue(r.LastClubId,out int games) && games>0 &&
                    (pitching ? r.Pitching.Outs>=games*3 : r.Batting.PA >= (games*31+5)/10));
            }
            IEnumerable<SeasonPlayerRecord> ordered = column == 0 ? ByText(stats, r => r.Player.Name, desc)
                : column == 1 ? ByText(stats, r => LeagueName(_session.League.Clubs[r.LastClubId]), desc)
                : ByNumber(stats, r => LeagueSortValue(r, pitching, advanced, column, analytics, war), desc);
            var rows = ordered.ToList();
            var content = LeagueTable(parent, headers, bounds, rows.Count, .65f, next =>
            {
                bool defaultDesc = next >= 2 && !(pitching && (advanced ? next == 3 || next == 4 || next == 5 || next == 7 || next == 8 : next == 9 || next == 10));
                ChangeSort(ref _leagueStatColumn[group], ref _leagueStatDescending[group], next, defaultDesc);
                ShowLeague();
            }, column, desc);
            string Rate(float value, bool valid, string format = "0.00") => valid ? value.ToString(format) : "-";
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; var b = r.Batting; var p = r.Pitching;
                string club = LeagueName(_session.League.Clubs[r.LastClubId]);
                bool ip = p.Outs > 0, pa = b.PA > 0;
                string[] values;
                if (!advanced && pitching)
                    values = new[] { DisplayPlayerName(r.Player), club, r.PitchingGames.ToString(), p.Starts.ToString(), p.IP, p.W.ToString(), p.L.ToString(),
                        p.Saves.ToString(), p.Holds.ToString(), Rate(p.ERA, ip), Rate(p.WHIP, ip), p.K.ToString(), p.BB.ToString() };
                else if (!advanced)
                    values = new[] { DisplayPlayerName(r.Player), club, r.BattingGames.ToString(), b.PA.ToString(), Rate(b.AVG, b.AB > 0, "0.000"), b.HR.ToString(),
                        b.RBI.ToString(), b.SB.ToString(), Rate(b.OPS, pa, "0.000"), pa ? analytics.WrcPlus(b).ToString() : "-" };
                else if (pitching)
                    values = new[] { DisplayPlayerName(r.Player), club, p.IP, Rate(p.ERA, ip), Rate(analytics.ParkAdjustedFip(p), ip),
                        Rate(analytics.EraMinus(p), ip && analytics.LeagueEra > 0, "0"), Rate(LeagueAnalytics.PerNine(p.K, p.Outs), ip),
                        Rate(LeagueAnalytics.PerNine(p.BB, p.Outs), ip), Rate(LeagueAnalytics.PerNine(p.HR, p.Outs), ip),
                        Rate(LeagueAnalytics.Ratio(p.K, p.BB), p.BB > 0), Rate(war.PitchingWar(r), LeagueWarModel.HasPitching(r)) };
                else
                    values = new[] { DisplayPlayerName(r.Player), club, b.PA.ToString(), Rate(b.OBP, b.AB + b.BB + b.HBP + b.SF > 0, "0.000"),
                        Rate(b.SLG, b.AB > 0, "0.000"), Rate(LeagueAnalytics.Iso(b), b.AB > 0, "0.000"),
                        Rate(LeagueAnalytics.Babip(b), LeagueAnalytics.BallsInPlay(b) > 0, "0.000"),
                        Rate(LeagueAnalytics.Ratio(b.BB, b.PA), pa, "0.0%"), Rate(LeagueAnalytics.Ratio(b.K, b.PA), pa, "0.0%"),
                        pa ? analytics.WrcPlus(b).ToString() : "-", Rate(war.BattingWar(r), LeagueWarModel.HasBatting(r)) };
                LeagueColumns(LeagueRow(content, i, r.LastClubId == 0, () => ShowPlayerDetail(r.Player)).transform, values, bounds);
            }
            if (rows.Count == 0) TradeLabel(content, _qualifiedLeagueStats ? "규정을 충족한 선수가 없습니다." : "아직 집계된 경기 기록이 없습니다.", 24, _muted, .025f, .83f, .95f, .99f);
        }

        private static double? LeagueSortValue(SeasonPlayerRecord r, bool pitching, bool advanced, int column, LeagueAnalytics analytics, LeagueWarModel war)
        {
            var p = r.Pitching; var b = r.Batting;
            bool ip = p.Outs > 0, pa = b.PA > 0;
            if (pitching && !advanced) return column switch
            {
                2 => r.PitchingGames, 3 => p.Starts, 4 => p.Outs, 5 => p.W, 6 => p.L, 7 => p.Saves, 8 => p.Holds,
                9 => ip ? (double?)p.ERA : null, 10 => ip ? (double?)p.WHIP : null, 11 => p.K, 12 => p.BB, _ => null
            };
            if (!pitching && !advanced) return column switch
            {
                2 => r.BattingGames, 3 => b.PA, 4 => b.AB > 0 ? (double?)b.AVG : null, 5 => b.HR, 6 => b.RBI, 7 => b.SB,
                8 => pa ? (double?)b.OPS : null, 9 => pa ? (double?)analytics.WrcPlus(b) : null, _ => null
            };
            if (pitching) return column switch
            {
                2 => p.Outs, 3 => ip ? (double?)p.ERA : null, 4 => ip ? (double?)analytics.ParkAdjustedFip(p) : null,
                5 => ip && analytics.LeagueEra > 0 ? (double?)analytics.EraMinus(p) : null,
                6 => ip ? (double?)LeagueAnalytics.PerNine(p.K, p.Outs) : null,
                7 => ip ? (double?)LeagueAnalytics.PerNine(p.BB, p.Outs) : null,
                8 => ip ? (double?)LeagueAnalytics.PerNine(p.HR, p.Outs) : null,
                9 => p.BB > 0 ? (double?)LeagueAnalytics.Ratio(p.K, p.BB) : null,
                10 => LeagueWarModel.HasPitching(r) ? (double?)war.PitchingWar(r) : null, _ => null
            };
            return column switch
            {
                2 => b.PA, 3 => b.AB + b.BB + b.HBP + b.SF > 0 ? (double?)b.OBP : null,
                4 => b.AB > 0 ? (double?)b.SLG : null, 5 => b.AB > 0 ? (double?)LeagueAnalytics.Iso(b) : null,
                6 => LeagueAnalytics.BallsInPlay(b) > 0 ? (double?)LeagueAnalytics.Babip(b) : null,
                7 => pa ? (double?)LeagueAnalytics.Ratio(b.BB, b.PA) : null,
                8 => pa ? (double?)LeagueAnalytics.Ratio(b.K, b.PA) : null,
                9 => pa ? (double?)analytics.WrcPlus(b) : null,
                10 => LeagueWarModel.HasBatting(r) ? (double?)war.BattingWar(r) : null, _ => null
            };
        }

        private void DrawPopularityRanking(Transform parent)
        {
            RuntimeUI.Button(parent, _leagueOwnOnly ? "우리 구단" : "전체 선수", _panel2, _white,
                new Vector2(.035f,.66f), new Vector2(.19f,.718f), Vector2.zero,Vector2.zero,
                () => { _leagueOwnOnly = !_leagueOwnOnly; ShowLeague(); });
            TradeLabel(parent, _session.Calendar.CurrentDate.ToString("yyyy.MM.dd") + " 현재 · 현역 1·2군 · 기량과 별개 · 100점 만점", 20, _muted, .20f,.66f,.965f,.718f);
            var pool = _session.League.Clubs.Where(c => !_leagueOwnOnly || c.Id == 0)
                .SelectMany(c => c.Roster.FirstTeam.Concat(c.Roster.SecondTeam).Distinct()
                    .Where(PlayerPopularity.Active).Select(p => (Club: c, Player: p))).ToList();
            var ranks = pool.OrderByDescending(x => PlayerPopularity.Score(x.Player)).ThenBy(x => x.Player.Name)
                .Select((x,i) => (Player: x.Player, Rank: i + 1)).ToDictionary(x => x.Player, x => x.Rank);
            IEnumerable<(LeagueClub Club, PlayerData Player)> sorted =
                _popularitySort == 0 ? ByNumber(pool, x => ranks[x.Player], _popularityDescending) :
                _popularitySort == 1 ? ByText(pool, x => x.Player.Name, _popularityDescending) :
                _popularitySort == 2 ? ByText(pool, x => LeagueName(x.Club), _popularityDescending) :
                _popularitySort == 4 ? ByNumber(pool, x => PlayerPopularity.Peak(x.Player), _popularityDescending) :
                _popularitySort == 5 ? ByNumber(pool, x => x.Player.Popularity?.LastChange, _popularityDescending) :
                ByNumber(pool, x => PlayerPopularity.Score(x.Player), _popularityDescending);
            var rows = sorted.ToList();
            string[] headers = { "순위", "선수", "구단", "인기도", "최고", "최근 변동", "" };
            float[] bounds = { 0,.07f,.25f,.42f,.55f,.65f,.77f,1f };
            var content = LeagueTable(parent,headers,bounds,rows.Count,.65f,next =>
            {
                ChangeSort(ref _popularitySort,ref _popularityDescending,next,next >= 3);
                ShowLeague();
            },_popularitySort,_popularityDescending);
            for(int i=0;i<rows.Count;i++)
            {
                var x=rows[i]; var p=x.Player;
                bool futures = !x.Club.Roster.FirstTeam.Contains(p);
                LeagueColumns(LeagueRow(content,i,x.Club.Id==0,()=>ShowPlayerDetail(p)).transform,
                    new[]{ranks[p].ToString(),DisplayPlayerName(p),LeagueName(x.Club) + (futures ? " (2군)" : ""),
                        PlayerPopularity.Score(p).ToString("0.0"),PlayerPopularity.Peak(p).ToString("0.0"),
                        p.Popularity?.LastChangeDate > DateTime.MinValue ? p.Popularity.LastChange.ToString("+0.00;-0.00;0.00") : "-",
                        PlayerPopularity.Label(PlayerPopularity.Score(p))},bounds);
            }
        }

        private static bool MeetsLeagueQualification(SeasonPlayerRecord r, Dictionary<int,int> gamesByClub, bool? pitching)
        {
            if(!gamesByClub.TryGetValue(r.LastClubId,out int games) || games<=0)return false;
            bool bat=r.Batting.PA >= (games*31+5)/10;
            bool arm=r.Pitching.Outs >= games*3;
            return pitching.HasValue ? (pitching.Value ? arm : bat) : bat || arm;
        }
        private void DrawRankingQualification(Transform parent,float left,float right)
        {
            RuntimeUI.Button(parent,(_qualifiedLeagueStats?"☑ ":"☐ ")+"규정 충족 선수만",
                _qualifiedLeagueStats?_session.ClubColor:_panel2,_white,
                new Vector2(left,.66f),new Vector2(right,.718f),Vector2.zero,Vector2.zero,
                ()=>{_qualifiedLeagueStats=!_qualifiedLeagueStats;ShowLeague();});
        }
        private void DrawWarRanking(Transform parent, LeagueSeason season)
        {
            var war = new LeagueWarModel(season);
            RuntimeUI.Button(parent, _leagueOwnOnly ? "우리 구단" : "전체 선수", _panel2, _white,
                new Vector2(.035f,.66f), new Vector2(.19f,.718f), Vector2.zero,Vector2.zero,
                () => { _leagueOwnOnly = !_leagueOwnOnly; ShowLeague(); });
            RuntimeUI.Button(parent,"대체선수 기준",_panel2,_white,
                new Vector2(.20f,.66f),new Vector2(.39f,.718f),Vector2.zero,Vector2.zero,
                () => ShowReplacementStandard(season,war));
            DrawRankingQualification(parent,.40f,.68f);
            TradeLabel(parent,"1승 ≈ "+war.RunsPerWin.ToString("0.0")+"득점",19,_muted,.69f,.66f,.965f,.718f);
            var gamesByClub=season.Standings.ToDictionary(t=>t.Club.Id,t=>t.Games);
            var rows=season.Players.Values.Where(r=>(LeagueWarModel.HasBatting(r)||LeagueWarModel.HasPitching(r))&&(!_leagueOwnOnly||r.LastClubId==0)&&(!_qualifiedLeagueStats||MeetsLeagueQualification(r,gamesByClub,null)))
                .Select(r=>new{Record=r,Batting=war.BattingWar(r),Pitching=war.PitchingWar(r)})
                .OrderByDescending(x=>x.Batting+x.Pitching).ThenBy(x=>x.Record.Player.Name).ToList();
            string[] headers={"순위","선수","구단","포지션","PA","IP","수비득점","야수 WAR","투수 WAR","~WAR"};
            float[] bounds={0,.06f,.20f,.34f,.42f,.50f,.58f,.68f,.79f,.90f,1f};
            var content=LeagueTable(parent,headers,bounds,rows.Count,.65f);
            for(int i=0;i<rows.Count;i++)
            {
                var x=rows[i];var r=x.Record;
                LeagueColumns(LeagueRow(content,i,r.LastClubId==0,()=>ShowPlayerDetail(r.Player)).transform,
                    new[]{(i+1).ToString(),DisplayPlayerName(r.Player),LeagueName(_session.League.Clubs[r.LastClubId]),r.Player.PrimaryPosition,
                    r.Batting.PA.ToString(),r.Pitching.IP,LeagueWarModel.HasFielding(r)?war.FieldingRuns(r).ToString("+0.0;-0.0;0.0"):"-",LeagueWarModel.HasBatting(r)?x.Batting.ToString("0.00"):"-",
                    LeagueWarModel.HasPitching(r)?x.Pitching.ToString("0.00"):"-",(x.Batting+x.Pitching).ToString("0.00")},bounds);
            }
            if(rows.Count==0)TradeLabel(content,"아직 집계된 경기 기록이 없습니다.",23,_muted,.025f,.83f,.95f,.99f);
        }

        private void DrawFieldingRanking(Transform parent, LeagueSeason season)
        {
            var war = new LeagueWarModel(season);
            RuntimeUI.Button(parent, _leagueOwnOnly ? "우리 구단" : "전체 선수", _panel2, _white,
                new Vector2(.035f,.66f), new Vector2(.19f,.718f), Vector2.zero, Vector2.zero,
                () => { _leagueOwnOnly = !_leagueOwnOnly; ShowLeague(); });
            DrawRankingQualification(parent,.20f,.49f);
            TradeLabel(parent,"수비득점 · OAA · 송구/병살/도루저지",19,_muted,.50f,.66f,.965f,.718f);
            var gamesByClub=season.Standings.ToDictionary(t=>t.Club.Id,t=>t.Games);
            string Position(SeasonPlayerRecord r) => r.FieldingByPosition == null ? r.Player.PrimaryPosition :
                r.FieldingByPosition.OrderByDescending(x => x.Value.Chances + x.Value.SecondaryChances).Select(x => x.Key).FirstOrDefault() ?? r.Player.PrimaryPosition;
            var players=season.Players.Values.Where(r=>LeagueWarModel.HasFielding(r)&&(!_leagueOwnOnly||r.LastClubId==0)&&(!_qualifiedLeagueStats||MeetsLeagueQualification(r,gamesByClub,false)));
            var rows = (_fieldingSort == 0 ? ByText(players,r=>r.Player.Name,_fieldingDescending)
                : _fieldingSort == 1 ? ByText(players,r=>LeagueName(_session.League.Clubs[r.LastClubId]),_fieldingDescending)
                : _fieldingSort == 2 ? ByText(players,Position,_fieldingDescending)
                : ByNumber(players,r=>_fieldingSort switch
                {
                    3 => r.Batting.Defense.Chances, 4 => r.Batting.Defense.Converted,
                    5 => r.Batting.Defense.OutsAboveExpected, 6 => r.Batting.Defense.SecondaryChances > 0 ?
                        (double?)r.Batting.Defense.SecondarySuccesses / r.Batting.Defense.SecondaryChances : null,
                    7 => war.FieldingRuns(r), 8 => war.FieldingWar(r), _ => null
                },_fieldingDescending)).ToList();
            string[] headers={"선수","구단","포지션","타구 기회","처리 아웃","~OAA","보조 성공","수비득점","수비 WAR"};
            float[] bounds={0,.15f,.30f,.39f,.50f,.61f,.70f,.81f,.90f,1f};
            var content=LeagueTable(parent,headers,bounds,rows.Count,.65f,next=>
            {
                ChangeSort(ref _fieldingSort,ref _fieldingDescending,next,next>=3); ShowLeague();
            },_fieldingSort,_fieldingDescending);
            for(int i=0;i<rows.Count;i++)
            {
                var r=rows[i]; var f=r.Batting.Defense;
                var row=LeagueRow(content,i,r.LastClubId==0,()=>ShowPlayerDetail(r.Player));
                LeagueColumns(row.transform,new[]{DisplayPlayerName(r.Player),LeagueName(_session.League.Clubs[r.LastClubId]),Position(r),
                    f.Chances.ToString(),f.Converted.ToString(),f.OutsAboveExpected.ToString("+0.0;-0.0;0.0"),
                    f.SecondaryChances>0?f.SecondarySuccesses+"/"+f.SecondaryChances:"-",
                    war.FieldingRuns(r).ToString("+0.0;-0.0;0.0"),war.FieldingWar(r).ToString("+0.00;-0.00;0.00")},bounds);
            }
            if(rows.Count==0)TradeLabel(content,"수비 기여 기록이 없습니다. 업데이트 이후 진행한 경기부터 집계됩니다.",23,_muted,.025f,.83f,.95f,.99f);
        }

        private void ShowReplacementStandard(LeagueSeason season, LeagueWarModel war)
        {
            var dialog=RosterDialog("ReplacementStandard",.13f,.08f);
            TradeLabel(dialog.transform,season.Year+"년 대체선수 기준 (~WAR)",32,_white,.035f,.89f,.965f,.98f,true);
            TradeLabel(dialog.transform,"대체선수로만 구성한 팀의 기준 승률 .294 / 야수 57% · 투수 43%",22,_muted,.035f,.82f,.965f,.89f);
            TradeLabel(dialog.transform,"1승 환산 "+war.RunsPerWin.ToString("0.00")+"득점 / "+(war.HasLeagueSample?"현재 시즌 기록 기준":"개막 전 기본값"),22,_green,.035f,.75f,.965f,.82f);
            string[] headers={"포지션","144경기 위치 보정 / 지표","대체선수 기준 (600 PA)"};
            float[] bounds={0,.23f,.56f,1f};
            var content=LeagueTable(dialog.transform,headers,bounds,11,.73f);
            string[] pos={"C","SS","2B","3B","CF","LF","RF","1B","DH"};
            for(int i=0;i<pos.Length;i++)
            {
                var row=LeagueRow(content,i,false);
                LeagueColumns(row.transform,new[]{pos[i],LeagueWarModel.PositionRunsPerSeason(pos[i]).ToString("+0.0;-0.0;0.0")+"점","~wRC+ "+war.ReplacementWrcPlus(pos[i]).ToString("0")},bounds);
            }
            LeagueColumns(LeagueRow(content,9,false).transform,new[]{"SP","대체 FIP",war.ReplacementFip(true).ToString("0.00")},bounds);
            LeagueColumns(LeagueRow(content,10,false).transform,new[]{"RP / CP","대체 FIP",war.ReplacementFip(false).ToString("0.00")},bounds);
            TradeLabel(dialog.transform,"타구·송구 및 구장·날씨 보정 반영 / 구원 등판 중요도는 미반영합니다.",18,_muted,.035f,.01f,.76f,.055f);
            RuntimeUI.Button(dialog.transform,"닫기",_session.ClubColor,_white,new Vector2(.80f,.005f),new Vector2(.965f,.052f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private string BracketName(LeagueClub team) => team == null ? "미정" : LeagueName(team);
        private static string StageName(int stage) => stage == -2 ? "1위 결정전" : stage == -3 ? "5위 결정전" :
            stage == 0 ? "와일드카드" : stage == 1 ? "준플레이오프" : stage == 2 ? "플레이오프" : "한국시리즈";

        private void DrawPlayoff(Transform parent, LeagueSeason season)
        {
            var bracket = season.Postseason;
            if (bracket == null)
            {
                var rank = season.Ranked();
                TradeLabel(parent, "정규시즌 진행 중 · 포스트시즌 예상 진출", 27, _white, 0.035f, 0.63f, 0.965f, 0.72f, true);
                string[] stages = { "한국시리즈 직행", "플레이오프 직행", "준플레이오프 직행", "와일드카드 우위", "와일드카드 도전" };
                for (int i = 0; i < 5; i++)
                {
                    float upper = 0.60f - i * 0.095f;
                    var row = RuntimeUI.Panel(parent, "PlayoffSeed", rank[i].Club.Id == 0 ? new Color(0.10f, 0.20f, 0.31f) : _panel,
                        new Vector2(0.035f, upper - 0.08f), new Vector2(0.965f, upper), Vector2.zero, Vector2.zero);
                    TradeLabel(row.transform, (i + 1) + "위  " + (season.GamesPlayed == 0 ? "미확정" : LeagueName(rank[i].Club)), 24, _white, 0.02f, 0, 0.40f, 1, true);
                    TradeLabel(row.transform, stages[i], 22, _green, 0.43f, 0, 0.98f, 1);
                }
                return;
            }

            string own = bracket.SeedsConfirmed ? (bracket.Seeds.Any(c => c.Id == 0) ? "우리 구단 진출" : "우리 구단 탈락") : "순위 결정전 대기";
            string headline = bracket.Complete ? "우승  " + LeagueName(bracket.Champion) + "  /  준우승  " + LeagueName(bracket.RunnerUp) :
                bracket.SeedsConfirmed ? own + "  ·  " + bracket.Current.Name + " 진행 중" : own;
            TradeLabel(parent, headline, 24, bracket.Complete ? _green : _white, 0.035f, 0.66f, 0.77f, 0.72f, true);
            var statButton = RuntimeUI.Button(parent, "PS 누적기록", _panel2, _white,
                new Vector2(0.79f, 0.66f), new Vector2(0.965f, 0.72f), Vector2.zero, Vector2.zero,
                () => ShowPostseasonStats(bracket));
            statButton.interactable = bracket.GamesPlayed > 0;
            string[] headers = { "단계", "대진 (상위 / 하위)", "전적", "진출 · 우승", "상태" };
            float[] bounds = { 0f, 0.19f, 0.50f, 0.64f, 0.84f, 1f };
            var content = LeagueTable(parent, headers, bounds, 4 + bracket.Tiebreakers.Count + (bracket.NextTiebreaker == null ? 0 : 1), 0.65f);
            int index = 0;
            foreach (var game in bracket.Tiebreakers.Concat(bracket.NextTiebreaker == null ? Enumerable.Empty<BallGame>() : new[] { bracket.NextTiebreaker }))
            {
                var winner = game.Played ? (game.HomeRuns >= game.AwayRuns ? game.Home : game.Away) : null;
                string[] vals = { StageName(game.PostseasonStage), LeagueName(game.Home) + " / " + LeagueName(game.Away),
                    game.Played ? game.HomeRuns + " : " + game.AwayRuns : "-", BracketName(winner),
                    game.Played ? "종료" : game.Date.ToString("MM.dd") };
                var row = LeagueRow(content, index++, game.Involves(0), game.Played ? (Action)(() => ShowBoxScore(game)) : null);
                LeagueColumns(row.transform, vals, bounds);
            }
            string[] entrant = { "4위 / 5위", "3위 / WC 승자", "2위 / 준PO 승자", "1위 / PO 승자" };
            for (int stage = 0; stage < 4; stage++)
            {
                var series = bracket.Series.FirstOrDefault(x => x.Stage == stage);
                string fixture = series != null ? LeagueName(series.Higher) + " / " + LeagueName(series.Lower) :
                    bracket.SeedsConfirmed && stage > 0 ? LeagueName(bracket.Seeds[3 - stage]) + " / 미정" : entrant[stage];
                string status = series == null ? "대기" : series.Complete ? "종료" : series.NextGame.Date.ToString("MM.dd") + " 예정";
                string[] vals = { StageName(stage), fixture, series == null ? "-" : series.Score,
                    series == null || !series.Complete ? "-" : LeagueName(series.Winner), status };
                bool ownSeries = series != null && (series.Higher.Id == 0 || series.Lower.Id == 0);
                var row = LeagueRow(content, index++, ownSeries, series == null ? null : (Action)(() => ShowPostseasonSeries(series)));
                LeagueColumns(row.transform, vals, bounds, false, series != null && series.Complete && stage == 3 ? _green : _white);
            }
        }

        private void ShowPostseasonSeries(PostseasonSeries series)
        {
            var dialog = RosterDialog("PostseasonSeries", 0.10f, 0.09f);
            TradeLabel(dialog.transform, series.Name + "  ·  " + LeagueName(series.Higher) + " vs " + LeagueName(series.Lower), 32, _white, 0.035f, 0.89f, 0.965f, 0.98f, true);
            string format = series.Stage == 0 ? "4위 1승/무 진출 · 5위 2승 필요" : series.Target + "승 선착";
            string summary = series.Complete ? "승리  " + LeagueName(series.Winner) + (series.Mvp == null ? "" : "  /  시리즈 MVP  " + series.Mvp.Player.Name) :
                "다음 경기  " + series.NextGame.Date.ToString("MM.dd") + " · " + LeagueName(series.NextGame.Home) + " 홈";
            TradeLabel(dialog.transform, format + "   |   " + series.Score, 22, _muted, 0.035f, 0.82f, 0.965f, 0.89f);
            TradeLabel(dialog.transform, summary + (series.Resolution.Length > 0 ? "  ·  " + series.Resolution : ""), 23, _green, 0.035f, 0.75f, 0.965f, 0.82f, true);
            string[] headers = { "경기", "원정팀", "홈팀", "스코어", "결과", "일자" };
            float[] bounds = { 0f, 0.13f, 0.34f, 0.55f, 0.69f, 0.85f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "SeriesHeader", _panel2, new Vector2(0.035f, 0.68f), new Vector2(0.965f, 0.74f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, headers, bounds, true);
            var content = RuntimeUI.ScrollArea(dialog.transform, "SeriesGames", new Vector2(0.035f, 0.13f), new Vector2(0.965f, 0.67f), Vector2.zero, Vector2.zero,
                Mathf.Max(360f, (series.Games.Count + (series.NextGame == null ? 0 : 1)) * 59f));
            int index = 0;
            foreach (var game in series.Games.Concat(series.NextGame == null ? Enumerable.Empty<BallGame>() : new[] { series.NextGame }))
            {
                string outcome = !game.Played ? "예정" : game.AwayRuns == game.HomeRuns ? "무승부" : LeagueName(game.AwayRuns > game.HomeRuns ? game.Away : game.Home);
                var row = LeagueRow(content, index, game.Involves(0), game.Played ? (Action)(() => ShowBoxScore(game)) : null);
                LeagueColumns(row.transform, new[] { (index + 1) + "차전", LeagueName(game.Away), LeagueName(game.Home),
                    game.Played ? game.AwayRuns + " : " + game.HomeRuns : "-", outcome, game.Date.ToString("MM.dd") }, bounds);
                index++;
            }
            RuntimeUI.Button(dialog.transform, "닫기", _session.ClubColor, _white, new Vector2(0.81f, 0.03f), new Vector2(0.965f, 0.105f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowPostseasonStats(PostseasonBracket bracket)
        {
            var dialog = RosterDialog("PostseasonStats", 0.13f, 0.08f);
            TradeLabel(dialog.transform, "포스트시즌 누적 선수 기록", 33, _white, 0.035f, 0.88f, 0.965f, 0.98f, true);
            TradeLabel(dialog.transform, "와일드카드 ~ 한국시리즈 / 정규시즌 및 결정전 제외", 21, _muted, 0.035f, 0.81f, 0.965f, 0.88f);
            string[] headers = { "선수", "구단", "경기", "기록" };
            float[] bounds = { 0f, 0.21f, 0.40f, 0.50f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "PSStatsHeader", _panel2, new Vector2(0.035f, 0.73f), new Vector2(0.965f, 0.80f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, headers, bounds, true);
            var records = bracket.Players.Values.OrderByDescending(x => ChampionshipAwards.Value(x, 0.32f, 4.3f)).ThenBy(x => x.Player.Name).ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "PSStats", new Vector2(0.035f, 0.13f), new Vector2(0.965f, 0.72f), Vector2.zero, Vector2.zero, Mathf.Max(400f, records.Count * 59f));
            for (int i = 0; i < records.Count; i++)
            {
                var r = records[i]; var row = LeagueRow(content, i, r.LastClubId == 0);
                LeagueColumns(row.transform, new[] { DisplayPlayerName(r.Player), LeagueName(_session.League.Clubs[r.LastClubId]),
                    (r.BattingGames + r.PitchingGames).ToString(), ChampionshipAwards.Summary(r) }, bounds);
            }
            RuntimeUI.Button(dialog.transform, "닫기", _session.ClubColor, _white, new Vector2(0.81f, 0.03f), new Vector2(0.965f, 0.105f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private int _seasonAwardTab;
        private static int SeasonAwardGroup(string category)
        {
            if(category.StartsWith("골든글러브"))return 1;
            if(category.StartsWith("수비상"))return 3;
            if(category.Contains("MVP") || category=="신인상")return 0;
            return 2;
        }
        private void DrawAwards(Transform parent, LeagueSeason season)
        {
            string[] tabs={"시즌 주요 시상","골든글러브","타이틀홀더","수비상"};
            for(int i=0;i<tabs.Length;i++)
            {
                int tab=i;float x=.035f+i*.163f;
                RuntimeUI.Button(parent,tabs[i],_seasonAwardTab==i?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.66f),new Vector2(x+.157f,.725f),Vector2.zero,Vector2.zero,
                    ()=>{_seasonAwardTab=tab;ShowLeague();});
            }
            RuntimeUI.Button(parent,"월간 MVP",_panel2,_white,new Vector2(.69f,.66f),new Vector2(.82f,.725f),Vector2.zero,Vector2.zero,
                ()=>ShowPlayerHonors(season,false));
            RuntimeUI.Button(parent,"올스타 명단",_panel2,_white,new Vector2(.825f,.66f),new Vector2(.965f,.725f),Vector2.zero,Vector2.zero,
                ()=>ShowPlayerHonors(season,true));
            var awards=season.Awards==null?new List<SeasonAward>():new List<SeasonAward>(season.Awards.Awards);
            if(_seasonAwardTab==0)
            {
                var final=season.Postseason?.Series.LastOrDefault(s=>s.Stage==3&&s.Complete);
                if(!awards.Any(x=>x.Category=="한국시리즈 MVP"))
                {
                    var ks=new SeasonAward{Category="한국시리즈 MVP",Record=final?.Mvp!=null?ChampionshipAwards.Summary(final.Mvp):"미발표"};
                    if(final?.Mvp!=null)ks.Winners.Add(final.Mvp);
                    awards.Add(ks);
                }
                foreach(var name in new[]{"정규시즌 MVP","올스타 MVP","신인상"})
                    if(!awards.Any(x=>x.Category==name))
                        awards.Add(new SeasonAward{Category=name,Record=name=="올스타 MVP"?"올스타전 MVP 기록 없음":"미발표"});
            }
            awards=awards.Where(x=>SeasonAwardGroup(x.Category)==_seasonAwardTab).ToList();
            if(_seasonAwardTab==0)
            {
                string[] order={"정규시즌 MVP","한국시리즈 MVP","올스타 MVP","신인상"};
                awards=awards.OrderBy(x=>{int n=Array.IndexOf(order,x.Category);return n<0?99:n;}).ToList();
            }
            if(awards.Count==0)
            {
                TradeLabel(parent,"아직 발표된 수상자가 없습니다. (시상식 11월 20일 예정)",24,_muted,.035f,.48f,.965f,.63f);
                return;
            }
            var headers = new[] { "시상 부문", "수상 선수", "구단", "기록" };
            float[] bounds = { 0f, 0.25f, 0.45f, 0.62f, 1f };
            var content = LeagueTable(parent, headers, bounds, awards.Sum(a => Math.Max(1, a.Winners.Count)), 0.65f);
            int index = 0;
            foreach (var award in awards)
            {
                if (award.Winners.Count == 0)
                {
                    var row = LeagueRow(content, index++, false);
                    LeagueColumns(row.transform, new[] { award.Category, "-", "-", award.Record }, bounds);
                    continue;
                }
                foreach (var winner in award.Winners)
                {
                    var row = LeagueRow(content, index++, winner.LastClubId == 0);
                    LeagueColumns(row.transform, new[] { award.Category + (award.Winners.Count > 1 ? " (공동)" : ""),
                        DisplayPlayerName(winner.Player), LeagueName(_session.League.Clubs[winner.LastClubId]), award.Record }, bounds);
                }
            }
        }

        private void ShowPlayerHonors(LeagueSeason season, bool allStar, bool listView = false)
        {
            var dialog = RosterDialog("PlayerHonors", .08f, .055f);
            var date = _session.Calendar.CurrentDate;
            var honors = allStar ? PlayerHonors.AllStars(season, date) : Enumerable.Range(3, 7)
                .Select(m => PlayerHonors.Monthly(season, m, date)).Where(h => h != null).ToList();
            TradeLabel(dialog.transform, season.Year + (allStar ? " 올스타 선정 명단" : " 월간 MVP"), 36, _white, .035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform, allStar ? "7월 15일 발표 · 실제 포지션 및 전반기 성적 기준 · 최대 28명" :
                "월 종료 후 발표 · 실제 타격·투구 기여도 기준 · 리그 통합 1명", 21, _muted, .035f,.83f,.965f,.91f);
            if (allStar && !listView)
                DrawAllStarDiamonds(dialog.transform, season, honors);
            else
            {
                float[] bounds = { 0f,.14f,.32f,.49f,.87f,1f };
                var content = CareerTable(dialog.transform, new[]{allStar ? "포지션" : "수상월", "선수", "구단", "선정 기록", "인터뷰"}, bounds, honors.Count, .82f);
                for (int i=0;i<honors.Count;i++)
                {
                    var honor=honors[i];
                    var row=LeagueRow(content,i,honor.ClubId==0,()=>ShowHonorInterview(honor,RememberModalScroll(()=>ShowPlayerHonors(season,allStar,listView))));
                    LeagueColumns(row.transform,new[]{allStar ? honor.Position : honor.Date.AddMonths(-1).Month+"월",
                        DisplayPlayerName(honor.Player),LeagueName(_session.League.Clubs[honor.ClubId]),honor.Record,"보기 ▶"},bounds);
                }
                if (honors.Count==0) TradeLabel(content, allStar ? "올스타 발표 예정이거나 선정 가능한 선수가 없습니다." :
                    "아직 종료된 달의 MVP가 없습니다.",24,_muted,.02f,.82f,.98f,.98f);
            }
            if (allStar)
                RuntimeUI.Button(dialog.transform,listView ? "다이아몬드" : "표로 보기",_panel2,_white,
                    new Vector2(.30f,.025f),new Vector2(.53f,.09f),Vector2.zero,Vector2.zero,
                    ()=>ShowPlayerHonors(season,true,!listView));
            RuntimeUI.Button(dialog.transform, allStar ? "월간 MVP" : "올스타",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.28f,.09f),
                Vector2.zero,Vector2.zero,()=>ShowPlayerHonors(season,!allStar));
            RuntimeUI.Button(dialog.transform,"닫기",_session.ClubColor,_white,new Vector2(.75f,.025f),new Vector2(.965f,.09f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowHonorInterview(PlayerHonor honor, Action back)
        {
            var dialog=RosterDialog("HonorInterview",.15f,.09f);
            TradeLabel(dialog.transform,honor.Category+" 인터뷰 · "+DisplayPlayerName(honor.Player),34,_white,.04f,.86f,.96f,.97f,true);
            TradeLabel(dialog.transform,LeagueName(_session.League.Clubs[honor.ClubId])+" · "+honor.Date.ToString("yyyy.MM.dd"),21,_muted,.04f,.79f,.96f,.86f);
            var content=RuntimeUI.ScrollArea(dialog.transform,"HonorInterviewBody",new Vector2(.04f,.18f),new Vector2(.96f,.78f),Vector2.zero,Vector2.zero,Mathf.Max(460f,(honor.Interview.Length/32f+12)*34f));
            RuntimeUI.Label(content,honor.Interview,24,_white,TextAnchor.UpperLeft,FontStyle.Normal,new Vector2(.02f,0),new Vector2(.98f,1),Vector2.zero,Vector2.zero);
            RuntimeUI.Button(dialog.transform,"선수 정보",_panel2,_white,new Vector2(.04f,.035f),new Vector2(.33f,.13f),Vector2.zero,Vector2.zero,
                ()=>ShowPlayerDetail(honor.Player,()=>ShowHonorInterview(honor,back)));
            RuntimeUI.Button(dialog.transform,"뒤로",_session.ClubColor,_white,new Vector2(.72f,.035f),new Vector2(.96f,.13f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

        private void ShowBoxScore(BallGame game, Action back = null)
        {
            var dialog = RosterDialog("BoxScore", 0.08f, 0.06f);
            TradeLabel(dialog.transform, LeagueName(game.Away) + "  " + game.AwayRuns + " : " + game.HomeRuns + "  " + LeagueName(game.Home),
                37, _white, 0.04f, 0.91f, 0.96f, 0.98f, true);
            string attendance = game.Business == null ? "" : "  ·  관중 " + game.Business.Attendance.ToString("N0") + "명" +
                (game.Business.SoldOut ? " (매진)" : "") + "  /  입장수익 " + game.Business.TicketRevenueEok.ToString("0.00") + "억";
            TradeLabel(dialog.transform, FormatDate(game.Date) + "  ·  " + (game.IsFutures ? "퓨처스리그 · " + (game.AwayInnings.Count > 9 ? "승부치기 · " : "") : "") + (game.PostseasonStage != -1 ? StageName(game.PostseasonStage) + " · " : "") + (game.Forfeit ? "엔트리 부족 몰수경기" : "경기 종료") + attendance + (game.Environment==null?"":" · "+game.Environment.WeatherShort),
                21, _muted, 0.04f, 0.86f, 0.96f, 0.91f);
            var honor = PlayerHonors.Match(game);
            TradeLabel(dialog.transform, honor == null ? "수훈선수 없음" : "★ 수훈선수  " + DisplayPlayerName(honor.Player) + " (" + LeagueName(_session.League.Clubs[honor.ClubId]) + ") · " + honor.Record,
                20, _white, .04f,.805f,.76f,.855f,true);
            if (honor != null) RuntimeUI.Button(dialog.transform,"인터뷰",_panel2,_white,new Vector2(.78f,.805f),new Vector2(.96f,.855f),
                Vector2.zero,Vector2.zero,()=>ShowHonorInterview(honor,RememberModalScroll(()=>ShowBoxScore(game,back))));
            var score = RuntimeUI.Panel(dialog.transform, "LineScore", _panel2, new Vector2(0.04f, 0.68f), new Vector2(0.96f, 0.80f), Vector2.zero, Vector2.zero);
            int actualInnings = game.Forfeit ? 9 : Math.Max(9, game.AwayInnings.Count);
            int innings = Math.Min(15, actualInnings);
            float step = 0.68f / innings;
            TradeLabel(score.transform, "원정", 20, _white, 0.02f, 0.34f, 0.19f, 0.66f, true);
            TradeLabel(score.transform, "홈", 20, _white, 0.02f, 0.02f, 0.19f, 0.34f, true);
            for (int i = 0; i < innings; i++)
            {
                float x = 0.19f + i * step;
                string a = i >= game.AwayInnings.Count ? "-" : game.AwayInnings[i].ToString();
                string h = i >= game.HomeInnings.Count || game.HomeInnings[i] < 0 ? "-" : game.HomeInnings[i].ToString();
                bool grouped = i == innings - 1 && actualInnings > innings;
                if (grouped) { a = game.AwayInnings.Skip(i).Sum().ToString(); h = game.HomeInnings.Skip(i).Where(v => v >= 0).Sum().ToString(); }
                RuntimeUI.Label(score.transform, (i + 1) + (grouped ? "+" : ""), 19, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                    new Vector2(x, 0.67f), new Vector2(x + step, 1), Vector2.zero, Vector2.zero);
                RuntimeUI.Label(score.transform, a, 21, _white, TextAnchor.MiddleCenter, FontStyle.Normal,
                    new Vector2(x, 0.34f), new Vector2(x + step, 0.67f), Vector2.zero, Vector2.zero);
                RuntimeUI.Label(score.transform, h, 21, _white, TextAnchor.MiddleCenter, FontStyle.Normal,
                    new Vector2(x, 0.01f), new Vector2(x + step, 0.34f), Vector2.zero, Vector2.zero);
            }
            TradeLabel(score.transform, "R / H", 19, _muted, 0.88f, 0.67f, 0.99f, 1, true);
            TradeLabel(score.transform, game.AwayRuns + " / " + game.AwayHits, 21, _white, 0.88f, 0.34f, 0.99f, 0.67f);
            TradeLabel(score.transform, game.HomeRuns + " / " + game.HomeHits, 21, _white, 0.88f, 0.01f, 0.99f, 0.34f);
            DrawBoxTeam(dialog.transform, LeagueName(game.Away), game.AwayBatters, game.AwayPitchers, 0.04f);
            DrawBoxTeam(dialog.transform, LeagueName(game.Home), game.HomeBatters, game.HomePitchers, 0.51f);
            if (game.Injuries.Count > 0)
                RuntimeUI.Button(dialog.transform, "경기 부상 기록 (" + game.Injuries.Count + ")", _panel2, _white,
                    new Vector2(0.04f, 0.026f), new Vector2(0.34f, 0.09f), Vector2.zero, Vector2.zero,
                    () => ShowModal("경기 부상 기록", string.Join("\n\n", game.Injuries.Select(e => e.Player.Name + " · " + e.Diagnosis + " / " + InjuryData.SeverityLabel(e.Severity) + "\n발생 " + FormatDate(e.Start) + " / " + (e.ActualReturn.HasValue && e.ActualReturn.Value <= _session.Calendar.CurrentDate ? "복귀 " + FormatDate(e.ActualReturn.Value) : "복귀 예상 " + FormatDate(e.ExpectedReturn)))), "확인"));
            var tactics = RuntimeUI.Button(dialog.transform, game.TacticalReport == null ? "전술 기록 없음" : "감독 전술 로그", _panel2, _white,
                new Vector2(0.37f, 0.026f), new Vector2(0.64f, 0.09f), Vector2.zero, Vector2.zero, () => ShowTacticsReport(game));
            tactics.interactable = game.TacticalReport != null;
            var envButton=RuntimeUI.Button(dialog.transform,"구장·날씨",_panel2,_white,new Vector2(.65f,.026f),new Vector2(.81f,.09f),Vector2.zero,Vector2.zero,
                ()=>ShowModal("구장·날씨",game.Environment?.Detail??"기상 기록이 없습니다.","확인"));
            envButton.interactable=game.Environment!=null;
            RuntimeUI.Button(dialog.transform, "닫기", _session.ClubColor, _white,
                new Vector2(0.83f, 0.026f), new Vector2(0.96f, 0.09f), Vector2.zero, Vector2.zero, back ?? (Action)CloseModal);
        }

        private void DrawBoxTeam(Transform parent, string name, List<BattingLine> bats, List<PitchingLine> arms, float x)
        {
            TradeLabel(parent, name, 24, _white, x, 0.61f, x + 0.45f, 0.67f, true);
            var content = RuntimeUI.ScrollArea(parent, "BoxTeam", new Vector2(x, 0.10f), new Vector2(x + 0.45f, 0.61f), Vector2.zero, Vector2.zero,
                Mathf.Max(460f, (bats.Count + arms.Count + 2) * 31f));
            int index = 0;
            void BoxRow(string value, bool header)
            {
                float y = -index++ * 31;
                var row = RuntimeUI.Panel(content, "BoxRow", header ? _panel2 : _panel, new Vector2(0, 1), new Vector2(1, 1),
                    new Vector2(0, y - 29), new Vector2(0, y));
                TradeLabel(row.transform, value, 19, header ? _muted : _white, 0.02f, 0, 0.98f, 1, header);
            }
            BoxRow("타자 / 포지션        타수   안타   홈런   타점   득점", true);
            foreach (var b in bats.OrderBy(b => b.LineupSlot == 0 ? int.MaxValue : b.LineupSlot).ThenBy(b => b.EntryInning))
                BoxRow((b.LineupSlot > 0 ? b.LineupSlot + " " : "") + b.Player.Name + " " + b.Position + (b.LineupSlot > 0 && b.EntryRole != "선발" ? " [" + b.EntryRole + "]" : "") + "     " + b.AB + "       " + b.H + "       " + b.HR + "       " + b.RBI + "       " + b.R, false);
            BoxRow("투수                       이닝   실점   탈삼진   볼넷", true);
            foreach (var p in arms)
                BoxRow(p.Player.Name + (p.W > 0 ? " (승)" : p.L > 0 ? " (패)" : p.Saves > 0 ? " (S)" : p.Holds > 0 ? " (H)" : "") +
                    "     " + p.IP + "       " + p.R + "       " + p.K + "       " + p.BB, false);
        }
    }
}
