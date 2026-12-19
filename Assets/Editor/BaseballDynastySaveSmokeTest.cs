#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

// Unity 메뉴에서 별도 테스트 패키지 없이 실행 가능. 실제 사용자 저장 슬롯은 쓰지 않는다.
public static class BaseballDynastySaveSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Save Round Trip")]
    public static void Run()
    {
        var original = new GameSession { ClubName = "테스트 구단", OwnerName = "테스트", Difficulty = "어려움" };
        var initial = RoundTrip(original);
        Check(initial.ClubName == original.ClubName && initial.OwnerName == original.OwnerName &&
            initial.Difficulty == original.Difficulty && initial.Roster.FirstTeam.Count == original.Roster.FirstTeam.Count, "초기 구단 상태");
        while (original.Calendar.CurrentDate < new DateTime(2027, 4, 1)) Advance(original);
        var midseason = RoundTrip(original);
        Check(midseason.League.Current.GamesPlayed > 0 && midseason.League.Futures.Current.GamesPlayed > 0, "1·2군 경기 저장");
        Advance(original); Advance(midseason);
        Compare(original, midseason);
        while (original.Calendar.CurrentDate < DraftMarket.EventDate(2027)) Advance(original);
        Check(original.Draft.InProgress && original.Draft.IsOwnTurn, "드래프트 도중 저장");
        var draft = RoundTrip(original);
        Check(draft.Draft.PicksMade == original.Draft.PicksMade && draft.Draft.IsOwnTurn, "드래프트 지명 순번 복원");
        var pick = original.Draft.Prospects.First();
        var samePick = draft.Draft.Prospects.First(p => p.PublicRank == pick.PublicRank);
        Check(original.Draft.SelectOwn(pick) == null && draft.Draft.SelectOwn(samePick) == null, "복원한 드래프트에서 지명");
        Check(original.Draft.PicksMade == draft.Draft.PicksMade && original.Draft.History.Count == draft.Draft.History.Count, "드래프트 계속 진행");
        original.Draft.DelegateRemaining(65);
        while (original.Calendar.CurrentDate < new DateTime(2027, 11, 20)) Advance(original);
        var postseason = RoundTrip(original);
        Check(postseason.League.Current.Postseason != null && postseason.League.Current.Postseason.Complete, "포스트시즌 복원");
        Check(postseason.League.Current.Awards != null, "시상식 복원");
        byte[] packed = GameSaveStore.Encode(postseason);
        bool rejected = false;
        try { GameSaveStore.Decode(packed.Take(packed.Length / 2).ToArray()); }
        catch (Exception) { rejected = true; }
        Check(rejected, "잘린 압축 데이터 거부");
        Debug.Log("[Baseball Dynasty] Save/Load smoke test passed: initial, season, deterministic continuation, draft, postseason, corrupt data.");
    }

    private static GameSession RoundTrip(GameSession original)
    {
        var clone = GameSaveStore.Decode(GameSaveStore.Encode(original));
        Check(!ReferenceEquals(original, clone), "독립된 세션");
        Check(ReferenceEquals(clone.Roster, clone.League.Clubs[0].Roster), "소속 선수단 공유");
        Check(ReferenceEquals(clone.Injuries, clone.League.Injuries), "부상 공유");
        Check(ReferenceEquals(clone.RosterManagement.Futures, clone.League.Futures), "퓨처스 참조");
        Check(ReferenceEquals(clone.Facilities, clone.Finance.Facilities), "시설과 재무 연결");
        foreach (var season in clone.League.Seasons.Concat(clone.League.Futures.Seasons))
        {
            foreach (var entry in season.Players) Check(ReferenceEquals(entry.Key, entry.Value.Player), "선수 기록 키의 동일 참조");
            foreach (var game in season.Schedule.Where(g => g.Played && !g.Forfeit))
                foreach (var line in game.AwayBatters.Concat(game.HomeBatters))
                    Check(ReferenceEquals(season.Record(line.Player)?.Player, line.Player), "박스스코어와 시즌 기록 연결");
        }
        Compare(original, clone);
        return clone;
    }
    private static void Compare(GameSession a, GameSession b)
    {
        Check(a.Calendar.CurrentDate == b.Calendar.CurrentDate && Math.Abs(a.Finance.CashEok - b.Finance.CashEok) < 0.001f, "일정과 재무");
        Check(a.Board.Mandates.Count == b.Board.Mandates.Count && a.Board.Reviews.Count == b.Board.Reviews.Count && Math.Abs(a.Board.Trust - b.Board.Trust) < .001f, "모기업 평가 복원");
        Check(a.Newsroom.Articles.Count == b.Newsroom.Articles.Count && a.Newsroom.Decisions.Count == b.Newsroom.Decisions.Count && Math.Abs(a.Newsroom.PublicApproval - b.Newsroom.PublicApproval) < .001f, "뉴스·이슈 기록 복원");
        Check(a.Injuries.History.Count == b.Injuries.History.Count, "부상 기록");
        Check(a.Clubhouse.History.Count == b.Clubhouse.History.Count && Math.Abs(ClubhouseData.Cohesion(a.Roster) - ClubhouseData.Cohesion(b.Roster)) < .001f, "선수단 심리 복원");
        Check(a.Rivals.Reports.Count == b.Rivals.Reports.Count && a.Rivals.Moves.Count == b.Rivals.Moves.Count &&
            a.Trades.Clubs.Zip(b.Trades.Clubs, (x, y) => Math.Abs(x.CashEok - y.CashEok) < .001f && x.Strategy == y.Strategy).All(x => x), "상대 구단 자동 운영");
        Check(a.RosterManagement.History.Count == b.RosterManagement.History.Count, "선수단 운영 이력");
        string Signature(LeagueSeason s) => string.Join("|", s.Schedule.Where(g => g.Played).Select(g => g.Date.Ticks + ":" + g.AwayRuns + ":" + g.HomeRuns + ":" + (g.TacticalReport?.Events.Count ?? 0)));
        Check(Signature(a.League.Current) == Signature(b.League.Current) && Signature(a.League.Futures.Current) == Signature(b.League.Futures.Current), "경기 결과");
    }
    private static void Advance(GameSession s)
    {
        Check(!s.Draft.InProgress, "진행 중인 드래프트를 먼저 종료");
        var from = s.Calendar.CurrentDate;
        var to = s.Calendar.AdvanceToNextMilestone().Date;
        s.Newsroom.Synchronize(s, from);
        s.Board.Ensure(s, from);
        s.Clubhouse.CaptureRosters(s, from);
        var newsReport = s.League.Advance(from, to);
        s.Facilities.AdvanceTo(to);
        s.Business.Own.Capacity = s.Facilities.StadiumCapacityAt(to);
        s.Staff.AdvanceContracts(from, to);
        s.Finance.SettleBetween(from, to, s.Roster, s.Staff);
        s.Rivals.SettleBetween(s, from, to);
        s.Clubhouse.Advance(s, from, to);
        s.RosterManagement.AdvanceBetween(from, to);
        s.FreeAgents.Advance(to, s.ClubName, s.Career, s.League, s.Rivals, s.Tryouts);
        s.Draft.Advance(to, s.Tryouts);
        var complete = s.League.LastCompleted;
        if (complete != null && complete.Year == s.Draft.ClassYear - 2)
            s.Draft.ApplyLeagueOrder(complete.FinalSeasonOrder().AsEnumerable().Reverse().Select(t => t.Club.Rival));
        s.Career.ProcessSeasonEnd(s, to);
        s.Rivals.Advance(s, to);
        s.RosterManagement.ReviewAll(to);
        s.Clubhouse.CaptureRosters(s, to);
        s.Newsroom.Advance(s, from, to, newsReport);
        s.Board.Advance(s, from, to);
    }
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Save test failed: " + label);
    }
}
#endif
