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
        s.Rivals.Advance(s, to);
        Check(RosterManagement.Players(rival.Roster).Count() > originalRivalCount, "뎁스 보강");
        Check(s.Tryouts.Candidates.Count >= 4, "공동 시장 및 잔여 후보 (필요 시 추가 스카우팅)");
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
        VerifyDraftRenewal();
        VerifyRecoveryAndBusiness();
        Debug.Log("Rival operations, market, duplicate prevention and migration smoke tests passed.");
    }

    private static void VerifyRecoveryAndBusiness()
    {
        var s = new GameSession();
        var team = s.League.Clubs[1];
        var rival = team.Rival;
        var from = new DateTime(2027, 1, 1);
        float ownerCash = s.Finance.CashEok;
        int openingPrice = s.Business.Clubs[1].TicketPriceWon;
        s.Business.PlanRivalBusiness(team, new DateTime(2126, 1, 1), false, 1200f);
        Check(s.Business.Clubs[1].TicketPriceWon > openingPrice * 5 && s.Business.Clubs[1].RivalSponsors.Count == 3 &&
            s.Business.Clubs[1].RivalMedia.MonthlyEok > 0f, "AI 물가 연동 입장료·스폰서·중계권");
        var business = new GameSession();
        business.Business.PlanRivalBusiness(business.League.Clubs[1], from, false, 120f);
        business.Business.AdvanceTo(from.AddMonths(1));
        var actual = business.Business.ActualMonth(2027, 1, 1);
        Check(actual.SponsorshipRevenueEok > 0f && actual.RivalMediaRevenueEok > 0f &&
            actual.MarketingExpenseEok > 0f, "AI 사업 월별 실제 정산");
        business.Rivals.SettleBetween(business, from, from.AddMonths(1));
        var report = business.Rivals.Latest(1);
        Check(Mathf.Abs(report.DetailSponsorEok - actual.SponsorshipRevenueEok) < .01f &&
            Mathf.Abs(report.DetailMediaEok - actual.RivalMediaRevenueEok) < .01f, "중계권 및 스폰서 이중 수익 금지");

        // Deliberately destroy an unrelated AI roster and cash position in an isolated session.
        var recovery = new GameSession();
        team = recovery.League.Clubs[1]; rival = team.Rival;
        rival.Roster.FirstTeam.Clear(); rival.Roster.SecondTeam.Clear(); rival.CashEok = -500f;
        recovery.Rivals.SettleBetween(recovery, from, from.AddMonths(1));
        Check(rival.CashEok >= 9.99f && rival.RecoveryDebtEok > 490f, "회생 부채로 적자 이전");
        recovery.Rivals.EnsureMinimumRosters(recovery, from.AddMonths(1));
        var roster = RosterManagement.Players(rival.Roster).ToList();
        Check(roster.Count(p => p.ContractYears > 0 && !p.IsPitcher) >= 22 &&
            roster.Count(p => p.ContractYears > 0 && p.IsPitcher) >= 14 &&
            RosterManagement.DomesticCount(rival.Roster) <= RosterManagement.DomesticLimit,
            "선수 부족을 합법적 저연봉 계약으로 보강");
        Check(roster.All(p => p.ContractYears == 1 && p.SalaryEok >= LeagueEconomy.MinimumDomesticSalary(2027)) &&
            roster.Distinct().Count() == roster.Count && recovery.Finance.CashEok == ownerCash, "계약·소유권 보존");
        float debt = rival.RecoveryDebtEok;
        var roundTrip = GameSaveStore.Decode(GameSaveStore.Encode(recovery), GameSaveStore.FormatVersion);
        Check(Mathf.Abs(roundTrip.League.Clubs[1].Rival.RecoveryDebtEok - debt) < .01f &&
            RosterManagement.Players(roundTrip.League.Clubs[1].Roster).Count() == roster.Count, "회생 부채와 선수 저장");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV60ForTest(new GameSession()), 60);
        Check(legacy.League.Clubs[1].Rival.RecoveryDebtEok == 0f, "v60 기존 저장본 호환");
        legacy.Business.PlanRivalBusiness(legacy.League.Clubs[1], from, false, 100f);
        Check(legacy.Business.Clubs[1].RivalSponsors.Count == 3, "기존 사업 상태 초기화");
    }

    private static void VerifyDraftRenewal()
    {
        var s = new GameSession();
        var team = s.League.Clubs[1];
        var club = team.Rival;
        var roster = club.Roster;
        club.CashEok = 300f;
        club.Strategy = "균형 운영";
        // Ensure enough low-rated, veteran depth players to fill the domestic limit.
        while (RosterManagement.DomesticCount(roster) > 56)
            roster.SecondTeam.Remove(roster.SecondTeam.Last(p => !p.IsForeignPlayer));
        var youth = new PlayerData { Name = "보호 유망주", Type = PlayerType.Pitcher,
            PrimaryPosition = "SP", Age = 21, SalaryEok = .4f, ContractYears = 1, PotentialOverall = 90 };
        roster.AddToSecondTeam(youth);
        int i = 0;
        while (RosterManagement.DomesticCount(roster) < DraftMarket.DomesticRosterLimit)
            roster.AddToSecondTeam(new PlayerData { Name = "전력외 검증" + i++, Type = PlayerType.Pitcher,
                PrimaryPosition = "SP", Age = 31, SalaryEok = .4f, ContractYears = 1,
                Stuff = 40, Control = 40, Velocity = 40, Stamina = 40, PotentialOverall = 45 });
        var owner = RosterManagement.Players(s.Roster).ToArray();
        var date = DraftMarket.EventDate(s.Draft.ClassYear - 1);
        var season = s.League.Current;
        foreach (var game in season.Schedule.Where(g => g.Date < date).Take(200))
            season.ApplyResult(game);
        Check(season.GamesPlayed >= 200, "드래프트 평가 표본");
        s.Draft.Start(date, s);
        s.Draft.DelegateRemaining(70);
        var released = s.Rivals.Moves.Where(m => m.ClubId == team.Id && m.Kind == "드래프트 대비 방출").ToList();
        Check(released.Count == 8, "드래프트 정원 확보");
        Check(released.All(m => m.Player.ContractYears == 0 && !RosterManagement.Players(roster).Contains(m.Player) &&
            s.Tryouts.Candidates.Any(c => c.Player == m.Player && c.Source == "구단 방출")), "방출 선수 보존");
        Check(RosterManagement.Players(roster).Contains(youth), "유망주 보호");
        Check(s.Draft.History.Count(p => p.Club == club && p.Status == DraftPickStatus.Signed) >= 8 &&
            RosterManagement.DomesticCount(roster) <= DraftMarket.DomesticRosterLimit, "신인 지명 및 정원 한도");
        int moves = s.Rivals.Moves.Count;
        s.Draft.Start(date, s);
        Check(s.Rivals.Moves.Count == moves && owner.SequenceEqual(RosterManagement.Players(s.Roster)), "중복 방출 및 사용자 구단 보호");
    }
}
#endif


