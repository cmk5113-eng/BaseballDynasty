using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyAgingSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Baseball Dynasty/Tests/Aging and Injury Burden")]
    public static void Run()
    {
        var session = new GameSession();
        var p = session.Roster.FirstTeam.First(x => x.IsPitcher);
        p.Age = 38; p.Durability = 65; p.Professionalism = 65; p.Recovery = 65;
        var date = new DateTime(2027, 12, 1);
        var history = new[] {
            new InjuryEpisode { Player = p, Start = date.AddDays(-90), Severity = InjurySeverity.Major },
            new InjuryEpisode { Player = p, Start = date.AddDays(-180), Severity = InjurySeverity.Major, Recurrence = true },
            new InjuryEpisode { Player = p, Start = date.AddDays(1), Severity = InjurySeverity.Major },
            new InjuryEpisode { Player = p, Start = date.AddYears(-4), Severity = InjurySeverity.Major }
        };
        float burden = PlayerAging.InjuryBurden(history, date);
        Check(burden > 1.5f && burden < 2.35f, "부상 부담 가중치/날짜 범위 오류");
        Check(PlayerAging.InjuryBurden(history, date.AddYears(4)) == 0f, "오래된 부상 부담 소멸 오류");
        Check(PlayerAging.MonthlyDecline(p, 2, burden) > PlayerAging.MonthlyDecline(p, 1, burden), "구속과 제구 노화 차이 오류");
        Check(PlayerAging.MonthlyDecline(p, 2, burden) > PlayerAging.MonthlyDecline(p, 2, 0f), "부상 누적 노화 반영 오류");
        Check(PlayerAging.InjuryRiskMultiplier(burden) > 1f && PlayerAging.RehabRateMultiplier(p, burden) < 1f, "재부상/회복 위험 오류");
        Check(PlayerAging.MonthlyRehabLoss(p, 2, burden) > PlayerAging.MonthlyRehabLoss(p, 1, burden), "재활 중 신체 기량 손실 오류");
        Check(PlayerAging.RetirementChance(p, 60f, true, false, burden, true) >
            PlayerAging.RetirementChance(p, 60f, true, false, 0f, false), "은퇴 위험 차이 오류");
        p.Age = 32;
        Check(PlayerAging.RetirementChance(p, 60f, true, false, 0f, false) == 0f &&
            PlayerAging.RetirementChance(p, 60f, true, false, burden, true) > 0f, "조기 은퇴 제한 오류");
        p.Age = 44; p.ContractYears = 1;
        Check(!session.Career.TryRetireFromRoster(p, session.Roster, 0, session.League, date), "계약 중 은퇴 방지 오류");
        p.ContractYears = 0;
        Check(session.Career.TryRetireFromRoster(p, session.Roster, 0, session.League, date), "고령 은퇴 처리 오류");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        Check(restored.Career.Retirements.Any(x => x.Player.Name == p.Name && x.Player.Retired), "은퇴 저장 복원 오류");
        Debug.Log("Baseball Dynasty aging and injury burden smoke tests passed.");
    }
}
