using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _newsFilter, _newsPage, _newsClubId;
        private int _newsTopic;
        private bool _newsUnreadOnly, _newsImportantOnly;
        private static readonly string[] NewsTopics = { "전체", "경기", "선수", "선수 수급", "구단 운영", "의료", "이벤트" };
        private static bool NewsImportant(NewsArticle a)
        {
            if(a.DecisionId>0 || a.Internal || a.Category==NewsCategory.Market || a.Category==NewsCategory.Medical) return true;
            string h=a.Headline??"";
            return new[]{"은퇴","우승","신기록","통산","최초","MVP","수상","계약","포스팅","올스타"}.Any(x=>h.Contains(x));
        }
        private bool MatchesNewsTopic(NewsArticle a) => _newsTopic switch
        {
            1 => a.Game!=null,
            2 => a.Player!=null && a.Game==null && a.Category!=NewsCategory.Market && a.Category!=NewsCategory.Medical,
            3 => a.Category==NewsCategory.Market,
            4 => a.Category==NewsCategory.Club || a.Category==NewsCategory.Finance || a.Category==NewsCategory.Clubhouse,
            5 => a.Category==NewsCategory.Medical,
            6 => a.Category==NewsCategory.Event,
            _ => true
        };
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
            if (_newsFilter == 2)
            {
                var clubs = _session.League.Clubs;
                _newsClubId = Mathf.Clamp(_newsClubId, 0, clubs.Count - 1);
                RuntimeUI.Button(parent, "◀", _panel2, _white, new Vector2(.04f, .805f), new Vector2(.12f, .867f), Vector2.zero, Vector2.zero,
                    () => { _newsClubId = (_newsClubId + clubs.Count - 1) % clubs.Count; _newsPage = 0; ShowNews(); });
                TradeLabel(parent, LeagueName(clubs[_newsClubId]), 24, _white, .14f, .805f, .49f, .867f, true);
                RuntimeUI.Button(parent, "▶", _panel2, _white, new Vector2(.51f, .805f), new Vector2(.59f, .867f), Vector2.zero, Vector2.zero,
                    () => { _newsClubId = (_newsClubId + 1) % clubs.Count; _newsPage = 0; ShowNews(); });
            }
            if (_newsFilter == 0 || _newsFilter == 1)
                RuntimeUI.Button(parent, "입단식 모아보기", _panel2, _white,
                    new Vector2(.04f, .805f), new Vector2(.36f, .867f), Vector2.zero, Vector2.zero, () => ShowJoiningCeremonyArchive());
            RuntimeUI.Button(parent, "구단 대응 " + newsroom.Decisions.Count(d => d.Pending) + "건", newsroom.Pending == null ? _panel2 : _session.ClubColor, _white,
                new Vector2(.65f, .805f), new Vector2(.96f, .867f), Vector2.zero, Vector2.zero, ShowNewsDecisions);
            TradeLabel(parent, "팬 여론 " + NewsroomData.ApprovalLabel(newsroom.PublicApproval) + "  ·  미열람 " + newsroom.UnreadCount + "건",
                20, _muted, .04f, .748f, .96f, .801f);
            var pending = newsroom.Pending;
            if (pending != null)
                RuntimeUI.Button(parent, "대응 필요 · " + pending.Title + " (" + pending.Deadline.ToString("M/d") + "까지)", _session.ClubColor, _white,
                    new Vector2(.04f, .677f), new Vector2(.96f, .744f), Vector2.zero, Vector2.zero, () => ShowNewsDecision(pending));
            for(int i=0;i<NewsTopics.Length;i++)
            {
                int topic=i;float x=.04f+i*.132f;
                RuntimeUI.Button(parent,NewsTopics[i],_newsTopic==i?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.603f),new Vector2(x+.126f,.663f),Vector2.zero,Vector2.zero,
                    ()=>{_newsTopic=topic;_newsPage=0;ShowNews();});
            }
            RuntimeUI.Button(parent,_newsImportantOnly?"중요 뉴스 ✓":"중요 뉴스",_newsImportantOnly?_session.ClubColor:_panel2,_white,
                new Vector2(.04f,.535f),new Vector2(.31f,.595f),Vector2.zero,Vector2.zero,
                ()=>{_newsImportantOnly=!_newsImportantOnly;_newsPage=0;ShowNews();});
            RuntimeUI.Button(parent,_newsUnreadOnly?"미열람 ✓":"미열람",_newsUnreadOnly?_session.ClubColor:_panel2,_white,
                new Vector2(.32f,.535f),new Vector2(.55f,.595f),Vector2.zero,Vector2.zero,
                ()=>{_newsUnreadOnly=!_newsUnreadOnly;_newsPage=0;ShowNews();});
            RuntimeUI.Button(parent,"초기화",_panel2,_white,new Vector2(.77f,.535f),new Vector2(.96f,.595f),Vector2.zero,Vector2.zero,
                ()=>{_newsTopic=0;_newsImportantOnly=false;_newsUnreadOnly=false;_newsPage=0;ShowNews();});
            var articles = newsroom.Articles.Where(a => _newsFilter == 0 ||
                (_newsFilter == 1 && (a.OwnRelated || a.ClubId == 0)) ||
                (_newsFilter == 2 && (!a.Internal || _newsClubId == 0) && (a.ClubId == _newsClubId ||
                    (a.Game != null && a.Game.Involves(_newsClubId)) || NewsroomData.FACompensationInvolves(a, LeagueName(_session.League.Clubs[_newsClubId])))) ||
                (_newsFilter == 3 && a.Category == NewsCategory.League && !a.Internal)).Where(a=>MatchesNewsTopic(a) && (!_newsUnreadOnly || !a.Read) && (!_newsImportantOnly || NewsImportant(a))).OrderByDescending(a => a.Date).ThenByDescending(a => a.Id).ToList();
            TradeLabel(parent,articles.Count+"건",18,_muted,.56f,.535f,.76f,.595f);
            int pageCount = Math.Max(1, (articles.Count + 34) / 35);
            _newsPage = Mathf.Clamp(_newsPage, 0, pageCount - 1);
            articles = articles.Skip(_newsPage * 35).Take(35).ToList();
            var prev = RuntimeUI.Button(parent, "이전", _panel2, _white, new Vector2(.04f, .005f), new Vector2(.20f, .055f), Vector2.zero, Vector2.zero, () => { _newsPage--; ShowNews(); });
            var next = RuntimeUI.Button(parent, "다음", _panel2, _white, new Vector2(.80f, .005f), new Vector2(.96f, .055f), Vector2.zero, Vector2.zero, () => { _newsPage++; ShowNews(); });
            prev.interactable = _newsPage > 0; next.interactable = _newsPage + 1 < pageCount;
            TradeLabel(parent, (_newsPage + 1) + " / " + pageCount, 18, _muted, .43f, .005f, .65f, .055f);
            var content = RuntimeUI.ScrollArea(parent, "NewsRows", new Vector2(.04f, .065f), new Vector2(.96f, .525f),
                Vector2.zero, Vector2.zero, Mathf.Max(400f, articles.Count * 126f));
            if (articles.Count == 0) TradeLabel(content, "해당 분류의 뉴스가 없습니다.", 23, _muted, .03f, .83f, .97f, .98f);
            for (int i = 0; i < articles.Count; i++)
            {
                var article = articles[i];
                var card = RuntimeUI.Panel(content, "Article" + article.Id, article.Read ? _panel : _panel2,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -i * 126f - 118f), new Vector2(0, -i * 126f));
                TradeLabel(card.transform, (article.Read ? "" : "●  ") + (article.Internal ? "[내부] " : "") + NewsroomData.CategoryLabel(article.Category) +
                    "  ·  " + article.Source + "  ·  " + article.Date.ToString("yyyy.MM.dd"), 17, _muted, .025f, .71f, .98f, .98f);
                TradeLabel(card.transform, NewsPreview(article.Headline, 44), 23, _white, .025f, .40f, .80f, .72f, true);
                TradeLabel(card.transform, NewsPreview(article.Body, 85), 17, _muted, .025f, .05f, .80f, .40f);
                RuntimeUI.Button(card.transform, "읽기", _session.ClubColor, _white, new Vector2(.81f, .17f), new Vector2(.975f, .65f),
                    Vector2.zero, Vector2.zero, () => ShowNewsArticle(article));
            }
        }

        private void ShowNewsArticle(NewsArticle article)
        {
            article.Read = true;
            if (JoiningCeremony.IsCeremony(article))
            {
                ShowJoiningCeremony(new[] { article }, ShowNews);
                return;
            }
            var dialog = RosterDialog("Article", .14f, .085f);
            TradeLabel(dialog.transform, article.Headline, 32, _white, .04f, .83f, .96f, .97f, true);
            TradeLabel(dialog.transform, (article.Internal ? "내부 보고 · " : "") + article.Source + "  /  " + article.Date.ToString("yyyy.MM.dd") +
                "  /  " + NewsroomData.CategoryLabel(article.Category), 20, _muted, .04f, .76f, .96f, .83f);
            var content = RuntimeUI.ScrollArea(dialog.transform, "ArticleBody", new Vector2(.04f, .19f), new Vector2(.96f, .75f),
                Vector2.zero, Vector2.zero, Mathf.Max(400f, ((article.Body ?? "").Length / 38f + (article.Body ?? "").Count(c => c == '\n') + 2) * 33f));
            RuntimeUI.Label(content, article.Body ?? "", 24, _white, TextAnchor.UpperLeft, FontStyle.Normal,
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
                Vector2.zero, Vector2.zero, ShowNews);
        }

        private void ShowNewsDecisions()
        {
            var newsroom = _session.Newsroom;
            var dialog = RosterDialog("NewsDecisions", .085f, .055f);
            TradeLabel(dialog.transform, "구단 홍보실 / 대응 기록", 34, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "팬 여론 " + NewsroomData.ApprovalLabel(newsroom.PublicApproval) + " · 대응 기한이 지나면 자동 종료됩니다.", 21, _muted, .035f, .83f, .965f, .91f);
            var entries = newsroom.Decisions.OrderByDescending(d => d.Pending).ThenByDescending(d => d.Issued).ThenByDescending(d => d.Id).ToList();
            float[] bounds = { 0, .16f, .55f, .71f, .87f, 1f };
            var content = CareerTable(dialog.transform, new[] { "발생일", "이슈", "기한", "상태", "확인" }, bounds, entries.Count, .81f);
            for (int i = 0; i < entries.Count; i++)
            {
                var d = entries[i];
                var row = LeagueRow(content, i, d.Pending, () => ShowNewsDecision(d));
                LeagueColumns(row.transform, new[] { d.Issued.ToString("yyyy.MM.dd"), d.Title, d.Deadline.ToString("M/d"),
                    d.Pending ? "대응 대기" : d.Selected == -2 ? "기한 경과" : "처리 완료", "상세" }, bounds);
            }
            if (entries.Count == 0) TradeLabel(content, "아직 발생한 대응 이슈가 없습니다.", 23, _muted, .02f, .82f, .98f, .97f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.75f, .035f), new Vector2(.965f, .11f),
                Vector2.zero, Vector2.zero, ShowNews);
        }

        private void ShowNewsDecision(NewsDecision decision, string notice = "")
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            var article = s.Newsroom.Articles.FirstOrDefault(a => a.Id == decision.ArticleId);
            if (article != null) article.Read = true;
            var dialog = RosterDialog("NewsDecision", .10f, .04f);
            TradeLabel(dialog.transform, decision.Title, 33, _white, .035f, .91f, .965f, .98f, true);
            TradeLabel(dialog.transform, "홍보실 내부 보고  ·  기한 " + decision.Deadline.ToString("yyyy.MM.dd"), 20, _muted, .035f, .853f, .965f, .91f);
            TradeLabel(dialog.transform, decision.Question, 24, _white, .035f, .73f, .965f, .85f);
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
                TradeLabel(dialog.transform, decision.Result, 24, _white, .035f, .22f, .965f, .56f);
            }
            if (!string.IsNullOrWhiteSpace(notice)) TradeLabel(dialog.transform, notice.Trim(), 18, _muted, .035f, .115f, .965f, .17f);
            RuntimeUI.Button(dialog.transform, "대응 기록", _panel2, _white, new Vector2(.035f, .035f), new Vector2(.24f, .11f),
                Vector2.zero, Vector2.zero, ShowNewsDecisions);
            RuntimeUI.Button(dialog.transform, "홈으로", _panel2, _white, new Vector2(.75f, .035f), new Vector2(.965f, .11f),
                Vector2.zero, Vector2.zero, ShowNews);
        }
    }
}
