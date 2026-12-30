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
        VerifyFeatureArticles();
        VerifyCareerMilestoneIntervals();
        VerifyTitlesSave();
        VerifyFACompensationNews();
        VerifyNewsSearchFilters();
        VerifyOwnMatchHonorNews();
        VerifyNewsCheckboxesAndMarkAllRead();
        VerifyMatchNewsRetention();
        VerifyIncrementalNewsIndexes();
        VerifyClosedSeasonMilestoneCache();
        VerifyGoldNameAndQuietContracts();
        Debug.Log("Baseball Dynasty newsroom and feature article smoke tests passed.");
    }
    private static void VerifyIncrementalNewsIndexes()
    {
        var s = new GameSession(); var news = s.Newsroom; var date = s.Calendar.CurrentDate;
        var player = s.Roster.FirstTeam.First();
        var injury = new InjuryEpisode { Player = player, ClubIdAtInjury = 0, Start = date,
            ExpectedMedicalReturn = date.AddDays(10), Severity = InjurySeverity.Moderate, Diagnosis = "테스트 부상" };
        s.Injuries.History.Add(injury);
        var pick = new DraftPick { ClassYear = date.Year + 1, Overall = 1, Status = DraftPickStatus.Pending,
            Prospect = new DraftProspect { Player = new PlayerData { Name = "테스트 신인", Age = 18, Type = PlayerType.Batter } } };
        s.Draft.History.Add(pick);
        news.Synchronize(s, date);
        int pendingCount = news.Articles.Count(a => a.Headline.StartsWith("우리 구단 신인 지명·계약 동향"));
        Check(pendingCount == 1 && !news.Articles.Any(a => a.Player == player && a.Headline.EndsWith(" 복귀 가능")), "pending indexes retain unfinished rows");
        news.Synchronize(s, date);
        Check(news.Articles.Count(a => a.Headline.StartsWith("우리 구단 신인 지명·계약 동향")) == pendingCount, "unchanged draft row not repeated");

        injury.MedicalReturn = date.AddDays(2);
        pick.Status = DraftPickStatus.Signed;
        news.Synchronize(s, date.AddDays(1));
        Check(!news.Articles.Any(a => a.Player == player && a.Headline.EndsWith(" 복귀 가능")) &&
            news.Articles.Count(a => a.Headline.StartsWith("우리 구단 신인 지명·계약 동향")) == pendingCount + 1 &&
            news.Articles.Any(a => a.Headline.StartsWith("우리 구단 신인 지명·계약 동향") && a.Body.Contains("계약 완료")), "draft transition and future injury recovery");
        news.Synchronize(s, date.AddDays(2)); news.Synchronize(s, date.AddDays(2));
        Check(news.Articles.Count(a => a.Player == player && a.Headline.EndsWith(" 복귀 가능")) == 1, "indexed injury recovery published exactly once");

        var game = s.League.Current.Schedule.First();
        var old = news.Publish(date.AddYears(-1), NewsCategory.League, "경기 결과", "", game: game);
        var record = news.Publish(date.AddYears(-1), NewsCategory.League, "통산 500안타 기록 달성", "", game: game);
        // Appended after index warm-up; no assumption about the chronological order of Articles.
        news.Synchronize(s, date.AddDays(2));
        Check(!news.Articles.Contains(old) && news.Articles.Contains(record), "incremental retention covers backdated articles and preserves milestones");
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        int count = loaded.Newsroom.Articles.Count;
        loaded.Newsroom.Synchronize(loaded, date.AddDays(2));
        Check(loaded.Newsroom.Articles.Count == count && !loaded.Newsroom.Articles.Any(a => a.Id == old.Id), "runtime indexes rebuild after save/load without duplicate news");
    }

    private static void VerifyClosedSeasonMilestoneCache()
    {
        var s = new GameSession();
        var current = s.League.Current;
        var closed = new LeagueSeason(current.Year - 1, s.League.Clubs);
        s.League.Seasons.Insert(0, closed);
        var player = s.Roster.FirstTeam.First(p => !p.IsPitcher);
        var prior = new SeasonPlayerRecord { Player = player, LastClubId = 0, BattingGames = 998 };
        prior.Batting.Player = player; prior.Batting.H = 998; prior.Batting.AB = 2200; prior.Batting.HR = 40;
        closed.Players.Add(player, prior);
        var first = current.Schedule.First(g => g.Home.Id == 0);
        var second = current.Schedule.First(g => g.Home.Id == 0 && g.Date > first.Date);
        foreach (var game in new[] { first, second })
        {
            game.HomeBatters.Add(new BattingLine { Player = player, Position = player.PrimaryPosition, PA = 4, AB = 4, H = 1 });
            game.HomeRuns = 2; game.AwayRuns = 1;
            current.ApplyResult(game);
            s.Newsroom.Advance(s, game.Date, game.Date.AddDays(1), null);
        }
        Check(s.Newsroom.Articles.Count(a => a.Player == player && a.Headline.Contains(1000.ToString("N0") + "안타") &&
            a.Headline.EndsWith(" 달성") && a.Game == second) == 1, "closed totals survive repeated turns and live current season advances");
        Check(player.Titles.Count(x => x.Id == "hr40season") == 1 && player.Titles.Count(x => x.Id == "hits1000") == 1,
            "past season title and live career title preserved");
    }

    private static void VerifyGoldNameAndQuietContracts()
    {
        var s = new GameSession(); var news = s.Newsroom; var date = s.Calendar.CurrentDate;
        var gold = new PlayerData { Name = "금색선수", OverTenWar = true, Type = PlayerType.Batter, Age = 40 };
        var ordinary = new PlayerData { Name = "일반선수", Type = PlayerType.Batter, Age = 40 };
        var names = new NewsNameHighlighter(new[] { gold, ordinary });
        var article = new NewsArticle { Player = gold, Headline = "금색선수와 일반선수" };
        Check(names.Format(article.Headline, article) == "<color=#F5C85B>금색선수</color>와 일반선수" &&
            !article.Headline.Contains("<color"), "Name formatting uses the permanent flag, and leaves stored text plain");
        var homonym = new PlayerData { Name = gold.Name };
        names = new NewsNameHighlighter(new[] { gold, ordinary, homonym });
        Check(names.Format(gold.Name, new NewsArticle { Player = homonym }) == gold.Name &&
            names.Format(gold.Name, article).Contains("<color"), "Homonyms use actual article identity");
        foreach (var p in new[] { gold, ordinary })
        {
            s.League.Current.Players.Add(p, new SeasonPlayerRecord { Player = p, BattingGames = 20, LastClubId = 0 });
            s.Career.Retirements.Add(new RetirementRecord { Player = p, LastClubId = 0, Age = 40, Date = date });
        }
        s.RosterManagement.History.Add(new RosterActionRecord { Date = date, Title = ordinary.Name + " 연봉 재계약", Detail = "1억" });
        s.FreeAgents.History.Add(new FARecord { Date = date, Headline = gold.Name + " 계약 성과 정산", Detail = "구단 / 지급 2.00억" });
        s.FreeAgents.History.Add(new FARecord { Date = date, Headline = ordinary.Name + " 계약 성과 정산", Detail = "구단 / 지급 1.25억" });
        news.Synchronize(s, date); news.Synchronize(s, date);
        Check(news.FeedArticles.Count(a => a.Headline.StartsWith("은퇴 특집")) == 1 &&
            news.FeedArticles.Any(a => a.Headline.StartsWith("은퇴 특집") && a.Player == gold), "Only gold retirees get features");
        Check(news.FeedArticles.Any(a => a.Headline.Contains("현역 은퇴")) &&
            !news.FeedArticles.Any(a => a.Headline.EndsWith(" 연봉 재계약")), "Retirement digest remains; routine renewals are quiet");
        var digest = news.FeedArticles.Single(a => a.Headline.EndsWith(" 선수단 성과급 일괄 정산"));
        Check(digest.Body.Contains("3.25억") && digest.Body.Contains("2명"), "Performance settlement digest totals all players once");
    }

    private static void VerifyMatchNewsRetention()
    {
        var s = new GameSession();
        var news = s.Newsroom;
        var now = s.Calendar.CurrentDate;
        var cutoff = now.AddYears(-1);
        var game = s.League.Current.Schedule.First(g => g.Involves(0));
        var player = s.Roster.FirstTeam.First();
        var expired = new[]
        {
            news.Publish(cutoff, NewsCategory.League, "최근 1경기 1승 0패 0무", "", 0, game: game),
            news.Publish(cutoff.AddDays(-1), NewsCategory.Club, "퓨처스리그 경기 보고", "", 0, true, true),
            news.Publish(cutoff, NewsCategory.League, "수훈선수 인터뷰 · " + player.Name, "", 0, game: game, player: player),
            news.Publish(cutoff.AddMonths(-2), NewsCategory.League, "수훈선수 인터뷰 · 상대 선수", "", 1, game: game)
        };
        expired[0].Read = true;
        var recent = news.Publish(cutoff.AddDays(1), NewsCategory.League, "최근 1경기 1승 0패 0무", "", 0, game: game);
        var retained = new[]
        {
            news.Publish(cutoff, NewsCategory.League, "통산 500안타 기록 달성", "", 0, game: game, player: player),
            news.Publish(cutoff, NewsCategory.League, "올스타 선정 인터뷰 · " + player.Name, "", 0, player: player),
            news.Publish(cutoff, NewsCategory.League, "5월 MVP · " + player.Name, "", 0, player: player),
            news.Publish(cutoff, NewsCategory.League, "포스트시즌 결과", "", 0),
            news.Publish(cutoff, NewsCategory.League, "한국시리즈 우승", "", 0),
            news.Publish(cutoff, NewsCategory.Market, "FA 계약", "", 0),
            news.Publish(cutoff, NewsCategory.Club, "시즌 첫 홈경기 매진", "", 0, game: game),
            news.Publish(cutoff, NewsCategory.Event, "경기 부진 대응", "", 0, true, true)
        };
        var response = retained[retained.Length - 1];
        response.DecisionId = 99;
        news.Decisions.Add(new NewsDecision { Id = 99, ArticleId = response.Id, Kind = NewsDecisionKind.Results,
            Issued = cutoff, Deadline = cutoff.AddDays(30), Selected = -2, Resolved = cutoff.AddDays(31) });
        // At the day before the anniversary, only strictly older stories expire.
        Check(news.PruneExpiredMatchNews(now.AddDays(-1)) == 2 &&
            news.Articles.Contains(expired[0]) && news.Articles.Contains(expired[2]), "경기 뉴스 삭제 날짜 경계");
        news.Synchronize(s, now);
        Check(expired.All(a => !news.Articles.Contains(a)) && news.Articles.Contains(recent) &&
            retained.All(a => news.Articles.Contains(a)), "1년 경과 경기결과 및 수훈 인터뷰만 삭제");
        Check(s.League.Current.Schedule.Contains(game) && retained[0].Game == game, "경기 및 선수 기록 보존");
        int count = news.Articles.Count;
        news.Synchronize(s, now);
        Check(news.Articles.Count == count, "뉴스 재동기화 및 삭제 중복 방지");
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(expired.All(a => !loaded.Newsroom.Articles.Any(x => x.Id == a.Id)) &&
            retained.All(a => loaded.Newsroom.Articles.Any(x => x.Id == a.Id)) &&
            loaded.Newsroom.Articles.Any(a => a.Id == recent.Id), "삭제된 뉴스의 저장 및 불러오기");
    }

    private static void VerifyFeatureArticles()
    {
        var s = new GameSession { ClubName = "기획기사 테스트 구단" };
        var start = s.Calendar.CurrentDate;
        var news = s.Newsroom;
        news.Synchronize(s, start);
        Check(s.Business.TryLaunchCampaign(s.Business.Campaigns[0], start, out _), "홍보 행사 시작");
        news.Synchronize(s,start);
        int count = news.Articles.Count;
        Check(news.Articles.Count(a => a.Source.Contains("홍보실") && a.Headline.Contains(s.Business.Campaigns[0].Name)) == 1, "실제 캠페인 기사");
        news.Synchronize(s,start);
        Check(news.Articles.Count == count, "홍보 기사 중복 방지");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        restored.Newsroom.Synchronize(restored,start);
        Check(restored.Newsroom.Articles.Count == count, "홍보 기사 저장 후 중복 방지");

        var season=s.League.Current;
        var player=s.Roster.FirstTeam.First(p=>!p.IsPitcher);
        var first=season.Schedule.First(g=>g.Home.Id==0);
        var second=season.Schedule.First(g=>g.Home.Id==0&&g.Date>first.Date);
        var prior=new SeasonPlayerRecord { Player=player, LastClubId=0, BattingGames=400 };
        prior.Batting.Player=player;prior.Batting.H=999;prior.Batting.AB=2500;
        season.Players.Add(player,prior);
        first.AwayRuns=3;first.HomeRuns=4;
        first.HomeBatters.Add(new BattingLine { Player=player, Position=player.PrimaryPosition, PA=4, AB=4, H=1, HR=1, RBI=2, R=1 });
        first.Business=new MatchBusinessRecord { Attendance=24000, Capacity=24000 };
        first.TacticalReport=new ManagerGameReport();
        first.TacticalReport.Add(0,9,false,2,-1,"주목:끝내기 홈런","9회말 2아웃 실제 끝내기",player);
        season.ApplyResult(first);
        second.AwayRuns=1;second.HomeRuns=2;
        second.HomeBatters.Add(new BattingLine { Player=player, Position=player.PrimaryPosition, PA=4, AB=4, H=2, RBI=1 });
        second.Business=new MatchBusinessRecord { Attendance=24000, Capacity=24000 };
        season.ApplyResult(second);
        news.Advance(s,first.Date,second.Date.AddDays(1),null);
        var record=news.Articles.Where(a=>a.Player==player&&a.Headline.Contains("통산")&&a.Headline.Contains(1000.ToString("N0")+"안타")).ToList();
        Check(record.Count==1&&record[0].Game==first&&record[0].Date==first.Date,"빠른 진행 정확한 통산 기록 달성일");
        Check(record[0].Body.Contains("안타 "+1000.ToString("N0")), "달성 직후 집계 (나중 경기 미포함)");
        Check(news.Articles.Any(a=>a.Player==player&&a.Game==first&&a.Headline.Contains("끝내기 홈런")&&a.Body.Contains("9회말 2아웃")),"실제 플레이 기사와 연결");
        Check(news.Articles.Count(a=>a.Headline.Contains("시즌 첫 홈경기 매진"))==1,"매진 뉴스 최초 1회");
        Check(PlayerTitles.Earned(player).Any(t=>t.Id=="hits1000"),"실제 통산 기록 칭호");
        Check(PlayerTitles.Earned(player).Any(t=>t.Id=="walkoff"&&t.Date==first.Date),"실제 끝내기 칭호");
        Check(news.Articles.Any(a=>a.Player==player&&a.Headline.Contains("칭호 획득")),"칭호 획득 기사");
        count=news.Articles.Count;
        news.Advance(s,first.Date,second.Date.AddDays(1),null);
        Check(news.Articles.Count==count,"동일 진행 기사 중복 방지");
    }

    private static void VerifyCareerMilestoneIntervals()
    {
        var s = new GameSession();
        var season = s.League.Current;
        var hitters = s.Roster.FirstTeam.Where(p => !p.IsPitcher).Take(4).ToList();
        var hitter = hitters[0]; var veteran = hitters[1]; var rookie = hitters[2]; var shortCareer = hitters[3];
        var pitchers = s.Roster.FirstTeam.Where(p => p.IsPitcher).Take(2).ToList();
        var pitcher = pitchers[0]; var shortArm = pitchers[1];
        rookie.DraftEntrySeason = season.Year;
        var batPrior = new SeasonPlayerRecord { Player = hitter, LastClubId = 0, BattingGames = 998 };
        batPrior.Batting.Player = hitter; batPrior.Batting.H = 498; batPrior.Batting.HR = 98; batPrior.Batting.AB = 3000;
        season.Players.Add(hitter, batPrior);
        var armPrior = new SeasonPlayerRecord { Player = pitcher, LastClubId = 0, PitchingGames = 998 };
        armPrior.Pitching.Player = pitcher; armPrior.Pitching.W = 48; armPrior.Pitching.K = 498;
        season.Players.Add(pitcher, armPrior);
        var veteranPrior = new SeasonPlayerRecord { Player = veteran, LastClubId = 0, BattingGames = 2999 };
        veteranPrior.Batting.Player = veteran; veteranPrior.Batting.H = 4499; veteranPrior.Batting.HR = 699;
        veteranPrior.Batting.AB = 15000; season.Players.Add(veteran, veteranPrior);
        var shortPrior = new SeasonPlayerRecord { Player = shortCareer, LastClubId = 0, BattingGames = 99 };
        shortPrior.Batting.Player = shortCareer; shortPrior.Batting.H = 99; shortPrior.Batting.HR = 49; shortPrior.Batting.AB = 400;
        season.Players.Add(shortCareer, shortPrior);
        var shortArmPrior = new SeasonPlayerRecord { Player = shortArm, LastClubId = 0, PitchingGames = 99 };
        shortArmPrior.Pitching.Player = shortArm; shortArmPrior.Pitching.W = 9; shortArmPrior.Pitching.K = 99;
        season.Players.Add(shortArm, shortArmPrior);

        var first = season.Schedule.First(g => g.Home.Id == 0);
        var second = season.Schedule.First(g => g.Home.Id == 0 && g.Date > first.Date);
        foreach (var game in new[] { first, second })
        {
            game.HomeBatters.Add(new BattingLine { Player = hitter, Position = hitter.PrimaryPosition, PA = 4, AB = 4, H = 1, HR = 1, R = 1, RBI = 1 });
            game.HomePitchers.Add(new PitchingLine { Player = pitcher, Outs = 3, W = 1, K = 1 });
            if (game == first)
            {
                game.HomeBatters.Add(new BattingLine { Player = shortCareer, Position = shortCareer.PrimaryPosition, PA = 4, AB = 4, H = 1, HR = 1 });
                game.HomePitchers.Add(new PitchingLine { Player = shortArm, Outs = 3, W = 1, K = 1 });
            }
            if (game == second)
            {
                game.HomeBatters.Add(new BattingLine { Player = veteran, Position = veteran.PrimaryPosition, PA = 4, AB = 4, H = 1, HR = 1, R = 1, RBI = 1 });
                game.HomeBatters.Add(new BattingLine { Player = rookie, Position = rookie.PrimaryPosition, PA = 4, AB = 4, H = 1, HR = 1, R = 1, RBI = 1 });
            }
            game.HomeRuns = 4; game.AwayRuns = 1;
            season.ApplyResult(game);
        }
        s.Newsroom.Advance(s, first.Date, second.Date.AddDays(1), null);
        var achievements = s.Newsroom.Articles.Where(a => a.Headline.Contains(", 통산 ") && a.Headline.EndsWith(" 달성")).ToList();
        Check(!achievements.Any(a => a.Game == first) && !achievements.Any(a => a.Player == rookie), "기준 미달/첫 기록 달성 뉴스 방지");
        var batting = achievements.Single(a => a.Player == hitter);
        Check(batting.Game == second && batting.Headline.Contains("500안타") && batting.Headline.Contains("100홈런") &&
            batting.Headline.Contains(1000.ToString("N0") + "경기 출전"), "타격 및 출전 기록 단위");
        var pitching = achievements.Single(a => a.Player == pitcher);
        Check(pitching.Game == second && pitching.Headline.Contains("50승") && pitching.Headline.Contains("500탈삼진") &&
            pitching.Headline.Contains(1000.ToString("N0") + "경기 출전"), "투구 및 출전 기록 단위");
        var exceptional = achievements.Single(a => a.Player == veteran);
        Check(exceptional.Headline.Contains(4500.ToString("N0") + "안타") && exceptional.Headline.Contains("700홈런") &&
            exceptional.Headline.Contains(3000.ToString("N0") + "경기 출전"), "기존 최고 구간 초과 기록 기사");
    }

    private static void VerifyFACompensationNews()
    {
        var s = new GameSession();
        var date = s.Calendar.CurrentDate;
        var rival = s.Trades.Clubs[0];
        var history = s.FreeAgents.History;
        // Legacy records have no dedicated compensation articles yet.
        history.Add(new FARecord { Date = date, Headline = "현금FA / " + s.ClubName + " 이적",
            Detail = rival.Name + " → " + s.ClubName + " · 2년 / 연봉 11.1억 · 보상금 19.2억" });
        history.Add(new FARecord { Date = date, Headline = "선수FA / " + s.ClubName + " 이적",
            Detail = rival.Name + " → " + s.ClubName + " · 3년 · 보상금 7.5억 + 이적선수" });
        history.Add(new FARecord { Date = date, Headline = "대기FA / " + rival.Name + " 이적",
            Detail = s.ClubName + " → " + rival.Name + " · 3년 · 보상 선택 대기 (FA 시장에서 3일 이내 선택)" });
        history.Add(new FARecord { Date = date, Headline = "확정FA FA 보상 확정",
            Detail = rival.Name + " → 우리 구단 · 10.0억 (현금)" });
        history.Add(new FARecord { Date = date, Headline = "재계약FA / " + s.ClubName + " 재계약",
            Detail = s.ClubName + " → " + s.ClubName + " · 원소속 재계약" });
        s.Newsroom.InitializeLegacy(s, date);
        s.Newsroom.Synchronize(s, date);
        var comp = s.Newsroom.Articles.Where(a => NewsroomData.FACompensationInvolves(a, s.ClubName)).ToList();
        Check(comp.Count == 3 && comp.All(a => a.OwnRelated &&
            NewsroomData.FACompensationInvolves(a, rival.Name)), "과거 FA 보상 뉴스와 양쪽 구단 분류");
        Check(comp.Any(a => a.Headline.Contains("현금FA") && a.Body.Contains("19.2억") && a.Body.Contains("보상선수: 없음")),
            "현금 보상 기사");
        Check(comp.Any(a => a.Headline.Contains("이적선수") && a.Body.Contains("보상선수 이적: " + s.ClubName + " → " + rival.Name)),
            "보상선수 이적 방향");
        Check(!comp.Any(a => a.Body.Contains("대기FA") || a.Body.Contains("재계약FA")), "미확정/재계약 보상 오보 방지");

        // Actual pending selection: the published article must link the exact moved player.
        var selected = RosterManagement.Players(rival.Roster).First(p => !p.IsForeignPlayer && !p.Retired &&
            (p.ContractYears > 0 || p.RenewalPendingSeason > 0) && !MilitaryRules.IsServing(p));
        selected.FACompensationReserved = true;
        var pending = new PendingFACompensation
        {
            Entry = new FACandidate { Player = new PlayerData { Name = "직접선택FA" }, Grade = "B" },
            Buyer = rival, Date = date, Deadline = date.AddDays(3), Season = date.Year,
            CashOnly = 10f, PlayerCash = 5f
        };
        pending.EligiblePlayers.Add(selected);
        s.FreeAgents.PendingCompensations.Add(pending);
        Check(s.FreeAgents.ResolveCompensation(pending, selected, date) == null &&
            RosterManagement.Players(s.Roster).Contains(selected), "보상선수 확정");
        Check(s.Newsroom.Articles.Any(a => a.Player == selected && a.Category == NewsCategory.Market &&
            a.Headline.StartsWith("FA 보상선수") && a.Body.Contains("직접선택FA")), "실제 선수 참조 연결");
        s.Newsroom.Synchronize(s, date);
        int count = s.Newsroom.Articles.Count;
        s.Newsroom.Synchronize(s, date);
        Check(count == s.Newsroom.Articles.Count && s.Newsroom.Articles.Count(a =>
            a.Headline.StartsWith("FA 보상선수") && a.Player == selected) == 1, "보상 뉴스 중복 방지");
        Check(!s.Newsroom.Articles.Any(a => a.Headline == "직접선택FA FA 보상 확정"), "일반 보상 뉴스 중복 방지");

        var clone = GameSaveStore.Decode(GameSaveStore.Encode(s));
        clone.Newsroom.Synchronize(clone, date);
        Check(clone.Newsroom.Articles.Count == count && clone.Newsroom.Articles.Any(a => a.Player != null &&
            a.Headline.StartsWith("FA 보상선수") && a.Player.Name == selected.Name && RosterManagement.Players(clone.Roster).Contains(a.Player)),
            "보상 뉴스 저장 후 중복 방지 및 선수 참조 복원");
    }

    private static void VerifyNewsCheckboxesAndMarkAllRead()
    {
        var s = new GameSession { ClubName = "뉴스 필터 구단" };
        var date = s.Calendar.CurrentDate;
        var news = s.Newsroom;
        news.Synchronize(s, date);
        var own = s.League.Clubs[0];
        var rival = s.League.Clubs[1];
        var ownImportant = news.Publish(date, NewsCategory.Market, "FA 계약", "우리 선수 영입", own.Id);
        var ownNormal = news.Publish(date, NewsCategory.League, "최근 경기 결과", "승리", own.Id);
        var rivalImportant = news.Publish(date, NewsCategory.Market, "다른 구단 FA 계약", "선수 영입", rival.Id);
        var rivalNormal = news.Publish(date, NewsCategory.League, "타 구단 최근 경기", "결과", rival.Id);
        var related = news.Publish(date, NewsCategory.Market, "FA 보상선수", "보상 지급 구단: " + s.ClubName, rival.Id);
        var examples = new[] { ownImportant, ownNormal, rivalImportant, rivalNormal, related };
        NewsArticle[] Filter(bool ownOnly, bool importantOnly, bool unreadOnly = false) =>
            examples.Where(a => NewsFeedQuery.MatchesOptions(a, own, s.ClubName, ownOnly, importantOnly, unreadOnly)).ToArray();
        Check(Filter(false,false).Length == 5 && Filter(true,false).SequenceEqual(new[] { ownImportant, ownNormal, related }) &&
            Filter(false,true).SequenceEqual(new[] { ownImportant, rivalImportant, related }),
            "우리팀 및 중요 기사 체크박스 독립 필터");
        Check(Filter(true,true).SequenceEqual(new[] { ownImportant, related }), "우리팀 AND 중요 기사 동시 선택");
        ownImportant.Read = true;
        Check(Filter(true,true,true).SequenceEqual(new[] { related }), "두 체크박스와 미열람 조건 결합");

        // More than one page; global read-all must not be restricted to the current filtered page.
        for (int i = 0; i < 45; i++)
            news.Publish(date, NewsCategory.League, "기사 " + i, "일반 뉴스", rival.Id);
        var hidden = news.Publish(date, NewsCategory.League, "수훈선수 인터뷰 · 상대 선수", "과거 기사", rival.Id);
        var decision = new NewsDecision { Id = 999, Title = "대응 유지", Issued = date, Deadline = date.AddDays(3) };
        news.Decisions.Add(decision);
        int total = news.Articles.Count, unread = news.UnreadCount;
        Check(unread > 40 && news.MarkAllRead() == unread && news.UnreadCount == 0 &&
            news.FeedArticles.All(a => a.Read) && news.Articles.Count == total && !hidden.Read,
            "전체 페이지 읽음 처리, 숨겨진 기사 및 뉴스 기록 보존");
        Check(news.MarkAllRead() == 0 && decision.Pending && news.Pending == decision, "반복 처리 및 미결 대응 보존");
        var clone = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(clone.Newsroom.FeedArticles.All(a => a.Read) && clone.Newsroom.UnreadCount == 0 &&
            clone.Newsroom.Decisions.Any(d => d.Id == 999 && d.Pending), "읽음 상태와 대응 상태 저장 후 복원");
        var newArticle = news.Publish(date.AddDays(1), NewsCategory.Club, "새 기사", "새 소식", own.Id);
        Check(!newArticle.Read && news.UnreadCount == 1, "이후 새 기사의 미열람 상태 유지");
    }

    private static void VerifyOwnMatchHonorNews()
    {
        var s = new GameSession();
        var season = s.League.Current;
        var win = season.Schedule.First(g => g.Home.Id == 0);
        var loss = season.Schedule.First(g => g.Home.Id == 0 && g.Date > win.Date);
        var own = s.Roster.FirstTeam.First(p => !p.IsPitcher);
        var rival = loss.Away.Roster.FirstTeam.First(p => !p.IsPitcher);
        win.HomeRuns = 4; win.AwayRuns = 0;
        win.HomeBatters.Add(new BattingLine { Player = own, Position = own.PrimaryPosition, PA = 4, AB = 4, H = 2, HR = 1, RBI = 3, R = 1 });
        season.ApplyResult(win);
        loss.HomeRuns = 0; loss.AwayRuns = 4;
        loss.AwayBatters.Add(new BattingLine { Player = rival, Position = rival.PrimaryPosition, PA = 4, AB = 4, H = 2, HR = 1, RBI = 3, R = 1 });
        season.ApplyResult(loss);
        var news = s.Newsroom;
        news.Advance(s, win.Date, loss.Date.AddDays(1), null);
        var interviews = news.Articles.Where(a => a.Headline.StartsWith("수훈선수 인터뷰 · ")).ToList();
        Check(interviews.Count == 1 && interviews[0].Player == own && interviews[0].ClubId == 0 && interviews[0].Game == win,
            "우리 구단 경기 수훈선수 인터뷰만 발행");
        Check(PlayerHonors.Match(loss)?.Player == rival, "상대 구단 수훈선수 경기 기록 유지");
        int unread = news.UnreadCount;
        var legacy = news.Publish(loss.Date, NewsCategory.League, "수훈선수 인터뷰 · " + rival.Name, "이전 기사",
            loss.Away.Id, true, game: loss, player: rival);
        Check(news.Articles.Contains(legacy) && !news.FeedArticles.Contains(legacy) && news.UnreadCount == unread,
            "이전 상대 구단 인터뷰 숨김 및 미열람 건수 제외");
        var monthly = news.Publish(loss.Date, NewsCategory.League, "4월 MVP · " + rival.Name, "월간 수상 기록", loss.Away.Id);
        Check(news.FeedArticles.Contains(monthly) && news.UnreadCount == unread + 1, "월간 MVP 뉴스는 유지");
    }

    private static void VerifyNewsSearchFilters()
    {
        var s = new GameSession { ClubName = "인천 하버스" };
        var own = s.League.Clubs[0];
        var rival = s.League.Clubs[1];
        var date = new DateTime(2030, 1, 15);
        var compensation = new NewsArticle
        {
            Category = NewsCategory.Market, Date = date, ClubId = -1,
            Headline = "FA 보상선수 · 김선수, " + rival.Name(s.ClubName) + " 이적",
            Body = "FA 계약 선수: 윤승현\n보상 지급 구단: 인천 하버스\n보상 수령 구단: " + rival.Name(s.ClubName)
        };
        NewsArticle Article(NewsCategory category, string headline, string body = "") =>
            new NewsArticle { Category = category, Headline = headline, Body = body, Date = date };
        var contract = Article(NewsCategory.Market, "윤승현 / FA 계약");
        var trade = Article(NewsCategory.Market, "구단 간 트레이드");
        var draft = Article(NewsCategory.Market, "2030 신인 드래프트 종료");
        var posting = Article(NewsCategory.Market, "MLB 포스팅 계약");
        var award = Article(NewsCategory.League, "올스타 명단 발표");
        var record = Article(NewsCategory.League, "김선수 통산 100홈런 달성");
        record.Game = s.League.Current.Schedule.First();
        var matchHonor = Article(NewsCategory.League, "수훈선수 인터뷰 · 김선수");
        matchHonor.Game = record.Game;
        var gameResult = Article(NewsCategory.League, "최근 1경기 1승 0패");
        gameResult.Game = record.Game;
        var military = Article(NewsCategory.Event, "김선수 병역 혜택 · 조기 전역");
        var retirement = Article(NewsCategory.League, "3명 현역 은퇴");
        var injury = Article(NewsCategory.Medical, "김선수 복귀 가능");
        var hall = Article(NewsCategory.League, "김선수 명예의 전당 헌액");
        var national = Article(NewsCategory.League, "2030 아시안게임 종료 · 대한민국 1위", "병역 혜택 5명");
        var league = Article(NewsCategory.League, "포스트시즌 결과");
        var finance = Article(NewsCategory.Finance, "1월 월간 결산");
        var sponsorship = Article(NewsCategory.Club, "새 후원 계약");
        var club = Article(NewsCategory.Club, "시즌 첫 홈경기 매진");
        club.Game = record.Game;
        var incident = Article(NewsCategory.Clubhouse, "선수 간 갈등");
        var digest = Article(NewsCategory.Market, "구단 운영 동향 3건",
            "트레이드: 선수 교환\n외국인 계약: 선수 영입\n모기업 지원: 3억");
        var topic = NewsFeedQuery.Topic(compensation);
        Check(NewsFeedQuery.Labels.Length == 11 &&
            NewsFeedQuery.Labels.Length == Enum.GetValues(typeof(NewsFeedTopic)).Length, "통합 뉴스 분류 10종 및 전체");
        Check(new[] { compensation, contract, trade, draft, posting, digest }.All(a =>
            NewsFeedQuery.Topic(a) == NewsFeedTopic.Contracts), "FA 보상·트레이드·드래프트·해외 진출을 계약으로 통합");
        Check(new[] { military, retirement, injury, hall }.All(a => NewsFeedQuery.Topic(a) == NewsFeedTopic.Players),
            "병역·은퇴·부상·명예의 전당을 선수동향으로 통합");
        Check(new[] { award, league, Article(NewsCategory.League, "월간 MVP"), Article(NewsCategory.League, "골든글러브 수상") }
            .All(a => NewsFeedQuery.Topic(a) == NewsFeedTopic.League), "수상 및 리그 소식 통합");
        Check(NewsFeedQuery.Topic(national) == NewsFeedTopic.National && NewsFeedQuery.Topic(matchHonor) == NewsFeedTopic.MatchHonors &&
            NewsFeedQuery.Topic(record) == NewsFeedTopic.Milestones && NewsFeedQuery.Topic(gameResult) == NewsFeedTopic.Games,
            "국대·수훈선수·마일스톤·경기 결과 분리");
        Check(NewsFeedQuery.Topic(finance) == NewsFeedTopic.Finance && NewsFeedQuery.Topic(sponsorship) == NewsFeedTopic.Finance &&
            NewsFeedQuery.Topic(club) == NewsFeedTopic.ClubEvents && NewsFeedQuery.Topic(incident) == NewsFeedTopic.Events,
            "재정·행사·돌발 이벤트 독립 분류");
        Check(NewsFeedQuery.MatchesTopic(compensation, topic, NewsFeedTopic.Contracts) &&
            !NewsFeedQuery.MatchesTopic(compensation, topic, NewsFeedTopic.Players) &&
            !NewsFeedQuery.MatchesTopic(national, NewsFeedQuery.Topic(national), NewsFeedTopic.League) &&
            NewsFeedQuery.MatchesTopic(digest, NewsFeedQuery.Topic(digest), NewsFeedTopic.Finance),
            "통합 필터 및 여러 종류를 포함한 운영 동향 기사");
        Check(NewsFeedQuery.MatchesSearch(compensation, NewsFeedQuery.Tokens("윤승현 인천하버스"), s.ClubName, topic) &&
            NewsFeedQuery.MatchesSearch(compensation, NewsFeedQuery.Tokens("인천 하버스"), s.ClubName, topic) &&
            !NewsFeedQuery.MatchesSearch(compensation, NewsFeedQuery.Tokens("윤승현 없음선수"), s.ClubName, topic),
            "복합 검색 및 구단명 공백 무시");
        Check(NewsFeedQuery.TryPeriod("2030-01", out int year, out int month, out int day) &&
            NewsFeedQuery.MatchesPeriod(compensation, year, month, day) &&
            !NewsFeedQuery.MatchesPeriod(compensation, year, month + 1, day) &&
            NewsFeedQuery.TryPeriod("2030.01.15", out year, out month, out day) &&
            NewsFeedQuery.MatchesPeriod(compensation, year, month, day) &&
            !NewsFeedQuery.TryPeriod("2030-02-30", out _, out _, out _) &&
            NewsFeedQuery.TryPeriod("", out year, out month, out day) && year == 0 && month == 0 && day == 0,
            "연/월/일 검색 및 잘못된 날짜 검증");
        Check(NewsFeedQuery.MatchesClub(compensation, own, s.ClubName) &&
            NewsFeedQuery.MatchesClub(compensation, rival, s.ClubName) &&
            NewsFeedQuery.IsLeagueNews(compensation), "구단별 보상 기사 및 리그 범위");
        compensation.Internal = true;
        Check(!NewsFeedQuery.MatchesClub(compensation, rival, s.ClubName) &&
            !NewsFeedQuery.IsLeagueNews(compensation), "타 구단에 내부 기사 노출 방지");
    }

    private static void VerifyTitlesSave()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var player=s.Roster.FirstTeam.First();
        PlayerPopularity.Ensure(player).Peak=95f;
        var earned=PlayerTitles.Evaluate(s,player,date);
        Check(earned.Any(t=>t.Id=="star90"),"인기도 칭호 부여");
        Check(PlayerTitles.Evaluate(s,player,date).Count==0,"칭호 중복 방지");
        PlayerPopularity.Ensure(player).Score=30f;
        var clone=GameSaveStore.Decode(GameSaveStore.Encode(s));
        var same=clone.Roster.FirstTeam.First(p=>p.JerseyNumber==player.JerseyNumber);
        Check(PlayerTitles.Earned(same).Any(t=>t.Id=="star90"&&t.Date==date.Date),"칭호 저장 복원 및 인기도 하락 후 유지");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV33ForTest(s));
        var migrated=old.Roster.FirstTeam.First(p=>p.JerseyNumber==player.JerseyNumber);
        Check(PlayerTitles.Earned(migrated).Any(t=>t.Id=="star90"),"v33 기존 성과 소급 인정");
        Check(!old.Newsroom.Articles.Any(a=>a.Headline.Contains("칭호 획득")),"마이그레이션 기사 폭주 방지");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Newsroom test: " + message);
    }
}
