#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyRivalSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Rival test: " + message);
    }

    [MenuItem("Baseball Dynasty/Tests/Rival Operations")]
    public static void Run()
    {
        Check(RivalOperations.ChooseStrategy("균형 운영", 100f, 20, 1, -5f, .65f, 2f, false) == "균형 운영", "초반 표본 보호");
        Check(RivalOperations.ChooseStrategy("균형 운영", 100f, 70, 2, -5f, .58f, .8f, false) == "우승 도전", "시즌 중 경쟁 전환");
        Check(RivalOperations.ChooseStrategy("우승 도전", 100f, 70, 6, 1f, .49f, -.1f, false) == "우승 도전", "전략 유지 구간");
        Check(RivalOperations.ChooseStrategy("균형 운영", 100f, 70, 9, 10f, .39f, -.8f, false) == "리빌딩", "시즌 중 리빌딩");
        Check(RivalOperations.ChooseStrategy("우승 도전", 20f, 70, 1, -8f, .65f, 1f, false) == "리빌딩", "재정 긴축 우선");
        var s = new GameSession();
        var rival = s.Trades.Clubs[0];
        var ownerPlayers = RosterManagement.Players(s.Roster).ToArray();
        float ownerCash = s.Finance.CashEok;
        float rivalCash = rival.CashEok;
        rival.CashEok = 45f;
        float stableBudget = RivalOperations.PayrollTarget(rival, 150f, 0f);
        float stressedBudget = RivalOperations.PayrollTarget(rival, 150f, -15f);
        Check(stressedBudget <= stableBudget && stressedBudget >= RivalOperations.Payroll(rival), "적자 전망 및 계약 보존");
        Check(RivalOperations.FinancialHealth(rival) == "주의", "재정 상태");
        rival.CashEok = rivalCash;
        var from = new DateTime(2027, 1, 1);
        var to = from.AddMonths(1);

        s.Rivals.SettleBetween(s, from, to);
        var report = s.Rivals.Reports.Single(x => x.ClubId == 1);
        Check(s.Rivals.Reports.Count == 9 && Mathf.Abs(rival.CashEok - (rivalCash + report.NetEok)) < .001f, "월 정산");
        s.Rivals.SettleBetween(s, from, to);
        Check(s.Rivals.Reports.Count == 9, "월 정산 중복");

        // Force this club to have recruitment headroom (without altering the owner's team).
        while (rival.Roster.SecondTeam.Count > 17) rival.Roster.SecondTeam.RemoveAt(rival.Roster.SecondTeam.Count - 1);
        foreach (var player in RosterManagement.Players(rival.Roster)) player.SalaryEok = .4f;
        rival.CashEok = 320f;
        int originalRivalCount = RosterManagement.Players(rival.Roster).Count();
        int marketCount = s.Tryouts.Candidates.Count;
        s.Rivals.Advance(s, to);
        Check(RosterManagement.Players(rival.Roster).Count() > originalRivalCount, "뎁스 보강");
        Check(s.Tryouts.Candidates.Count < marketCount && s.Tryouts.Candidates.Count >= 4, "공동 시장 및 잔여 후보");
        var all = s.League.Clubs.SelectMany(c => RosterManagement.Players(c.Roster)).ToList();
        Check(all.Distinct().Count() == all.Count && !s.Tryouts.Candidates.Any(c => all.Contains(c.Player)) &&
            !s.ForeignMarket.Candidates.Any(c => all.Contains(c.Player)), "선수 중복 등록 방지");
        foreach (var c in s.Trades.Clubs)
            Check(RosterManagement.DomesticCount(c.Roster) <= RosterManagement.DomesticLimit &&
                c.Roster.GetRegularForeignCount() <= 3 && c.Roster.GetRegularForeignPitcherCount() <= 2 &&
                c.Roster.GetAsianQuotaCount() <= 1, "등록 한도");
        Check(ownerPlayers.SequenceEqual(RosterManagement.Players(s.Roster)) && s.Finance.CashEok == ownerCash, "구단주 권한 보존");
        int moveCount = s.Rivals.Moves.Count;
        s.Rivals.Advance(s, to);
        Check(s.Rivals.Moves.Count == moveCount, "월 영입 중복 방지");

        var copy = GameSaveStore.Decode(GameSaveStore.Encode(s), GameSaveStore.FormatVersion);
        Check(copy.Rivals.Reports.Count == 9 && copy.Rivals.Moves.Count == moveCount &&
            Mathf.Abs(copy.Trades.Clubs[0].CashEok - rival.CashEok) < .001f, "AI 재정·행동 이력 복원");
        Check(copy.Rivals.Moves.Where(m => m.Kind == "트라이아웃 영입" || m.Kind == "외국인 계약")
            .All(m => RosterManagement.Players(copy.League.Clubs[m.ClubId].Roster).Contains(m.Player) ||
                copy.Rivals.Moves.Any(t => t.Kind == "구단 간 트레이드" && (t.Player == m.Player || t.OtherPlayer == m.Player))),
            "영입 선수 동일 참조 복원");

        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV2ForTest(new GameSession()), 2);
        Check(legacy.Rivals != null && legacy.Rivals.Reports.Count == 0 &&
            legacy.Rivals.LastSettledThrough == RivalOperations.MonthStart(legacy.Calendar.CurrentDate), "v2 저장본 변환");
        Debug.Log("Rival operations, market, duplicate prevention and migration smoke tests passed.");
    }
}
#endif
