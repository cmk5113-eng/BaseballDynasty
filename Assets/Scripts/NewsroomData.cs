using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BaseballDynasty
{
    public enum NewsCategory { Club, League, Market, Finance, Medical, Clubhouse, Event }
    public enum NewsDecisionKind { Results, Injury, PlayerConcern, Fans, Community, Finance, Celebration, PlayerConduct }

    public sealed class NewsArticle
    {
        public int Id, ClubId = -1, DecisionId;
        public DateTime Date;
        public NewsCategory Category;
        public string Source, Headline, Body;
        public bool Read, Internal, OwnRelated;
        public BallGame Game;
        public PlayerData Player;
        public UniformSnapshot JoiningUniform;
        public AppearanceSnapshot JoiningAppearance;
    }

    public sealed class NewsChoice
    {
        public string Title, Statement, Impact;
        public float CostEok, Approval, Popularity, Loyalty, Fans, Morale, Trust, Relief;
    }

    public sealed class NewsDecision
    {
        public int Id, ArticleId;
        public NewsDecisionKind Kind;
        public DateTime Issued, Deadline, Resolved;
        public string Title, Question, Result;
        public PlayerData Player;
        public readonly List<NewsChoice> Choices = new();
        public int Selected = -1; // -1 pending, -2 expired
        public bool Pending => Selected == -1;
    }

    public sealed partial class NewsroomData
    {
        public readonly List<NewsArticle> Articles = new();
        public readonly List<NewsDecision> Decisions = new();
        private readonly Dictionary<string, int> _offsets = new();
        private readonly Dictionary<int, int> _draftStates = new();
        private readonly HashSet<string> _keys = new();
        private int _articleId, _decisionId;
        private bool _bootstrapped;
        public float PublicApproval = 60f;
        public DateTime LastTurn, LastDecisionIssued;

        // Runtime-only indexes: SessionGraph serializes instance fields, so keep
        // these outside the save graph. A restored newsroom rebuilds them lazily.
        private static readonly ConditionalWeakTable<NewsroomData, NewsRuntimeIndex> RuntimeIndexes = new();
        private NewsRuntimeIndex Runtime => RuntimeIndexes.GetValue(this, _ => new NewsRuntimeIndex());

        private sealed class NewsRuntimeIndex
        {
            public readonly PendingRows<InjuryEpisode> OwnReturns = new();
            public readonly PendingRows<InjuryEpisode> Comebacks = new();
            public readonly PendingRows<DraftPick> Drafts = new();
            public DateTime ComebackFrom;
            public int ArticleCursor;
            public NewsArticle LastIndexedArticle;
            public readonly SortedDictionary<DateTime, List<NewsArticle>> MatchNews = new();
            public readonly NewsCareerIndex Careers = new();
        }

        // A history is append-only during gameplay. Keep only rows whose state
        // can still produce an article. Rebuild on list replacement/truncation.
        private sealed class PendingRows<T> where T : class
        {
            private IReadOnlyList<T> _source;
            private int _cursor;
            private T _last;
            public readonly List<int> Indices = new();
            public void Reset()
            {
                _source = null; _cursor = 0; _last = null; Indices.Clear();
            }
            public void Append(IReadOnlyList<T> rows, Func<int, bool> include)
            {
                if (!ReferenceEquals(rows, _source) || rows.Count < _cursor ||
                    (_cursor > 0 && !ReferenceEquals(rows[_cursor - 1], _last)))
                {
                    Reset(); _source = rows;
                }
                for (int i = _cursor; i < rows.Count; i++)
                    if (include(i)) Indices.Add(i);
                _cursor = rows.Count;
                _last = _cursor == 0 ? null : rows[_cursor - 1];
            }
        }

        public NewsDecision Pending => Decisions.LastOrDefault(d => d.Pending);
        private const string MatchHonorHeadlinePrefix = "수훈선수 인터뷰 · ";
        // Hide other clubs' pre-update game interviews until their normal retention period expires.
        public IEnumerable<NewsArticle> FeedArticles => Articles.Where(a =>
            (a.ClubId == 0 || !(a.Headline ?? "").StartsWith(MatchHonorHeadlinePrefix, StringComparison.Ordinal)) &&
            !IsRoutineRenewal(a.Headline) && !IsIndividualContractSettlement(a.Headline) &&
            (!(a.Headline ?? "").StartsWith("은퇴 특집 · ", StringComparison.Ordinal) || a.Player?.OverTenWar == true));
        private static bool IsRoutineRenewal(string headline) =>
            (headline ?? "").EndsWith(" 연봉 재계약", StringComparison.Ordinal);
        private static bool IsIndividualContractSettlement(string headline) =>
            (headline ?? "").EndsWith(" 계약 성과 정산", StringComparison.Ordinal);
        private static bool IsSettlementDigest(string headline) =>
            (headline ?? "").EndsWith(" 선수단 성과급 일괄 정산", StringComparison.Ordinal);

        private void PublishLegacySettlement(GameSession s, DateTime date, IEnumerable<FARecord> records, bool oldRead)
        {
            var rows = records.ToList();
            if (rows.Count == 0 || !_keys.Add("contract-settlement:" + date.ToString("yyyyMMdd"))) return;
            int paid = 0, known = 0; float total = 0f;
            foreach (var row in rows)
            {
                string detail = row.Detail ?? ""; int i = detail.LastIndexOf(" / 지급 ", StringComparison.Ordinal);
                if (i < 0) continue;
                string amount = detail.Substring(i + " / 지급 ".Length);
                int end = amount.IndexOf("억", StringComparison.Ordinal);
                if (end < 0 || !float.TryParse(amount.Substring(0, end), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float value) || value < 0f || float.IsNaN(value) || float.IsInfinity(value)) continue;
                known++; total += value; if (value > 0f) paid++;
            }
            var article = Publish(date, NewsCategory.Finance, date.Year + "년 선수단 성과급 일괄 정산",
                s.ClubName + " · 정산 대상 " + rows.Count + "명 / 지급 선수 " + paid +
                "명 / 총 지급액(기존 기록 합계) " + total.ToString("0.00") + "억" +
                (known < rows.Count ? "\n" + (rows.Count - known) + "건의 이전 지급액은 확인할 수 없습니다." : ""), 0, true, true);
            article.Read = oldRead;
        }

        public void CompactLegacyContractNews(GameSession s)
        {
            var old = Articles.Where(a => IsIndividualContractSettlement(a.Headline)).ToLookup(a => a.Date.Date);
            foreach (var group in s.FreeAgents.History.Where(r => IsIndividualContractSettlement(r.Headline)).GroupBy(r => r.Date.Date))
            {
                var previous = old[group.Key].ToList();
                PublishLegacySettlement(s, group.Key, group, previous.Count > 0 && previous.All(a => a.Read));
            }
        }

        public int UnreadCount => FeedArticles.Count(a => !a.Read);
        public int MarkAllRead()
        {
            int changed = 0;
            foreach (var article in FeedArticles)
            {
                if (article.Read) continue;
                article.Read = true;
                changed++;
            }
            return changed;
        }
        // Remove only news entries, not the linked games, player records or deduplication keys.
        // Use the game calendar, not device time; the anniversary itself is the cutoff.
        public int PruneExpiredMatchNews(DateTime date)
        {
            if (date.Year <= 1) return 0;
            DateTime cutoff = date.Date.AddYears(-1);
            // Explicit/manual callers may have edited the public article list.
            // Preserve the exact full inspection and invalidate the automatic index.
            int removed = Articles.RemoveAll(a => a.Date <= cutoff && NewsFeedQuery.IsShortLivedMatchNews(a));
            if (RuntimeIndexes.TryGetValue(this, out var index))
            {
                index.ArticleCursor = 0; index.LastIndexedArticle = null; index.MatchNews.Clear();
            }
            return removed;
        }

        private void PruneMatchNewsIncremental(DateTime date)
        {
            if (date.Year <= 1) return;
            var index = Runtime;
            // Classify appended articles only, after publishers finish setting
            // Source/DecisionId. The index is independent of read/filter state.
            if (Articles.Count < index.ArticleCursor ||
                (index.ArticleCursor > 0 && Articles[index.ArticleCursor - 1] != index.LastIndexedArticle))
            {
                index.ArticleCursor = 0; index.MatchNews.Clear();
            }
            for (int i = index.ArticleCursor; i < Articles.Count; i++)
            {
                var article = Articles[i];
                if (!NewsFeedQuery.IsShortLivedMatchNews(article)) continue;
                if (!index.MatchNews.TryGetValue(article.Date, out var bucket))
                    index.MatchNews.Add(article.Date, bucket = new List<NewsArticle>());
                bucket.Add(article);
            }
            DateTime cutoff = date.Date.AddYears(-1);
            HashSet<NewsArticle> expired = null;
            while (index.MatchNews.Count > 0)
            {
                var first = index.MatchNews.First();
                if (first.Key > cutoff) break;
                foreach (var article in first.Value)
                    if (article.Date <= cutoff && NewsFeedQuery.IsShortLivedMatchNews(article))
                        (expired ??= new HashSet<NewsArticle>()).Add(article);
                index.MatchNews.Remove(first.Key);
            }
            if (expired != null) Articles.RemoveAll(expired.Contains);
            index.ArticleCursor = Articles.Count;
            index.LastIndexedArticle = Articles.Count == 0 ? null : Articles[Articles.Count - 1];
        }

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        public static string ApprovalLabel(float value) => value >= 78 ? "매우 호의적" : value >= 64 ? "호의적" : value >= 46 ? "중립" : value >= 32 ? "비판적" : "여론 악화";
        public static string CategoryLabel(NewsCategory category) => category switch
        {
            NewsCategory.League => "리그", NewsCategory.Market => "이적시장", NewsCategory.Finance => "재무",
            NewsCategory.Medical => "메디컬", NewsCategory.Clubhouse => "선수단", NewsCategory.Event => "이벤트", _ => "구단"
        };
        private static string Club(GameSession s, int id) => id >= 0 && id < s.League.Clubs.Count ? s.League.Clubs[id].Name(s.ClubName) : "리그";
        private static bool MentionsOwn(GameSession s, string value) => !string.IsNullOrWhiteSpace(s.ClubName) && (value ?? "").Contains(s.ClubName);

        public NewsArticle Publish(DateTime date, NewsCategory category, string headline, string body, int clubId = -1, bool own = false,
            bool internalReport = false, BallGame game = null, PlayerData player = null)
        {
            string source = internalReport ? "구단 내부 보고" : category == NewsCategory.League ? "다이아몬드 스포츠" :
                category == NewsCategory.Market ? "베이스볼 거래 통신" : category == NewsCategory.Event ? "구단 홍보실" : "베이스볼 투데이";
            var article = new NewsArticle { Id = ++_articleId, Date = date.Date, Category = category, ClubId = clubId,
                OwnRelated = own || clubId == 0, Internal = internalReport, Source = source, Headline = headline,
                Body = body ?? "", Game = game, Player = player };
            Articles.Add(article); return article;
        }

        // One dedicated news item for each settled compensation, keyed to its immutable FA history row.
        // Store only existing NewsArticle fields and reuse the saved key/offset collections.
        private const string FAPlayerCompensationPrefix = "FA 보상선수 · ";
        private const string FACashCompensationPrefix = "FA 현금 보상 · ";

        public static bool FACompensationInvolves(NewsArticle article, string clubName)
        {
            if (article == null || article.Category != NewsCategory.Market || string.IsNullOrEmpty(clubName) ||
                !((article.Headline ?? "").StartsWith(FAPlayerCompensationPrefix, StringComparison.Ordinal) ||
                  (article.Headline ?? "").StartsWith(FACashCompensationPrefix, StringComparison.Ordinal))) return false;
            return (article.Body ?? "").Split('\n').Any(line =>
                line == "보상 지급 구단: " + clubName || line == "보상 수령 구단: " + clubName);
        }

        public void RecordFACompensation(GameSession s, int historyIndex, DateTime date, string faName,
            string recipient, string payer, string cash, string selectedName, PlayerData selected = null, string grade = null)
        {
            if (s == null || string.IsNullOrWhiteSpace(faName) || string.IsNullOrWhiteSpace(recipient) ||
                string.IsNullOrWhiteSpace(payer) || string.IsNullOrWhiteSpace(cash) ||
                !_keys.Add("fa-compensation:" + historyIndex)) return;
            bool playerCompensation = !string.IsNullOrWhiteSpace(selectedName);
            int receivingId = s.League.Clubs.FindIndex(c => c.Name(s.ClubName) == recipient);
            bool own = receivingId == 0 || payer == s.ClubName;
            string headline = playerCompensation
                ? FAPlayerCompensationPrefix + selectedName + ", " + recipient + " 이적"
                : FACashCompensationPrefix + faName + " · " + recipient;
            string body = "FA 계약 선수: " + faName + (string.IsNullOrWhiteSpace(grade) ? "" : " (" + grade + "등급)") +
                "\nFA 이적: " + recipient + " → " + payer +
                "\n보상 지급 구단: " + payer + "\n보상 수령 구단: " + recipient +
                "\n보상금: " + cash + "억 원";
            if (playerCompensation)
            {
                body += "\n보상선수: " + selectedName + (selected == null ? "" : " · " + selected.PrimaryPosition + " · " + selected.Age + "세") +
                    "\n보상선수 이적: " + payer + " → " + recipient + "\n기존 계약 승계";
            }
            else body += "\n보상선수: 없음 (현금 보상만 확정)";
            Publish(date, NewsCategory.Market, headline, body, receivingId, own, player: selected);
        }

        // Pre-update saves retain textual FA history. Parse only the exact settled formats
        // produced by FAMarket; never infer a compensation player from a roster or a pending offer.
        private static bool TryReadFACompensation(FARecord record, string ownName,
            out (string Fa, string Recipient, string Payer, string Cash, string Selected) value)
        {
            value = default;
            if (record == null || string.IsNullOrEmpty(record.Headline) || string.IsNullOrEmpty(record.Detail)) return false;
            const string resolution = " FA 보상 확정";
            const string moneyMarker = " · 보상금 ";
            bool manual = record.Headline.EndsWith(resolution, StringComparison.Ordinal);
            int separator = record.Detail.IndexOf(" · ", StringComparison.Ordinal);
            if (separator < 0) return false;
            string[] clubs = record.Detail.Substring(0, separator).Split(new[] { " → " }, StringSplitOptions.None);
            if (clubs.Length != 2 || clubs.Any(string.IsNullOrWhiteSpace)) return false;
            string faName, payer, recipient, payment;
            if (manual)
            {
                if (clubs[1] != "우리 구단" && clubs[1] != ownName) return false;
                faName = record.Headline.Substring(0, record.Headline.Length - resolution.Length);
                payer = clubs[0]; recipient = ownName;
                payment = record.Detail.Substring(separator + " · ".Length);
            }
            else
            {
                int headlineSeparator = record.Headline.IndexOf(" / ", StringComparison.Ordinal);
                if (headlineSeparator <= 0 || !record.Headline.EndsWith(" 이적", StringComparison.Ordinal)) return false;
                int marker = record.Detail.LastIndexOf(moneyMarker, StringComparison.Ordinal);
                if (marker < 0) return false;
                faName = record.Headline.Substring(0, headlineSeparator);
                recipient = clubs[0]; payer = clubs[1];
                payment = record.Detail.Substring(marker + moneyMarker.Length);
            }
            int unit = payment.IndexOf("억", StringComparison.Ordinal);
            if (unit <= 0 || string.IsNullOrWhiteSpace(faName) || recipient == payer) return false;
            string cash = payment.Substring(0, unit);
            if (!cash.Any(char.IsDigit) || cash.Any(c => !char.IsDigit(c) && c != '.' && c != ',')) return false;
            string tail = payment.Substring(unit + 1);
            string selected = null;
            if (tail.StartsWith(" + ", StringComparison.Ordinal))
            {
                selected = tail.Substring(3);
                if (string.IsNullOrWhiteSpace(selected)) return false;
            }
            else if (manual ? tail != " (현금)" : tail.Length != 0) return false;
            value = (faName, recipient, payer, cash, selected);
            return true;
        }

        private void SynchronizeFACompensations(GameSession s)
        {
            var history = s.FreeAgents.History;
            int start = _offsets.TryGetValue("fa-compensation", out int count) ? Math.Min(count, history.Count) : 0;
            for (int i = start; i < history.Count; i++)
            {
                if (_keys.Contains("fa-compensation:" + i) || !TryReadFACompensation(history[i], s.ClubName, out var entry)) continue;
                RecordFACompensation(s, i, history[i].Date, entry.Fa, entry.Recipient, entry.Payer, entry.Cash, entry.Selected);
            }
            _offsets["fa-compensation"] = history.Count;
        }

        private IEnumerable<T> NewRows<T>(string source, IReadOnlyList<T> rows)
        {
            int start = _offsets.TryGetValue(source, out int count) ? Math.Min(count, rows.Count) : 0;
            _offsets[source] = rows.Count;
            for (int i = start; i < rows.Count; i++) yield return rows[i];
        }

        // Legacy saves start reporting now; their past actions are retained in the existing league/finance menus.
        public void InitializeLegacy(GameSession s, DateTime date)
        {
            _offsets["trade"] = s.Trades.History.Count; _offsets["fa"] = s.FreeAgents.History.Count;
            _offsets["rival"] = s.Rivals.Moves.Count; _offsets["finance"] = s.Finance.Reports.Count;
            _offsets["injury"] = s.Injuries.History.Count; _offsets["clubhouse"] = s.Clubhouse.History.Count;
            _offsets["retire"] = s.Career.Retirements.Count; _offsets["hall"] = s.Career.HallOfFame.Count;
            _offsets["jersey"] = s.Career.JerseyHonors.Count; _offsets["roster"] = s.RosterManagement.History.Count;
            foreach (var p in s.Draft.History) _draftStates[p.ClassYear * 1000 + p.Overall] = (int)p.Status;
            if (s.Draft.Complete) _keys.Add("draft:" + s.Draft.ClassYear);
            for (int i = 0; i < s.Injuries.History.Count; i++)
                if (s.Injuries.History[i].ActualReturn.HasValue && s.Injuries.History[i].ActualReturn.Value <= date) _keys.Add("return:" + i);
            LastTurn = date.Date; _bootstrapped = true;
            PublicApproval = Clamp(s.Business.Own.Loyalty, 0f, 100f);
            Publish(date, NewsCategory.Club, "뉴스 피드 개편", s.ClubName + "의 현재 기록을 이어받았습니다. 이전 경기와 이적 내역은 기존 기록 화면에서 확인할 수 있습니다.", 0, true, true);
        }

        // Called before saving and on the home screen. It consumes each source history only once.
        public void Synchronize(GameSession s, DateTime date)
        {
            if (!_bootstrapped)
            {
                _bootstrapped = true;
                Publish(date, NewsCategory.Club, s.ClubName + ", 새 시즌 출범", s.OwnerName + " 구단주 체제로 " + s.HomeCity +
                    "에서 새 시즌 준비를 시작했습니다. 구단과 리그의 실제 진행 상황이 이 피드에 누적됩니다.", 0);
                Publish(date, NewsCategory.League, date.Year + " 시즌 일정 확정", "10개 구단의 정규시즌 일정이 편성되었습니다. 구단별 144경기 및 퓨처스리그 일정을 확인할 수 있습니다.");
            }
            SynchronizePromotion(s, date);
            foreach (var t in NewRows("trade", s.Trades.History))
                Publish(t.Date, NewsCategory.Market, s.ClubName + "–" + t.ClubName + " 트레이드",
                    "영입: " + t.Received + " / 이적: " + t.Sent + " / 연봉 변동 " + t.PayrollChangeEok.ToString("+0.0;-0.0;0.0") + "억", 0);
            var faRows = NewRows("fa", s.FreeAgents.History).ToList();
            foreach (var group in faRows.Where(a => IsIndividualContractSettlement(a.Headline)).GroupBy(a => a.Date.Date))
                PublishLegacySettlement(s, group.Key, group, false);
            foreach (var a in faRows.Where(a => !IsIndividualContractSettlement(a.Headline)))
            {
                // The detailed compensation article replaces the generic resolution article;
                // a separate FA signing article is still retained.
                if ((a.Headline ?? "").EndsWith(" FA 보상 확정", StringComparison.Ordinal) &&
                    TryReadFACompensation(a, s.ClubName, out _)) continue;
                if (IsSettlementDigest(a.Headline))
                    Publish(a.Date, NewsCategory.Finance, a.Headline, a.Detail, 0, true, true);
                else Publish(a.Date, NewsCategory.Market, a.Headline, a.Detail, -1, MentionsOwn(s, a.Headline + a.Detail), player: a.Player);
            }
            SynchronizeFACompensations(s);
            foreach (var group in NewRows("rival", s.Rivals.Moves).Where(m => m.Kind != "FA 계약").GroupBy(m => new { m.Date, m.ClubId }))
            {
                var entries = group.ToList();
                Publish(group.Key.Date, NewsCategory.Market, Club(s, group.Key.ClubId) + " 운영 동향 " + entries.Count + "건",
                    string.Join("\n", entries.Take(8).Select(x => x.Kind + ": " + x.Detail)) + (entries.Count > 8 ? "\n그 외 " + (entries.Count - 8) + "건" : ""),
                    group.Key.ClubId);
            }
            foreach (var r in NewRows("finance", s.Finance.Reports))
            {
                Publish(new DateTime(r.Year, r.Month, 1).AddMonths(1), NewsCategory.Finance, r.MonthLabel + " 월간 결산",
                    "수익 " + r.TotalRevenueEok.ToString("0.0") + "억 / 비용 " + r.TotalExpenseEok.ToString("0.0") +
                    "억 / 손익 " + r.NetIncomeEok.ToString("+0.0;-0.0;0.0") + "억 / 정산 후 현금 " + r.CashAfterEok.ToString("0.0") +
                    "억" + (r.HomeGames > 0 ? "\n홈 관중 " + r.Attendance.ToString("N0") + "명 / 평균 " + r.AverageAttendance.ToString("N0") + "명" : ""), 0, true, true);
            }
            foreach (var e in NewRows("injury", s.Injuries.History).Where(x => x.ClubIdAtInjury == 0 || x.Severity == InjurySeverity.Major))
                Publish(e.Start, NewsCategory.Medical, Club(s, e.ClubIdAtInjury) + " " + e.Player.Name + " 부상",
                    e.Diagnosis + " · " + InjuryData.SeverityLabel(e.Severity) + " / 당시 예상 복귀 " + e.ExpectedReturn.ToString("M/d") +
                    " (상태에 따라 변동 가능)", e.ClubIdAtInjury, player: e.Player);
            var injuries = s.Injuries.History;
            var returns = Runtime.OwnReturns;
            returns.Append(injuries, i => injuries[i].ClubIdAtInjury == 0 && !_keys.Contains("return:" + i));
            returns.Indices.RemoveAll(i =>
            {
                var e = injuries[i]; var back = e.ActualReturn;
                if (!back.HasValue || back.Value > date) return false;
                if (_keys.Add("return:" + i))
                    Publish(back.Value, NewsCategory.Medical, e.Player.Name + " 복귀 가능",
                        "치료·등록 제한이 종료됐습니다. 실제 1군 등록과 출전은 감독이 검토합니다.", 0, player: e.Player);
                return true;
            });
            foreach (var e in NewRows("clubhouse", s.Clubhouse.History).Where(e => e.ClubId == 0 || SkillLearningEvents.IsLearning(e.Kind)))
            {
                if (SkillLearningEvents.IsLearning(e.Kind))
                    Publish(e.Date, NewsCategory.Event, (e.Player?.Name ?? "선수") + " · " + e.Kind, e.Detail, e.ClubId, e.ClubId == 0, player: e.Player);
                else Publish(e.Date, NewsCategory.Clubhouse, e.Kind, e.Detail, 0, true, true, player: e.Player);
            }
            foreach (var group in NewRows("retire", s.Career.Retirements).GroupBy(r => r.Date))
            {
                var list = group.ToList();
                var own = list.Where(r => r.LastClubId == 0 || CareerData.Totals(s.League, r.Player, 0).Played).ToList();
                foreach (var r in list.Where(r => r.Player?.OverTenWar == true))
                    PublishRetirementFeature(s,r);
                Publish(group.Key, NewsCategory.League, list.Count + "명 현역 은퇴",
                    string.Join(", ", list.Take(9).Select(r => r.Player.Name + "(" + Club(s, r.LastClubId) + ")")) +
                    (list.Count > 9 ? " 외 " + (list.Count - 9) + "명" : "") + (own.Count > 0 ? "\n우리 구단 출신 " + string.Join(", ", own.Take(6).Select(r => r.Player.Name)) : ""), -1, own.Count > 0);
            }
            foreach (var h in NewRows("hall", s.Career.HallOfFame))
            {
                Publish(h.Date, NewsCategory.League, h.Player.Name + (h.WhileActive ? " 현역 명예의 전당 헌액" : " 명예의 전당 헌액"), h.Achievement, -1,
                    CareerData.Totals(s.League, h.Player, 0).Played, player: h.Player);
                TitleArticle(s,h.Player,PlayerTitles.Evaluate(s,h.Player,date),date);
            }
            foreach (var j in NewRows("jersey", s.Career.JerseyHonors))
            {
                Publish(j.Date, NewsCategory.Club, Club(s, j.ClubId) + " #" + j.Number + " 영구결번", j.Player.Name + "의 등번호를 영구결번으로 지정했습니다.", j.ClubId, player: j.Player);
                TitleArticle(s,j.Player,PlayerTitles.Evaluate(s,j.Player,date),date);
            }
            foreach (var r in NewRows("roster", s.RosterManagement.History).Where(x => (x.Title ?? "").EndsWith(" 방출", StringComparison.Ordinal)))
                Publish(r.Date, NewsCategory.Market, r.Title, r.Detail, 0, true, true);
            var ownPicks = new List<DraftPick>();
            var history = s.Draft.History;
            var drafts = Runtime.Drafts;
            drafts.Append(history, i => true);
            drafts.Indices.RemoveAll(i =>
            {
                var p = history[i];
                int key = p.ClassYear * 1000 + p.Overall; int status = (int)p.Status;
                bool terminal = p.Status != DraftPickStatus.Pending;
                bool changed = !_draftStates.TryGetValue(key, out int prior) || prior != status;
                if (!changed) return terminal;
                _draftStates[key] = status;
                if (p.IsOwn && p.Prospect != null) ownPicks.Add(p);
                else if (p.Overall == 1 && p.Prospect != null && _keys.Add("first:" + p.ClassYear))
                    Publish(date, NewsCategory.Market, p.ClassYear + " 신인 전체 1순위", s.Draft.ClubName(p.Club, s.ClubName) + " 지명: " +
                        p.Prospect.Player.Name + " · " + p.Prospect.Player.PrimaryPosition, -1, p.IsOwn, player: p.Prospect.Player);
                return terminal;
            });
            if (ownPicks.Count > 0)
                Publish(date, NewsCategory.Market, "우리 구단 신인 지명·계약 동향 " + ownPicks.Count + "건",
                    string.Join("\n", ownPicks.Take(11).Select(p => p.Round + "R " + p.Prospect.Player.Name + " · " + p.StatusLabel)), 0);
            if (s.Draft.Complete && _keys.Add("draft:" + s.Draft.ClassYear))
                Publish(date, NewsCategory.Market, s.Draft.ClassYear + " 신인 드래프트 종료", "전체 " + s.Draft.PicksMade + "개 순번 지명 처리 완료. 우리 구단 계약 상태는 신인 시장에서 확인할 수 있습니다.", -1, true);
            PruneMatchNewsIncremental(date);
        }

        private static IEnumerable<BallGame> Games(GameSession s, DateTime from, DateTime to)
            => s.League.Seasons.Where(x => x.Year >= from.Year && x.Year <= to.Year)
                .SelectMany(x => x.Schedule.Concat(x.Postseason == null ? Enumerable.Empty<BallGame>() : x.Postseason.Tiebreakers).Concat(x.Postseason?.Series.SelectMany(series => series.Games) ?? Enumerable.Empty<BallGame>()))
                .Where(g => g.Played && g.Date >= from && g.Date < to);

        private void PublishPlayerHonors(GameSession s, DateTime from, DateTime date, List<BallGame> games)
        {
            // Only publish ordinary game honors when our own player earns the actual award.
            // Opponent awards remain available from the box score and affect statistics as before.
            foreach (var game in games.Where(g => g.Involves(0) && !g.IsFutures).Distinct().OrderBy(g => g.Date))
            {
                var honor = PlayerHonors.Match(game);
                if (honor == null || honor.ClubId != 0 || !_keys.Add("matchhonor:" + game.Date.Ticks + ":" + game.Home.Id + ":" + game.Away.Id + ":" + game.PostseasonStage)) continue;
                Publish(game.Date, NewsCategory.League, MatchHonorHeadlinePrefix + honor.Player.Name,
                    Club(s, game.Away.Id) + " " + game.AwayRuns + ":" + game.HomeRuns + " " + Club(s, game.Home.Id) +
                    "\n수훈선수: " + honor.Player.Name + " (" + Club(s, honor.ClubId) + ") / " + honor.Record + "\n\n" + honor.Interview,
                    honor.ClubId, true, game: game, player: honor.Player);
            }
            foreach (var season in s.League.Seasons.Where(x => x.Year >= from.Year && x.Year <= date.Year))
            {
                for (int month = 3; month <= 9; month++)
                {
                    var published = PlayerHonors.MonthlyDate(season.Year, month);
                    if (published <= from.Date || published > date.Date || _keys.Contains("monthlyhonor:" + season.Year + ":" + month)) continue;
                    var honor = PlayerHonors.Monthly(season, month, date);
                    if (honor == null || !_keys.Add("monthlyhonor:" + season.Year + ":" + month)) continue;
                    Publish(published, NewsCategory.League, month + "월 MVP · " + honor.Player.Name,
                        Club(s, honor.ClubId) + " " + honor.Player.Name + " 선수가 " + month + "월 MVP에 선정됐습니다.\n" + honor.Record + "\n\n" + honor.Interview,
                        honor.ClubId, player: honor.Player);
                }
                var allStarDate = PlayerHonors.AllStarDate(season.Year);
                if (allStarDate <= from.Date || allStarDate > date.Date || _keys.Contains("allstarhonor:" + season.Year)) continue;
                var stars = PlayerHonors.AllStars(season, date);
                if (stars.Count == 0 || !_keys.Add("allstarhonor:" + season.Year)) continue;
                Publish(allStarDate, NewsCategory.League, season.Year + " 올스타 명단 발표",
                    "전반기 실제 기록으로 " + stars.Count + "명의 올스타를 선정했습니다.\n\n" +
                    string.Join("\n", stars.Select(h => h.Position + " · " + h.Player.Name + " (" + Club(s, h.ClubId) + ")")) +
                    "\n\n리그 기록실의 올스타 명단에서 전원 인터뷰를 확인할 수 있습니다.", -1, stars.Any(h => h.ClubId == 0));
                var representative = stars.OrderByDescending(h => h.Score).First();
                foreach (var honor in stars.Where(h => h.ClubId == 0 || h == representative))
                    Publish(allStarDate, NewsCategory.League, "올스타 선정 인터뷰 · " + honor.Player.Name,
                        Club(s, honor.ClubId) + " / " + honor.Position + " / " + honor.Record + "\n\n" + honor.Interview,
                        honor.ClubId, player: honor.Player);
            }
        }

        public string Advance(GameSession s, DateTime from, DateTime date, LeagueAdvanceReport report)
        {
            Synchronize(s, date);
            if (LastTurn >= date.Date) return "";
            var featureFrom = LastTurn > from ? LastTurn : from;
            LastTurn = date.Date;
            Expire(s, date);
            if (Pending == null) TryIssueConduct(s,date);
            var games = Games(s, from, date).ToList();
            if (report != null)
            {
                if (report.OwnGames > 0)
                {
                    var latest = games.Where(g => g.PostseasonStage == -1 && g.Involves(0)).OrderByDescending(g => g.Date).FirstOrDefault();
                    Publish(date, NewsCategory.League, s.ClubName + " 최근 " + report.OwnGames + "경기 " + report.Wins + "승 " + report.Losses + "패 " + report.Ties + "무",
                        report.Summary + "\n정규시즌 순위 " + (s.League.Current.Ranked().FindIndex(x => x.Club.Id == 0) + 1) + "위", 0, game: latest);
                    // A single game now constitutes a normal turn. Scale per
                    // game instead of dropping every sample smaller than five.
                    PublicApproval = Clamp(PublicApproval + (report.Wins - report.Losses) * (2.8f / Math.Max(20, report.OwnGames)), 0, 100);
                }
                if (report.OwnFuturesGames > 0) Publish(date, NewsCategory.Club, "퓨처스리그 경기 보고", report.FuturesSummary, 0, true, true);
                if (report.PostseasonGames > 0 || report.TiebreakGames > 0)
                    Publish(date, NewsCategory.League, "포스트시즌 결과", report.PostseasonSummary + (report.LastSeries?.Winner != null ? "\n시리즈 승자 " + report.LastSeries.Winner.Name(s.ClubName) : ""), -1, report.OwnPostseasonGames > 0);
                if (report.Champion != null && _keys.Add("champion:" + s.League.Current.Year))
                    Publish(date, NewsCategory.League, report.Champion.Name(s.ClubName) + " 한국시리즈 우승", "정규시즌과 포스트시즌을 마치고 우승 구단이 결정됐습니다.", report.Champion.Id);
                if (report.AwardsPublished && s.League.Current.Awards != null && _keys.Add("awards:" + s.League.Current.Year))
                {
                    var a = s.League.Current.Awards;
                    Publish(date, NewsCategory.League, "정규시즌 시상식", "MVP " + (a.Mvp?.Player.Name ?? "-") + " / 신인상 " + (a.Rookie?.Player.Name ?? "-"), -1,
                        a.Mvp?.LastClubId == 0 || a.Rookie?.LastClubId == 0);
                }
            }
            var featureGames = games.Where(g => g.Date >= featureFrom).Distinct().ToList();
            var regularDeltas = featureGames.Where(g => g.Played && !g.Forfeit && !g.IsFutures && g.PostseasonStage == -1)
                .OrderBy(g => g.Date).SelectMany(GameDeltas).ToList();
            PublishFeatureNews(s, featureFrom, date, featureGames, regularDeltas);
            PublishPlayerHonors(s, from, date, games);
            PublishNarrativeNews(s,featureFrom,date,featureGames,regularDeltas);
            // Sentiment drifts slowly toward actual fan loyalty instead of growing without limit.
            float drift = 1f - (float)Math.Pow(1f - .045f, Math.Max(0, (date - from).TotalDays) / 30.4375);
            PublicApproval = Clamp(PublicApproval + (s.Business.Own.Loyalty - PublicApproval) * drift, 0f, 100f);
            if (Pending == null && (LastDecisionIssued == default || (date - LastDecisionIssued).TotalDays >= 24))
            {
                // Preserve the form-related interview choices when the user
                // advances one game at a time. Use actual recent league form.
                var decisionReport = report;
                if (report != null && report.OwnGames > 0 && report.OwnGames < 7 && report.Champion == null)
                {
                    var recent = Games(s, date.AddDays(-30), date).Where(g => g.PostseasonStage == -1 && g.Involves(0)).ToList();
                    decisionReport = new LeagueAdvanceReport
                    {
                        Wins = recent.Count(g => g.ResultFor(0) > 0),
                        Losses = recent.Count(g => g.ResultFor(0) < 0),
                        Ties = recent.Count(g => g.ResultFor(0) == 0)
                    };
                }
                TryIssue(s, from, date, decisionReport);
            }
            // Normally Synchronize already covered this cutoff. If the caller
            // advanced a full year (or more) in one turn, new backdated reports
            // may also need pruning.
            if (date.Year > 1 && from.Date <= date.Date.AddYears(-1))
                PruneMatchNewsIncremental(date);
            return Pending == null ? "" : "\n\n홍보실: 대응할 이슈 1건 · 홈 뉴스 피드에서 확인 (" + Pending.Deadline.ToString("M/d") + "까지)";
        }

        private static NewsChoice Choice(string title, string statement, string impact, float approval, float popularity, float loyalty,
            float fans = 0f, float morale = 0f, float trust = 0f, float relief = 0f, float cost = 0f)
            => new NewsChoice { Title = title, Statement = statement, Impact = impact, Approval = approval, Popularity = popularity,
                Loyalty = loyalty, Fans = fans, Morale = morale, Trust = trust, Relief = relief, CostEok = cost };

        private void Issue(DateTime date, NewsDecisionKind kind, string title, string question, PlayerData player, params NewsChoice[] options)
        {
            var decision = new NewsDecision { Id = ++_decisionId, Kind = kind, Issued = date, Deadline = date.AddDays(30),
                Title = title, Question = question, Player = player };
            decision.Choices.AddRange(options);
            var article = Publish(date, NewsCategory.Event, title, question + "\n홍보실 대응 기한: " + decision.Deadline.ToString("yyyy.MM.dd"),
                0, true, true, player: player);
            article.DecisionId = decision.Id; decision.ArticleId = article.Id;
            Decisions.Add(decision); LastDecisionIssued = date;
        }

        private void TryIssueConduct(GameSession s, DateTime date)
        {
            // Queue the response behind any existing pending news decision. The
            // discipline itself has already been applied independently of the owner.
            var issue=RosterManagement.Players(s.Roster).Where(p=>p.Life!=null&&!p.Retired)
                .SelectMany(p=>p.Life.History.Where(e=>e.ClubId==0 && e.ArticleId>0 &&
                    e.SuspensionEnd>e.Date && (date-e.Date).TotalDays>=0 && (date-e.Date).TotalDays<=60 &&
                    !_keys.Contains("conduct:"+e.ArticleId)).Select(e=>new {Player=p, Event=e}))
                .OrderByDescending(x=>x.Event.Date).ThenByDescending(x=>x.Event.ArticleId).FirstOrDefault();
            if (issue==null || !_keys.Add("conduct:"+issue.Event.ArticleId)) return;
            Issue(date,NewsDecisionKind.PlayerConduct,issue.Player.Name+" 징계 관련 구단 대응",
                "리그 징계가 확정되었습니다. 구단의 대응 방향을 결정하세요. 선택과 무관하게 리그 출장 정지는 유지됩니다.",issue.Player,
                Choice("공식 사과 및 재발 방지","위반 사실을 무겁게 받아들이고 재발 방지와 피해 회복에 힘쓰겠다.","팬 여론 및 구단 신뢰 회복",2.5f,.4f,.75f),
                Choice("상담·교육 및 재발 방지","선수에게 교육과 상담을 지원하고 복귀 전 재발 방지 계획을 마련하겠다.","선수 관계 개선 · 행사비 0.10억",1.5f,.15f,.65f,0,3f,3f,2f,.10f),
                Choice("리그 징계 수용","리그의 판단을 존중하고 징계 기간 동안 경기 출전을 제한한다.","추가 비용 없음 · 제한적 팬 여론 회복",.6f,0,.25f));
        }

        private void TryIssue(GameSession s, DateTime from, DateTime date, LeagueAdvanceReport report)
        {
            var concern = s.Clubhouse.History.LastOrDefault(x => x.ClubId == 0 && x.Kind == "이적 요청" && x.Date >= from && x.Date <= date &&
                x.Player != null && s.RosterManagement.Owns(x.Player) && ClubhouseData.Profile(x.Player).TradeRequest);
            if (concern != null && _keys.Add("concern:" + s.Clubhouse.History.IndexOf(concern)))
            {
                Issue(date, NewsDecisionKind.PlayerConcern, "내부 이적 요청 대응", concern.Player.Name + " 선수가 이적을 요청했습니다. 선수의 사적인 고충을 보호하면서 어떤 방향으로 대응하시겠습니까?", concern.Player,
                    Choice("비공개 면담 주선", "개별 면담을 주선하고 감독과 해결 방향을 논의한다.", "해당 선수 신뢰·불만 개선", .2f, 0, .25f, 0, 3f, 5f, 8f),
                    Choice("원칙적인 공식 입장", "선수와 충분히 소통하되 구체적 개인 사정은 공개하지 않겠다.", "팬 신뢰 개선 · 선수 부담 완화", 1.5f, .35f, .7f, 100f, 1f, 2f, 3f),
                    Choice("프로 의식 강조", "팀의 공동 목표와 계약에 대한 책임을 강조한다.", "일부 팬 지지 · 관계 악화 위험", .7f, .25f, -.35f, 0, -3f, -5f, -5f)); return;
            }
            var injury = s.Injuries.History.LastOrDefault(x => x.ClubIdAtInjury == 0 && x.Severity == InjurySeverity.Major && x.Start >= from && x.Start < date &&
                x.Unavailable(date) && s.RosterManagement.Owns(x.Player));
            if (injury != null && _keys.Add("injury:" + s.Injuries.History.IndexOf(injury)))
            {
                Issue(date, NewsDecisionKind.Injury, injury.Player.Name + " 부상 관련 입장", "팬들이 주요 부상 이후 구단의 지원과 선수 보호 방침을 묻고 있습니다.", injury.Player,
                    Choice("회복 우선", "선수의 충분한 회복을 최우선으로 하겠다.", "선수 사기·신뢰 및 팬 충성도 개선", 1f, .3f, .7f, 120f, 5f, 3f, 2f),
                    Choice("대체 전력 검토", "감독과 프런트가 기존 선수단의 대체 전력을 검토하겠다.", "경영 대응에 대한 긍정적 평가", 1.6f, .5f, .2f, 180f, -1f, 0f),
                    Choice("개인 정보 보호", "세부 치료 정보는 보호하고 공식 발표만 이어가겠다.", "선수와 팬의 장기적 신뢰", .6f, 0f, .55f, 40f, 2f, 2f)); return;
            }
            if (report?.Champion?.Id == 0 || report != null && report.OwnGames >= 8 && report.Wins / (float)report.OwnGames >= .68f)
            {
                if (_keys.Add("celebrate:" + date.Year + ":" + date.Month))
                {
                    Issue(date, NewsDecisionKind.Celebration, report.Champion?.Id == 0 ? "우승 후 구단주 인터뷰" : "호성적 관련 구단주 인터뷰", "기자들이 구단의 최근 좋은 성적과 다음 목표에 대해 묻고 있습니다.", null,
                        Choice("선수와 스태프에게 공을 돌린다", "좋은 결과는 선수단 전체가 쌓아 올린 성과다.", "선수단 사기와 팬 신뢰 개선", 1.6f, .65f, .7f, 230f, 3f, 1f, 1f),
                        Choice("더 높은 경쟁 목표 강조", "지금의 흐름을 이어 더 높은 순위 경쟁에 나서겠다.", "대중 관심 증가 · 선수단 압박", 2.5f, 1.15f, .2f, 460f, -1f, 0, -1f),
                        Choice("평정심 유지", "한 경기씩 차분하게 준비하겠다.", "안정적인 분위기와 충성도", .8f, .2f, .8f, 100f, 2f, 1f, 1f)); return;
                }
            }
            if (report != null && report.OwnGames >= 7 && report.Wins / (float)report.OwnGames <= .38f && _keys.Add("results:" + date.Year + ":" + date.Month))
            {
                Issue(date, NewsDecisionKind.Results, "성적 부진 관련 기자회견", "최근 " + report.OwnGames + "경기에서 " + report.Wins + "승 " + report.Losses + "패를 기록했습니다. 구단주에게 개선 방향을 묻습니다.", null,
                    Choice("감독과 선수단 지지", "감독의 결정권을 존중하며 회복을 함께 기다리겠다.", "선수단 신뢰 개선 · 일부 팬 불만", -.35f, -.2f, .3f, -80f, 3.5f, 2f, 2f),
                    Choice("문제 인정과 점검", "부진을 무겁게 받아들이고 프런트 지원을 점검하겠다.", "팬 여론 회복 · 선수단 부담 완화", 1.7f, .45f, .75f, 160f, 1f, 0f, 1f),
                    Choice("책임 강조", "구단 구성원 모두 결과에 책임감을 가져야 한다.", "단기 주목도 증가 · 사기와 신뢰 하락", 1.1f, .6f, -.8f, 100f, -3.5f, -3f, -2f)); return;
            }
            var month = s.Finance.GetLatestReport();
            if (month != null && month.HomeGames >= 5 && month.Occupancy < .48f && _keys.Add("fans:" + month.Year + ":" + month.Month))
            {
                Issue(date, NewsDecisionKind.Fans, "홈 관중 감소에 대한 팬 간담회", "최근 홈경기 좌석 점유율이 " + (month.Occupancy * 100).ToString("0") + "%입니다. 팬 경험 개선 제안이 들어왔습니다.", null,
                    Choice("팬 간담회 개최", "팬 대표의 의견을 직접 듣고 서비스 개선 방향을 논의한다.", "팬 충성도와 여론 개선", 1.5f, .5f, 1.5f, 450f, 1f, 0, 0, .35f),
                    Choice("홈경기 팬 환영 행사", "소규모 관중 환영 프로그램을 운영한다.", "관심과 팬 유입 증가 · 비용 발생", 2f, 1.1f, 1f, 900f, .5f, 0, 0, .65f),
                    Choice("현 운영 유지", "현재 서비스를 유지하며 월별 관중 데이터를 검토한다.", "추가 비용 없음 · 반응은 제한적", -.8f, -.2f, -.45f, -160f)); return;
            }
            if (month != null && month.NetIncomeEok < -7f && s.Finance.CashEok < 100f && _keys.Add("finance:" + month.Year + ":" + month.Month))
            {
                Issue(date, NewsDecisionKind.Finance, "구단 재정 설명 요청", "월간 적자 " + month.NetIncomeEok.ToString("0.0") + "억에 대해 팬과 지역 언론이 운영 방침을 묻고 있습니다.", null,
                    Choice("현황과 지원 방향 설명", "재정 현황을 설명하고 선수단 운영 안정성을 검토하겠다.", "투명성·충성도 개선", 1.4f, .2f, .65f, 100f, 1f),
                    Choice("지출 효율 점검 강조", "필수 전력을 유지하며 운영 지출을 점검하겠다.", "재정 신뢰 개선 · 선수단 부담", 1.8f, .2f, .2f, 50f, -1f),
                    Choice("정기 결산 후 발표", "확정된 결과를 정기 결산 때 전달하겠다.", "정보 공개 지연으로 일부 불만", -.6f, -.15f, -.25f)); return;
            }
            // In-fiction local outreach opportunity. At most once per selected month.
            if ((date.Month == 2 || date.Month == 5 || date.Month == 8 || date.Month == 11) && _keys.Add("community:" + date.Year + ":" + date.Month))
                Issue(date, NewsDecisionKind.Community, "지역 유소년 야구 행사 제안", "지역 유소년 야구 교실에서 구단의 공식 후원과 팬 교류 프로그램을 제안했습니다.", null,
                    Choice("야구 교실 지원", "훈련용품과 구단 홍보 인력을 지원한다.", "지역 팬 확대 · 홍보 비용", 1.2f, .5f, .8f, 500f, 1f, 0, 0, .3f),
                    Choice("지역 야구 축제 공동 개최", "지역 야구 행사와 구단 팬 교류 프로그램을 함께 운영한다.", "더 큰 팬 유입 · 높은 행사 비용", 2.1f, 1.25f, 1.1f, 1100f, 1.5f, 0, 0, .8f),
                    Choice("다음 기회로 보류", "현재 운영 일정을 고려해 이번 제안은 정중히 보류한다.", "추가 비용 없음", -.25f, 0, -.15f));
        }

        private void Expire(GameSession s, DateTime date)
        {
            foreach (var d in Decisions.Where(d => d.Pending && date.Date > d.Deadline).ToList())
            {
                d.Selected = -2; d.Resolved = date; d.Result = "대응 기한 경과. 별도 행사나 조치는 집행하지 않았습니다.";
                PublicApproval = Clamp(PublicApproval - .65f, 0, 100);
                Publish(date, NewsCategory.Event, "대응 기한 경과 · " + d.Title, d.Result, 0, true, true, player: d.Player);
            }
        }

        public string ResponseProblem(GameSession s, NewsDecision decision, int index, DateTime date)
        {
            if (decision == null || !Decisions.Contains(decision) || !decision.Pending) return "이미 처리된 이슈입니다.";
            if (date.Date > decision.Deadline || date.Date < decision.Issued) return "대응 기한이 지났거나 아직 진행할 수 없습니다.";
            if (date.Date != s.Calendar.CurrentDate.Date || date.Date != s.Business.Cursor.Date) return "현재 일정의 대응만 가능합니다.";
            if (index < 0 || index >= decision.Choices.Count) return "선택지를 다시 확인하세요.";
            float cost = decision.Choices[index].CostEok;
            if (cost > 0 && s.Finance.CashEok + .0001f < s.Business.ActualMonth(date.Year, date.Month).CampaignExpenseEok + cost)
                return "해당 월에 약정된 홍보·행사비를 부담할 현금이 부족합니다.";
            return null;
        }

        public string Respond(GameSession s, NewsDecision decision, int index, DateTime date, out string result)
        {
            result = "";
            string problem = ResponseProblem(s, decision, index, date);
            if (problem != null) return problem;
            var choice = decision.Choices[index];
            if (!s.Business.TryPublicReaction(date, choice.CostEok, choice.Popularity, choice.Loyalty, choice.Fans, out problem)) return problem;
            PublicApproval = Clamp(PublicApproval + choice.Approval, 0f, 100f);
            var targets = (decision.Player != null ? new[] { decision.Player }.AsEnumerable() : RosterManagement.Players(s.Roster))
                .Where(p => s.RosterManagement.Owns(p) && !p.Retired && p.ContractYears > 0 && p.DraftEntrySeason <= date.Year);
            foreach (var p in targets)
            {
                var m = ClubhouseData.Profile(p);
                m.Morale = Clamp(m.Morale + choice.Morale, 0, 100);
                m.ManagerTrust = Clamp(m.ManagerTrust + choice.Trust, 0, 100);
                m.Unrest = Clamp(m.Unrest - choice.Relief, 0, 100);
                if (m.Unrest < 35f) m.Concern = "";
                if (m.Unrest < 38f && m.ManagerTrust >= 48f) m.TradeRequest = false;
            }
            decision.Selected = index; decision.Resolved = date;
            result = choice.Statement + "\n팬 여론 " + ApprovalLabel(PublicApproval) + " / 인기도 " + s.Business.Own.Popularity.ToString("0") +
                " / 충성도 " + s.Business.Own.Loyalty.ToString("0") + (choice.CostEok > 0 ? "\n홍보·행사비 " + choice.CostEok.ToString("0.00") + "억 약정 (월말 정산)" : "\n추가 비용 없음");
            decision.Result = result;
            bool privateResult = decision.Kind == NewsDecisionKind.PlayerConcern;
            Publish(date, NewsCategory.Event, "대응 완료 · " + decision.Title, result, 0, true, privateResult, player: decision.Player);
            return null;
        }
    }
}

