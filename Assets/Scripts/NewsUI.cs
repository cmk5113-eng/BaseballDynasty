using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public enum NewsFeedTopic
    {
        All, Games, MatchHonors, Milestones, ClubEvents, Contracts,
        Players, Events, Finance, League, National
    }

    // Display groupings only; existing news records and save versions stay unchanged.
    public static class NewsFeedQuery
    {
        public static readonly string[] Labels =
        {
            "전체", "경기결과", "수훈선수", "마일스톤", "구단행사", "계약",
            "선수동향", "이벤트", "재정", "리그", "국가대표"
        };

        private static bool Has(string value, params string[] words) =>
            words.Any(word => (value ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool IsDigest(NewsArticle a) =>
            a.Category == NewsCategory.Market && Has(a.Headline, "운영 동향");

        private static bool DigestContains(NewsArticle a, NewsFeedTopic topic)
        {
            string b = a.Body ?? "";
            return topic switch
            {
                NewsFeedTopic.Contracts => Has(b, "트레이드:", "드래프트:", "신인 계약:", "트라이아웃", "계약:",
                    "재계약", "영입:", "방출:", "포스팅:", "보상선수:", "해외 이적:"),
                NewsFeedTopic.Players => Has(b, "입대:", "전역:", "병역:", "은퇴:", "군 복무:"),
                NewsFeedTopic.Finance => Has(b, "모기업 지원:", "재정 긴축:", "재정:", "스폰서:"),
                NewsFeedTopic.ClubEvents => Has(b, "전략 변경:", "시즌 중 전략 변경:"),
                _ => false
            };
        }

        public static NewsFeedTopic Topic(NewsArticle a)
        {
            string h = a.Headline ?? "";
            if (JoiningCeremony.IsCeremony(a)) return NewsFeedTopic.ClubEvents;
            if (h.StartsWith(LegendSuccession.NewsPrefix,StringComparison.Ordinal)) return NewsFeedTopic.Events;
            if (h.StartsWith(PlayerLifeEvents.NewsPrefix,StringComparison.Ordinal) ||
                h.StartsWith(PlayerLifeEvents.DisciplinePrefix,StringComparison.Ordinal) ||
                h.StartsWith(PlayerLifeEvents.DonationPrefix,StringComparison.Ordinal)) return NewsFeedTopic.Events;
            if (a.DecisionId > 0 || Has(h, "대응 기한 경과 ·", "대응 완료 ·")) return NewsFeedTopic.Events;
            if (IsDigest(a))
            {
                // Mixed AI summaries may be reached through every relevant group.
                foreach (var group in new[] { NewsFeedTopic.Contracts, NewsFeedTopic.Players, NewsFeedTopic.Finance, NewsFeedTopic.ClubEvents })
                    if (DigestContains(a, group)) return group;
                return NewsFeedTopic.ClubEvents;
            }
            if (a.Category == NewsCategory.Medical || Has(h, "은퇴", "부상", "재활", "입대", "전역", "병역", "군 복무", "군복무",
                "군입대", "상무 입단", "전역 복귀", "명예의 전당", "영구결번"))
                return NewsFeedTopic.Players;
            if (Has(h, "국가대표", "국대", "국제대회", "WBC", "프리미어12", "프리미어 12",
                "올림픽", "아시안게임", "아시안 게임"))
                return NewsFeedTopic.National;
            if (Has(h, "수훈선수")) return NewsFeedTopic.MatchHonors;
            if (Has(h, "기록 도전", "통산", "신기록", "기록 달성", "칭호 획득", "100년의 역사 완성"))
                return NewsFeedTopic.Milestones;
            if (Has(h, "MVP", "올스타", "골든글러브", "골드글러브", "우승", "시상식", "신인상", "수상",
                "포스트시즌 결과", "포스트시즌 진출", "한국시리즈", "순위 확정", "시즌 일정 확정", "시즌 결산"))
                return NewsFeedTopic.League;
            if (a.Category == NewsCategory.Finance || Has(h, "월간 결산", "재정", "후원 계약", "스폰서", "미디어 중계 파트너",
                "흑자", "적자", "사업 성과"))
                return NewsFeedTopic.Finance;
            if (a.Category == NewsCategory.Market || Has(h, "FA 보상", "보상선수 지명", "트레이드", "드래프트", "신인 지명",
                "신인 계약", "트라이아웃", "포스팅", "해외 진출", "해외 이적", "외국인 계약", "연봉 재계약", "계약 연장 옵션"))
                return NewsFeedTopic.Contracts;
            if (Has(h, "특수능력", "멘토링", "주목할 신예", "세대교체", "프로 1군 첫 출전", "퓨처스에서 1군",
                "월의 반전", "주장 선임", "기량", "선수 성장", "선수 육성", "복귀 가능"))
                return NewsFeedTopic.Players;
            if (a.Category == NewsCategory.Clubhouse || a.Category == NewsCategory.Event ||
                Has(h, "불만", "갈등", "이적 요청", "선수 간", "돌발 사건"))
                return NewsFeedTopic.Events;
            // Club publicity tied to a match (e.g. sell-out or attendance milestone) is not a box score.
            if (a.Category == NewsCategory.Club && (Has(a.Source, "홍보실") ||
                Has(h, "입단식", "팬미팅", "개최", "공사", "완공", "개장", "매진", "관중 돌파", "관중 결산", "새 시즌 출범")))
                return NewsFeedTopic.ClubEvents;
            if (a.Game != null || Has(h, "경기", "라이벌 열전", "연승", "연패", "끝내기"))
                return NewsFeedTopic.Games;
            if (a.Player != null) return NewsFeedTopic.Players;
            if (a.Category == NewsCategory.League) return NewsFeedTopic.League;
            return NewsFeedTopic.ClubEvents;
        }

        // Match retention uses the same classification as the visible feed.
        // Avoid the full classifier for older articles that cannot be in either group.
        public static bool IsShortLivedMatchNews(NewsArticle article)
        {
            if (article == null || article.DecisionId > 0) return false;
            string h = article.Headline ?? "";
            if (article.Game == null && !h.Contains("수훈선수") && !h.Contains("경기") &&
                !h.Contains("라이벌 열전") && !h.Contains("연승") && !h.Contains("연패") && !h.Contains("끝내기"))
                return false;
            var topic = Topic(article);
            return topic == NewsFeedTopic.Games || topic == NewsFeedTopic.MatchHonors;
        }

        public static bool MatchesTopic(NewsArticle article, NewsFeedTopic primary, NewsFeedTopic requested) =>
            requested == NewsFeedTopic.All || requested == primary ||
            (IsDigest(article) && DigestContains(article, requested));

        // Ignore spaces within names so both "인천 하버스" and "인천하버스" find the same news.
        private static string Compact(string value) => new string((value ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        public static string[] Tokens(string query) => (query ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
            .Select(Compact).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        public static bool MatchesSearch(NewsArticle a, string[] tokens, string ownName, NewsFeedTopic topic)
        {
            if (tokens == null || tokens.Length == 0) return true;
            string gameClubs = a.Game == null ? "" : (a.Game.Away?.Name(ownName) ?? "") + " " + (a.Game.Home?.Name(ownName) ?? "");
            string searchable = Compact(string.Join("\n", new[] { a.Headline, a.Body, a.Source, a.Player?.Name,
                gameClubs, NewsroomData.CategoryLabel(a.Category), Labels[(int)topic], a.Date.ToString("yyyy.MM.dd") }));
            return tokens.All(t => searchable.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static bool TryPeriod(string input, out int year, out int month, out int day)
        {
            year = month = day = 0;
            if (string.IsNullOrWhiteSpace(input)) return true;
            var parts = input.Trim().Split(new[] { '-', '.', '/' }, StringSplitOptions.None);
            if (parts.Length > 3 || parts[0].Length != 4 || !int.TryParse(parts[0], out year) || year < 1 || year > 9999)
                return false;
            if (parts.Length >= 2 && (!int.TryParse(parts[1], out month) || month < 1 || month > 12)) return false;
            if (parts.Length == 3 && (!int.TryParse(parts[2], out day) || day < 1 || day > DateTime.DaysInMonth(year, month))) return false;
            return true;
        }

        public static bool MatchesPeriod(NewsArticle a, int year, int month, int day) =>
            (year == 0 || a.Date.Year == year) && (month == 0 || a.Date.Month == month) && (day == 0 || a.Date.Day == day);

        public static bool MatchesClub(NewsArticle a, LeagueClub club, string ownName)
        {
            if (club == null || (a.Internal && club.Id != 0)) return false;
            if (a.ClubId == club.Id || (club.Id == 0 && a.OwnRelated) || (a.Game != null && a.Game.Involves(club.Id))) return true;
            // Historical FA articles may have ClubId=-1 despite explicitly identifying both clubs.
            string name = club.Name(ownName);
            return !string.IsNullOrWhiteSpace(name) && ((a.Headline ?? "").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (a.Body ?? "").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static bool IsLeagueNews(NewsArticle a) => !a.Internal &&
            (a.Category == NewsCategory.League || a.Category == NewsCategory.Market || a.Category == NewsCategory.Medical ||
                (a.Headline??"").StartsWith(PlayerLifeEvents.DisciplinePrefix,StringComparison.Ordinal));

        public static bool IsImportant(NewsArticle a)
        {
            if (a.DecisionId > 0 || a.Internal || a.Category == NewsCategory.Market || a.Category == NewsCategory.Medical ||
                (a.Headline??"").StartsWith(PlayerLifeEvents.DisciplinePrefix,StringComparison.Ordinal) ||
                (a.Headline??"").StartsWith(LegendSuccession.NewsPrefix,StringComparison.Ordinal)) return true;
            return Has(a.Headline, "은퇴", "우승", "신기록", "통산", "최초", "MVP", "수상", "계약", "포스팅", "올스타");
        }

        public static bool MatchesOptions(NewsArticle a, LeagueClub ownClub, string ownName,
            bool ownOnly, bool importantOnly, bool unreadOnly) =>
            (!ownOnly || MatchesClub(a, ownClub, ownName)) &&
            (!importantOnly || IsImportant(a)) && (!unreadOnly || !a.Read);
    }

    // Display-only rich text: plain article history/search remain unchanged.
    public sealed class NewsNameHighlighter
    {
        private readonly Dictionary<string, bool> _unambiguous;
        private readonly System.Text.RegularExpressions.Regex _pattern;
        private readonly Func<int, IEnumerable<PlayerData>> _seasonPlayers;
        private readonly Dictionary<int, Dictionary<string, bool>> _seasonNames = new();

        public NewsNameHighlighter(IEnumerable<PlayerData> players, Func<int, IEnumerable<PlayerData>> seasonPlayers = null)
        {
            _seasonPlayers = seasonPlayers;
            var groups = players.Where(p => p != null && !string.IsNullOrWhiteSpace(p.Name)).Distinct()
                .GroupBy(p => p.Name, StringComparer.Ordinal).Where(g => g.Any(p => p.OverTenWar)).ToList();
            _unambiguous = groups.ToDictionary(g => g.Key, g => g.All(p => p.OverTenWar), StringComparer.Ordinal);
            if (groups.Count > 0)
                _pattern = new System.Text.RegularExpressions.Regex("(?<![A-Za-z])(?:" +
                    string.Join("|", groups.Select(g => g.Key).OrderByDescending(n => n.Length)
                        .Select(System.Text.RegularExpressions.Regex.Escape)) + ")(?![A-Za-z])");
        }

        public string Format(string value, NewsArticle article)
        {
            value ??= "";
            if (_pattern == null || value.Length == 0) return value;
            var game = article?.Game;
            var participants = game == null ? null : game.AwayBatters.Concat(game.HomeBatters).Select(b => b.Player)
                .Concat(game.AwayPitchers.Concat(game.HomePitchers).Select(p => p.Player)).Where(p => p != null && !string.IsNullOrEmpty(p.Name)).Distinct()
                .GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.All(p => p.OverTenWar));
            return _pattern.Replace(value, match =>
            {
                string name = match.Value;
                // Exact article/game identity wins over ambiguous historical homonyms.
                bool gold = article?.Player?.Name == name ? article.Player.OverTenWar :
                    participants != null && participants.TryGetValue(name, out bool known) ? known : IsGoldInPeriod(name, article?.Date.Year ?? 0);
                return gold ? "<color=#F5C85B>" + name + "</color>" : name;
            });
        }
        private bool IsGoldInPeriod(string name, int year)
        {
            if (_unambiguous[name]) return true;
            if (_seasonPlayers == null || year <= 1) return false;
            if (!_seasonNames.TryGetValue(year, out var names))
                _seasonNames[year] = names = _seasonPlayers(year).Where(p => p != null && !string.IsNullOrEmpty(p.Name))
                    .Distinct().GroupBy(p => p.Name, StringComparer.Ordinal).ToDictionary(g => g.Key,g => g.All(p => p.OverTenWar),StringComparer.Ordinal);
            return names.TryGetValue(name,out bool gold) && gold;
        }
    }

    public sealed partial class BaseballDynastyApp
    {
        private int _newsFilter, _newsPage, _newsClubId;
        private NewsFeedTopic _newsTopic;
        private bool _newsOwnOnly, _newsUnreadOnly, _newsImportantOnly, _newsOldestFirst;
        private string _newsSearch = "", _newsPeriod = "";
        private int _newsYear, _newsMonth, _newsDay;
        // Cache only numeric IDs, never keep deleted news objects alive.
        private readonly Dictionary<int, NewsFeedTopic> _newsTopicCache = new();

        private NewsFeedTopic CachedNewsTopic(NewsArticle article)
        {
            if (!_newsTopicCache.TryGetValue(article.Id, out var topic))
                _newsTopicCache[article.Id] = topic = NewsFeedQuery.Topic(article);
            return topic;
        }

        private void NewsCheckbox(Transform parent, string label, bool value, float x1, float x2, Action<bool> changed)
        {
            // Use a real Unity Toggle with a separate checkbox graphic. No ToggleGroup:
            // own-team, important and unread conditions are independent.
            var root = RuntimeUI.Panel(parent, "NewsToggle_" + label, _panel2,
                new Vector2(x1,.54f), new Vector2(x2,.60f), Vector2.zero, Vector2.zero);
            var toggle = root.AddComponent<Toggle>();
            toggle.targetGraphic = root.GetComponent<Image>();
            var square = RuntimeUI.Panel(root.transform, "Checkbox", value ? _session.ClubColor : _panel,
                new Vector2(.06f,.5f), new Vector2(.06f,.5f), new Vector2(0,-13), new Vector2(26,13));
            square.GetComponent<Image>().raycastTarget = false;
            var tick = RuntimeUI.Label(square.transform, "✓", 22, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            tick.raycastTarget = false;
            var caption = RuntimeUI.Label(root.transform,label,22,_white,TextAnchor.MiddleLeft,FontStyle.Bold,
                new Vector2(.06f,0), new Vector2(.98f,1), new Vector2(34,0), Vector2.zero);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 14;
            caption.resizeTextMaxSize = 22;
            caption.raycastTarget = false;
            toggle.graphic = tick;
            toggle.SetIsOnWithoutNotify(value);
            tick.canvasRenderer.SetAlpha(value ? 1f : 0f);
            toggle.onValueChanged.AddListener(v => changed(v));
        }

        private void ConfirmMarkAllNewsRead()
        {
            int unread = _session.Newsroom.UnreadCount;
            if (unread == 0) return;
            ShowConfirmModal("모두 읽음", "검색·분류·페이지와 관계없이 전체 뉴스의 미열람 기사 " +
                unread.ToString("N0") + "건을 읽음 처리합니다. 기사와 구단 대응 이슈는 삭제되지 않습니다.",
                "모두 읽음", () =>
                {
                    int changed = _session.Newsroom.MarkAllRead();
                    bool saved = TrySaveCurrent(0, out string error);
                    ReturnToNewsFeed();
                    if (!saved)
                        ShowModal("자동 저장 실패", changed.ToString("N0") + "건은 현재 게임에서 읽음 처리됐습니다.\n" +
                            error + "\n설정에서 수동 저장할 수 있습니다.", "확인");
                });
        }

        private void ClearNewsFilters()
        {
            _newsTopic = NewsFeedTopic.All;
            _newsSearch = _newsPeriod = "";
            _newsYear = _newsMonth = _newsDay = 0;
            _newsOwnOnly = _newsImportantOnly = _newsUnreadOnly = _newsOldestFirst = false;
            _newsPage = 0;
        }

        private void ResetNewsFilters()
        {
            ClearNewsFilters();
            ShowNews();
        }

        private void ReturnToNewsFeed() => RefreshPagePreservingScroll(ShowNews);

        private NewsNameHighlighter NewsNames(IEnumerable<NewsArticle> articles) =>
            new NewsNameHighlighter(CareerPayHistory.KnownPlayers(_session).Concat(articles.Select(a => a.Player)),
                year => _session.League.Seasons.Where(y => y.Year == year).SelectMany(y => y.Players.Keys));

        private static string NewsPreview(string value, int limit = 88)
        {
            value = (value ?? "").Replace("\n", " · ");
            return value.Length <= limit ? value : value.Substring(0, limit) + "…";
        }
        private void ShowNews()
        {
            _session.Newsroom.Synchronize(_session, _session.Calendar.CurrentDate);
            _session.Board.Ensure(_session, _session.Calendar.CurrentDate);
            var page = CreateWorkspacePage(MainSection.News, _newsFilter, "NewsPage", "뉴스");
            RecordTutorial(TutorialAction.News);
            TradeLabel(page.transform, NavigationCatalog.Sections(MainSection.News)[_newsFilter], 36, _white, .04f, .89f, .96f, .98f, true);
            DrawNewsFeed(page.transform);
        }
        private void DrawNewsFeed(Transform parent)
        {
            var newsroom = _session.Newsroom;
            if (_newsTopicCache.Count > newsroom.Articles.Count + 256) _newsTopicCache.Clear();
            var search = RuntimeUI.Input(parent, "선수명 / 구단명 / 기사 내용", new Vector2(.04f,.812f),new Vector2(.59f,.88f),Vector2.zero,Vector2.zero);
            search.text = _newsSearch;
            var period = RuntimeUI.Input(parent, "기간 (2030-01)", new Vector2(.60f,.812f),new Vector2(.795f,.88f),Vector2.zero,Vector2.zero);
            period.text = _newsPeriod;
            void ApplySearch()
            {
                if (!NewsFeedQuery.TryPeriod(period.text, out int year, out int month, out int day))
                {
                    ShowModal("기간 입력 확인", "연도, 연도-월 또는 연도-월-일 형식으로 입력하세요.\n예: 2030 / 2030-01 / 2030-01-15\n비우면 전체 기간입니다.", "확인");
                    return;
                }
                _newsSearch = search.text.Trim(); _newsPeriod = period.text.Trim();
                _newsYear = year; _newsMonth = month; _newsDay = day;
                _newsPage = 0; ShowNews();
            }
            RuntimeUI.Button(parent,"검색",_session.ClubColor,_white,new Vector2(.805f,.812f),new Vector2(.96f,.88f),Vector2.zero,Vector2.zero,ApplySearch);

            var clubs = _session.League.Clubs;
            _newsClubId = Mathf.Clamp(_newsClubId, 0, clubs.Count - 1);
            if (_newsFilter == 2)
            {
                RuntimeUI.Button(parent, "◀", _panel2, _white, new Vector2(.04f,.742f),new Vector2(.10f,.805f),Vector2.zero,Vector2.zero,
                    () => { _newsClubId = (_newsClubId + clubs.Count - 1) % clubs.Count; _newsPage = 0; ShowNews(); });
                TradeLabel(parent, LeagueName(clubs[_newsClubId]), 22, _white, .11f,.742f,.34f,.805f,true);
                RuntimeUI.Button(parent, "▶", _panel2, _white, new Vector2(.35f,.742f),new Vector2(.41f,.805f),Vector2.zero,Vector2.zero,
                    () => { _newsClubId = (_newsClubId + 1) % clubs.Count; _newsPage = 0; ShowNews(); });
            }
            else if (_newsFilter == 0 || _newsFilter == 1)
                RuntimeUI.Button(parent, "입단식 모아보기", _panel2, _white,
                    new Vector2(.04f,.742f),new Vector2(.28f,.805f),Vector2.zero,Vector2.zero,() => ShowJoiningCeremonyArchive());
            if (_newsFilter != 0)
                RuntimeUI.Button(parent, "전체 범위", _panel2, _white,new Vector2(.42f,.742f),new Vector2(.60f,.805f),Vector2.zero,Vector2.zero,
                    () => { _newsFilter=0; _newsPage=0; ShowNews(); });
            else TradeLabel(parent, "팬 여론 " + NewsroomData.ApprovalLabel(newsroom.PublicApproval) + " · 미열람 " + newsroom.UnreadCount + "건",
                18,_muted,.30f,.742f,.68f,.805f);
            var pending = newsroom.Pending;
            RuntimeUI.Button(parent, pending == null ? "구단 대응 기록" : "대응 필요 " + newsroom.Decisions.Count(d=>d.Pending) + "건",
                pending == null ? _panel2 : _session.ClubColor,_white,new Vector2(.70f,.742f),new Vector2(.96f,.805f),Vector2.zero,Vector2.zero,
                () => { if (pending != null) ShowNewsDecision(pending); else ShowNewsDecisions(); });

            // Two balanced rows of larger topic buttons: 6 above, 5 below.
            int firstRowCount = (NewsFeedQuery.Labels.Length + 1) / 2;
            for (int i = 0; i < NewsFeedQuery.Labels.Length; i++)
            {
                var topic = (NewsFeedTopic)i;
                bool upper = i < firstRowCount;
                int column = upper ? i : i - firstRowCount;
                int columns = upper ? firstRowCount : NewsFeedQuery.Labels.Length - firstRowCount;
                float stride = .92f / columns;
                float x = .04f + column * stride, y = upper ? .674f : .607f;
                var button = RuntimeUI.Button(parent,NewsFeedQuery.Labels[i],_newsTopic==topic?_session.ClubColor:_panel2,_white,
                    new Vector2(x,y),new Vector2(x+stride-.006f,y+.06f),Vector2.zero,Vector2.zero,
                    () => { _newsTopic=topic; _newsPage=0; ShowNews(); });
                var label = button.GetComponentInChildren<Text>();
                label.fontSize=22; label.resizeTextForBestFit=true; label.resizeTextMinSize=14; label.resizeTextMaxSize=22;
            }
            NewsCheckbox(parent, "우리 팀 뉴스만", _newsOwnOnly, .04f, .235f,
                value => { _newsOwnOnly = value; _newsPage = 0; ShowNews(); });
            NewsCheckbox(parent, "중요 기사만", _newsImportantOnly, .242f, .418f,
                value => { _newsImportantOnly = value; _newsPage = 0; ShowNews(); });
            NewsCheckbox(parent, "미열람", _newsUnreadOnly, .425f, .555f,
                value => { _newsUnreadOnly = value; _newsPage = 0; ShowNews(); });
            var sort = RuntimeUI.Button(parent,_newsOldestFirst?"오래된 순":"최신 순",_panel2,_white,
                new Vector2(.562f,.54f),new Vector2(.695f,.60f),Vector2.zero,Vector2.zero,
                () => { _newsOldestFirst=!_newsOldestFirst; _newsPage=0; ShowNews(); });
            var readAll = RuntimeUI.Button(parent,"모두 읽음",_panel2,_white,
                new Vector2(.702f,.54f),new Vector2(.843f,.60f),Vector2.zero,Vector2.zero,ConfirmMarkAllNewsRead);
            readAll.interactable = newsroom.UnreadCount > 0;
            var reset = RuntimeUI.Button(parent,"초기화",_panel2,_white,
                new Vector2(.85f,.54f),new Vector2(.96f,.60f),Vector2.zero,Vector2.zero,ResetNewsFilters);
            foreach (var button in new[] { sort, readAll, reset })
            {
                var label = button.GetComponentInChildren<Text>();
                label.fontSize = 22; label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14; label.resizeTextMaxSize = 22;
            }

            var tokens = NewsFeedQuery.Tokens(_newsSearch);
            var filtered = newsroom.FeedArticles
                .Where(a => NewsFeedQuery.MatchesOptions(a, clubs[0], _session.ClubName,
                        _newsOwnOnly, _newsImportantOnly, _newsUnreadOnly) &&
                    NewsFeedQuery.MatchesPeriod(a,_newsYear,_newsMonth,_newsDay))
                .Where(a => _newsFilter == 0 ||
                    (_newsFilter == 1 && NewsFeedQuery.MatchesClub(a, clubs[0], _session.ClubName)) ||
                    (_newsFilter == 2 && NewsFeedQuery.MatchesClub(a, clubs[_newsClubId], _session.ClubName)) ||
                    (_newsFilter == 3 && NewsFeedQuery.IsLeagueNews(a)))
                .Select(a => (Article:a,Topic:CachedNewsTopic(a)))
                .Where(x => NewsFeedQuery.MatchesTopic(x.Article,x.Topic,_newsTopic) &&
                    NewsFeedQuery.MatchesSearch(x.Article,tokens,_session.ClubName,x.Topic));
            var articles = (_newsOldestFirst
                ? filtered.OrderBy(x=>x.Article.Date).ThenBy(x=>x.Article.Id)
                : filtered.OrderByDescending(x=>x.Article.Date).ThenByDescending(x=>x.Article.Id)).ToList();

            const int pageSize = 40;
            int pageCount = Math.Max(1,(articles.Count+pageSize-1)/pageSize);
            _newsPage = Mathf.Clamp(_newsPage,0,pageCount-1);
            var visible = articles.Skip(_newsPage*pageSize).Take(pageSize).ToList();
            var first = RuntimeUI.Button(parent,"처음",_panel2,_white,new Vector2(.04f,.005f),new Vector2(.17f,.055f),Vector2.zero,Vector2.zero,
                () => { _newsPage=0; ShowNews(); });
            var prev = RuntimeUI.Button(parent,"이전",_panel2,_white,new Vector2(.18f,.005f),new Vector2(.31f,.055f),Vector2.zero,Vector2.zero,
                () => { _newsPage--; ShowNews(); });
            var next = RuntimeUI.Button(parent,"다음",_panel2,_white,new Vector2(.69f,.005f),new Vector2(.82f,.055f),Vector2.zero,Vector2.zero,
                () => { _newsPage++; ShowNews(); });
            var last = RuntimeUI.Button(parent,"마지막",_panel2,_white,new Vector2(.83f,.005f),new Vector2(.96f,.055f),Vector2.zero,Vector2.zero,
                () => { _newsPage=pageCount-1; ShowNews(); });
            first.interactable=prev.interactable=_newsPage>0; next.interactable=last.interactable=_newsPage+1<pageCount;
            var countLabel = TradeLabel(parent,articles.Count.ToString("N0") + "건  ·  " + (_newsPage+1)+" / "+pageCount,
                20,_muted,.325f,.005f,.675f,.055f);
            countLabel.alignment = TextAnchor.MiddleCenter;
            countLabel.resizeTextForBestFit = true; countLabel.resizeTextMinSize = 14; countLabel.resizeTextMaxSize = 20;
            var content = RuntimeUI.ScrollArea(parent,"NewsRows",new Vector2(.04f,.065f),new Vector2(.96f,.53f),Vector2.zero,Vector2.zero,
                Mathf.Max(400f,visible.Count*98f));
            if (visible.Count == 0)
                TradeLabel(content,"조건에 맞는 기사가 없습니다. 범위를 전체로 변경하거나 검색어·기간·분류를 초기화하세요.",23,_muted,.03f,.79f,.97f,.98f);
            var names = NewsNames(visible.Select(v => v.Article));
            for (int i=0;i<visible.Count;i++)
            {
                var entry=visible[i]; var article=entry.Article;
                var card=RuntimeUI.Button(content,"",article.Read?_panel:_panel2,_white,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(0,-i*98f-92f),new Vector2(0,-i*98f),() => ShowNewsArticle(article));
                var meta=TradeLabel(card.transform,(article.Read?"":"●  ")+(article.OwnRelated?"[우리] ":"")+
                    (article.Internal?"[내부] ":"")+NewsFeedQuery.Labels[(int)entry.Topic]+"  ·  "+article.Date.ToString("yyyy.MM.dd")+"  ·  "+article.Source,
                    17,_muted,.02f,.69f,.98f,.98f);
                meta.raycastTarget=false;
                var title=TradeLabel(card.transform,names.Format(NewsPreview(article.Headline,70),article),23,_white,.02f,.31f,.92f,.70f,true);
                title.resizeTextForBestFit=true;title.resizeTextMinSize=16;title.resizeTextMaxSize=23;title.raycastTarget=false;
                var preview=TradeLabel(card.transform,names.Format(NewsPreview(article.Body,110),article),17,_muted,.02f,.025f,.94f,.32f);
                preview.raycastTarget=false;
                TradeLabel(card.transform,"▶",20,_muted,.95f,.23f,.99f,.67f).raycastTarget=false;
            }
        }

        private void ShowNewsArticle(NewsArticle article)
        {
            article.Read = true;
            if (JoiningCeremony.IsCeremony(article))
            {
                ShowJoiningCeremony(new[] { article }, ReturnToNewsFeed);
                return;
            }
            var dialog = RosterDialog("Article", .14f, .085f);
            var names = NewsNames(new[] { article });
            TradeLabel(dialog.transform, names.Format(article.Headline,article), 32, _white, .04f, .83f, .96f, .97f, true);
            TradeLabel(dialog.transform, (article.Internal ? "내부 보고 · " : "") + article.Source + "  /  " + article.Date.ToString("yyyy.MM.dd") +
                "  /  " + NewsroomData.CategoryLabel(article.Category), 20, _muted, .04f, .76f, .96f, .83f);
            var content = RuntimeUI.ScrollArea(dialog.transform, "ArticleBody", new Vector2(.04f, .19f), new Vector2(.96f, .75f),
                Vector2.zero, Vector2.zero, Mathf.Max(400f, ((article.Body ?? "").Length / 38f + (article.Body ?? "").Count(c => c == '\n') + 2) * 33f));
            RuntimeUI.Label(content, names.Format(article.Body,article), 24, _white, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(.02f, 0), new Vector2(.98f, 1), new Vector2(0, 10), new Vector2(0, -12));
            var decision = _session.Newsroom.Decisions.FirstOrDefault(d => d.Id == article.DecisionId);
            if (decision != null)
                RuntimeUI.Button(dialog.transform, decision.Pending ? "구단 대응" : "대응 결과", _session.ClubColor, _white,
                    new Vector2(.04f, .035f), new Vector2(.29f, .14f), Vector2.zero, Vector2.zero, () => ShowNewsDecision(decision));
            if (decision == null && article.Player != null)
                RuntimeUI.Button(dialog.transform, "선수 정보", _panel2, _white, new Vector2(.04f, .035f), new Vector2(.29f, .14f),
                    Vector2.zero, Vector2.zero, () => ShowPlayerDetail(article.Player, () => ShowNewsArticle(article)));
            if (article.Game != null && article.Game.Played)
                RuntimeUI.Button(dialog.transform, "경기 기록", _panel2, _white, new Vector2(.32f, .035f), new Vector2(.57f, .14f),
                    Vector2.zero, Vector2.zero, () => ShowBoxScore(article.Game, () => ShowNewsArticle(article)));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.74f, .035f), new Vector2(.96f, .14f),
                Vector2.zero, Vector2.zero, ReturnToNewsFeed);
        }

        private void ShowNewsDecisions()
        {
            var newsroom = _session.Newsroom;
            var dialog = RosterDialog("NewsDecisions", .085f, .055f);
            TradeLabel(dialog.transform, "구단 홍보실 / 대응 기록", 34, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "팬 여론 " + NewsroomData.ApprovalLabel(newsroom.PublicApproval) + " · 대응 기한이 지나면 자동 종료됩니다.", 21, _muted, .035f, .83f, .965f, .91f);
            var entries = newsroom.Decisions.OrderByDescending(d => d.Pending).ThenByDescending(d => d.Issued).ThenByDescending(d => d.Id).ToList();
            var names = new NewsNameHighlighter(CareerPayHistory.KnownPlayers(_session).Concat(entries.Select(d=>d.Player)));
            float[] bounds = { 0, .16f, .55f, .71f, .87f, 1f };
            var content = CareerTable(dialog.transform, new[] { "발생일", "이슈", "기한", "상태", "확인" }, bounds, entries.Count, .81f);
            for (int i = 0; i < entries.Count; i++)
            {
                var d = entries[i];
                var row = LeagueRow(content, i, d.Pending, () => ShowNewsDecision(d));
                LeagueColumns(row.transform, new[] { d.Issued.ToString("yyyy.MM.dd"), names.Format(d.Title,new NewsArticle{Player=d.Player}), d.Deadline.ToString("M/d"),
                    d.Pending ? "대응 대기" : d.Selected == -2 ? "기한 경과" : "처리 완료", "상세" }, bounds);
            }
            if (entries.Count == 0) TradeLabel(content, "아직 발생한 대응 이슈가 없습니다.", 23, _muted, .02f, .82f, .98f, .97f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.75f, .035f), new Vector2(.965f, .11f),
                Vector2.zero, Vector2.zero, ReturnToNewsFeed);
        }

        private void ShowNewsDecision(NewsDecision decision, string notice = "")
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            var article = s.Newsroom.Articles.FirstOrDefault(a => a.Id == decision.ArticleId);
            if (article != null) article.Read = true;
            var dialog = RosterDialog("NewsDecision", .10f, .04f);
            var identity = article ?? new NewsArticle { Player = decision.Player };
            var names = NewsNames(new[] { identity });
            TradeLabel(dialog.transform, names.Format(decision.Title,identity), 33, _white, .035f, .91f, .965f, .98f, true);
            TradeLabel(dialog.transform, "홍보실 내부 보고  ·  기한 " + decision.Deadline.ToString("yyyy.MM.dd"), 20, _muted, .035f, .853f, .965f, .91f);
            TradeLabel(dialog.transform, names.Format(decision.Question,identity), 24, _white, .035f, .73f, .965f, .85f);
            if (decision.Pending)
            {
                for (int i = 0; i < decision.Choices.Count; i++)
                {
                    int index = i; var choice = decision.Choices[i];
                    float top = .715f - i * .185f;
                    var card = RuntimeUI.Panel(dialog.transform, "Choice" + i, _panel2, new Vector2(.035f, top - .172f),
                        new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                    TradeLabel(card.transform, choice.Title, 26, _white, .02f, .62f, .78f, .95f, true);
                    TradeLabel(card.transform, choice.Statement, 20, _white, .02f, .29f, .78f, .63f);
                    string problem = s.Newsroom.ResponseProblem(s, decision, i, date);
                    TradeLabel(card.transform, choice.Impact + "  ·  " + (choice.CostEok > 0 ? choice.CostEok.ToString("0.00") + "억 (월말 정산)" : "추가 비용 없음"),
                        19, _muted, .02f, .04f, .78f, .3f);
                    var choose = RuntimeUI.Button(card.transform, problem == null ? "선택" : "선택 불가", _session.ClubColor, _white,
                        new Vector2(.81f, .17f), new Vector2(.98f, .83f), Vector2.zero, Vector2.zero, () =>
                        ShowConfirmModal("구단 대응 확정", choice.Title + "\n" + choice.Statement + "\n" + choice.Impact, "확정", () =>
                        {
                            string error = s.Newsroom.Respond(s, decision, index, date, out string result);
                            if (error != null) ShowNewsDecision(decision, error);
                            else ShowNewsDecision(decision, AutoSaveReport());
                        }));
                    choose.interactable = problem == null;
                }
            }
            else
            {
                TradeLabel(dialog.transform, decision.Selected == -2 ? "대응 기한 경과" : "선택 완료 · " + decision.Choices[decision.Selected].Title,
                    28, _white, .035f, .57f, .965f, .70f, true);
                TradeLabel(dialog.transform, names.Format(decision.Result,identity), 24, _white, .035f, .22f, .965f, .56f);
            }
            if (!string.IsNullOrWhiteSpace(notice)) TradeLabel(dialog.transform, notice.Trim(), 18, _muted, .035f, .115f, .965f, .17f);
            RuntimeUI.Button(dialog.transform, "대응 기록", _panel2, _white, new Vector2(.035f, .035f), new Vector2(.24f, .11f),
                Vector2.zero, Vector2.zero, ShowNewsDecisions);
            RuntimeUI.Button(dialog.transform, "홈으로", _panel2, _white, new Vector2(.75f, .035f), new Vector2(.965f, .11f),
                Vector2.zero, Vector2.zero, ReturnToNewsFeed);
        }
    }
}
