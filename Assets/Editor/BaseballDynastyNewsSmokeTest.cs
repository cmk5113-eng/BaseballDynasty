using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyNewsSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Newsroom Smoke Test")]
    public static void Run()
    {
        var s = new GameSession { ClubName = "뉴스 테스트 구단" };
        var date = s.Calendar.CurrentDate;
        var newsroom = s.Newsroom;
        newsroom.Synchronize(s, date);
        int count = newsroom.Articles.Count;
        Check(count >= 2 && newsroom.Articles.Any(a => a.Headline.Contains(s.ClubName)), "초기 뉴스");
        newsroom.Synchronize(s, date);
        Check(newsroom.Articles.Count == count, "초기 중복 방지");
        s.Trades.History.Add(new TradeRecord { Date = date, ClubName = s.Trades.Clubs[0].Name, Received = "영입 선수", Sent = "이적 선수" });
        newsroom.Synchronize(s, date);
        newsroom.Synchronize(s, date);
        Check(newsroom.Articles.Count == count + 1 && newsroom.Articles.Last().Body.Contains("영입 선수"), "실제 트레이드 기록 반영");

        // Controlled report isolates editorial outcomes from random match results.
        newsroom.Advance(s, date.AddDays(-30), date, new LeagueAdvanceReport { From = date.AddDays(-30), To = date, Wins = 2, Losses = 6 });
        var d = newsroom.Pending;
        Check(d != null && d.Kind == NewsDecisionKind.Results && d.Choices.Count == 3, "부진 인터뷰 발생");
        float approval = newsroom.PublicApproval, loyalty = s.Business.Own.Loyalty;
        string error = newsroom.Respond(s, d, 1, date, out string result);
        Check(error == null && d.Selected == 1 && newsroom.PublicApproval > approval && s.Business.Own.Loyalty > loyalty && !string.IsNullOrEmpty(result), "선택 효과");
        Check(newsroom.Respond(s, d, 1, date, out _) != null, "대응 중복 방지");

        var paid = new NewsDecision { Id = 999, Kind = NewsDecisionKind.Community, Issued = date, Deadline = date.AddDays(30), Title = "행사 비용 테스트", Question = "지역 행사" };
        paid.Choices.Add(new NewsChoice { Title = "지원", Statement = "지원 결정", Impact = "행사비", CostEok = .5f, Fans = 10f });
        newsroom.Decisions.Add(paid);
        float cash = s.Finance.CashEok, oldExpense = s.Business.ActualMonth(date.Year, date.Month).CampaignExpenseEok;
        s.Finance.CashEok = 0;
        Check(newsroom.ResponseProblem(s, paid, 0, date) != null, "현금 부족 검증");
        s.Finance.CashEok = cash;
        Check(newsroom.Respond(s, paid, 0, date, out _) == null && Math.Abs(s.Finance.CashEok - cash) < .001f &&
            Math.Abs(s.Business.ActualMonth(date.Year, date.Month).CampaignExpenseEok - oldExpense - .5f) < .001f, "행사비 월말 약정");

        var clone = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(clone.Newsroom.Articles.Count == newsroom.Articles.Count && clone.Newsroom.Decisions.Count == 2 &&
            clone.Newsroom.Decisions.All(x => !x.Pending) && Math.Abs(clone.Newsroom.PublicApproval - newsroom.PublicApproval) < .001f, "v6 뉴스 저장 복원");
        int savedCount = clone.Newsroom.Articles.Count;
        clone.Newsroom.Synchronize(clone, date);
        Check(savedCount == clone.Newsroom.Articles.Count, "저장 후 중복 방지");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV5ForTest(new GameSession()));
        Check(legacy.Newsroom != null && legacy.Newsroom.Articles.Any(a => a.Headline == "뉴스 피드 개편") && legacy.Newsroom.Pending == null, "v5 마이그레이션");

        var next = new DateTime(date.Year, date.Month, 1).AddMonths(1);
        s.Business.AdvanceTo(next);
        s.Finance.SettleBetween(date, next, s.Roster, s.Staff);
        var report = s.Finance.GetLatestReport();
        Check(report != null && Math.Abs(report.CampaignExpenseEok - oldExpense - .5f) < .001f &&
            Math.Abs(s.Finance.CashEok - cash - report.NetIncomeEok) < .001f, "월말 행사비 단일 반영");
        cash = s.Finance.CashEok;
        s.Finance.SettleBetween(date, next, s.Roster, s.Staff);
        Check(Math.Abs(s.Finance.CashEok - cash) < .001f, "중복 정산 방지");

        var expiring = new NewsDecision { Id = 1000, Title = "기한 테스트", Issued = date, Deadline = date.AddDays(30) };
        newsroom.Decisions.Add(expiring);
        newsroom.Advance(s, date, date.AddDays(31), null);
        Check(expiring.Selected == -2 && !expiring.Pending, "기한 경과 자동 종료");
        Debug.Log("Baseball Dynasty v0.24 newsroom smoke test passed.");
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Newsroom test: " + message);
    }
}
