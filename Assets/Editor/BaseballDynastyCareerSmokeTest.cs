using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyCareerSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Baseball Dynasty/Tests/Career and Legacy Migration")]
    public static void Run()
    {
        var session = new GameSession();
        var league = session.League;
        var season = league.Seasons[0];
        var player = session.Roster.FirstTeam.First(p => !p.IsPitcher);
        int originalNumber = player.JerseyNumber;

        // 두 구단에서 같은 선수 객체가 기록되는 이적 상황을 합성한다.
        var game1 = season.Schedule.First(g => g.Involves(0));
        int otherId = game1.Home.Id == 0 ? game1.Away.Id : game1.Home.Id;
        (game1.Home.Id == 0 ? game1.HomeBatters : game1.AwayBatters).Add(new BattingLine
        {
            Player = player, Position = player.PrimaryPosition, PA = 4, AB = 4, H = 1
        });
        game1.AwayRuns = 1; game1.HomeRuns = 2;
        season.ApplyResult(game1);

        var game2 = season.Schedule.First(g => g.Date > game1.Date && g.Involves(otherId));
        player.JerseyNumber = 77;
        (game2.Home.Id == otherId ? game2.HomeBatters : game2.AwayBatters).Add(new BattingLine
        {
            Player = player, Position = player.PrimaryPosition, PA = 2, AB = 2, H = 2, HR = 1, RBI = 1
        });
        game2.AwayRuns = 3; game2.HomeRuns = 2;
        season.ApplyResult(game2);
        player.JerseyNumber = originalNumber;

        var total = CareerData.Totals(league, player);
        var own = CareerData.Totals(league, player, 0);
        var other = CareerData.Totals(league, player, otherId);
        Check(total.Seasons == 1 && total.BattingGames == 2 && total.Batting.H == 3 &&
            total.Batting.PA == 6 && total.Batting.AB == 6 && total.Batting.HR == 1 &&
            total.Batting.RBI == 1 && Mathf.Abs(total.Batting.AVG - 0.5f) < 0.0001f &&
            Mathf.Abs(total.Batting.OPS - 1.5f) < 0.0001f,
            "통산 누적 기록 또는 타율/OPS 가중 합산 오류");
        Check(own.Batting.H == 1 && other.Batting.H == 2 && other.Batting.HR == 1 &&
            own.LastJerseyNumber == originalNumber && other.LastJerseyNumber == 77, "구단별 성적/등번호 스냅샷 오류");
        Check(!CareerData.Totals(league, player, null, true).Played, "퓨처스 기록 분리 오류");

        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeLegacyForTest(session), 1);
        var legacyPlayer = legacy.Roster.FirstTeam.First(p => p.Name == player.Name && p.JerseyNumber == originalNumber);
        var legacyOwn = CareerData.Totals(legacy.League, legacyPlayer, 0);
        var legacyOther = CareerData.Totals(legacy.League, legacyPlayer, otherId);
        Check(legacy.Career != null && !legacyPlayer.Retired && legacy.Roster.RetiredNumbers.Count == 0 &&
            legacyOwn.Batting.H == 1 && legacyOther.Batting.H == 2 && legacyOther.LastJerseyNumber == 0,
            "v1 저장본의 구단별 기록 재구성 또는 과거 등번호 처리 오류");

        // 계약 중인 고령 선수는 은퇴시키지 않고, 만료되면 은퇴 이력으로 이동한다.
        var date = new DateTime(season.Year, 12, 1);
        player.Age = 44;
        player.ContractYears = 1;
        Check(!session.Career.TryRetireFromRoster(player, session.Roster, 0, league, date), "계약 중 은퇴 오류");
        player.ContractYears = 0;
        Check(session.Career.TryRetireFromRoster(player, session.Roster, 0, league, date) &&
            player.Retired && !session.Roster.FirstTeam.Contains(player), "계약 만료 고령 선수 은퇴 오류");
        Check(!session.Career.TryRetireFromRoster(player, session.Roster, 0, league, date), "중복 은퇴 오류");

        // 번호 예약 후 새 선수의 등록 및 저장본에서 번호가 재사용되지 않아야 한다.
        Check(session.Roster.ReserveRetiredNumber(originalNumber), "은퇴 선수 등번호 예약 실패");
        var newPlayer = new PlayerData { Name = "번호검증", Age = 24 };
        session.Roster.AddToSecondTeam(newPlayer);
        Check(newPlayer.JerseyNumber != originalNumber && !session.Roster.ReserveRetiredNumber(originalNumber),
            "영구결번 재사용 오류");
        var v2 = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        var retired = v2.Career.Retirements.Single();
        Check(retired.Player.Retired && retired.LastJerseyNumber == originalNumber && v2.Roster.RetiredNumbers.Contains(originalNumber) &&
            v2.League.Seasons[0].Record(retired.Player) != null &&
            CareerData.Totals(v2.League, retired.Player, otherId).LastJerseyNumber == 77,
            "v2 커리어 저장/공유 참조 복구 오류");

        var milestone = new CareerTotals { Player = player, Seasons = 7 };
        milestone.Batting.H = 1500;
        Check(CareerData.HallAchievement(milestone) == null, "최소 시즌 미달 헌액 오류");
        milestone.Seasons = 8;
        Check(CareerData.HallAchievement(milestone) != null, "헌액 기준 오류");
        Check(session.Career.HallStatus(player, league, date.AddYears(2)) == "은퇴 후 3년 대기", "헌액 대기 기간 오류");

        Debug.Log("Baseball Dynasty career, retirement, number reservation and v1/v2 save smoke tests passed.");
    }
}
