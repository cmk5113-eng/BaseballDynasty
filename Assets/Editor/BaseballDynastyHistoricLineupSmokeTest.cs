using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyHistoricLineupSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Baseball Dynasty/Tests/Historic WAR Lineups")]
    public static void Run()
    {
        var session = new GameSession();
        var league = session.League;
        var first = league.Seasons[0];
        var second = new LeagueSeason(first.Year + 1, league.Clubs);
        var player = session.Roster.FirstTeam.First(p => !p.IsPitcher);
        var empty = HistoricWarLineups.Build(new[] { first }, null);
        Check(empty.Career.Count == 0 && empty.SingleSeason.Count == 0, "경기 전 빈 라인업 오류");

        var game1 = first.Schedule.First(g => g.Involves(0));
        int rival = game1.Home.Id == 0 ? game1.Away.Id : game1.Home.Id;
        var game2 = first.Schedule.First(g => g.Date > game1.Date && g.Involves(rival));
        var game3 = second.Schedule.First(g => g.Involves(rival));
        BattingLine Record(BallGame game, LeagueSeason season, int clubId, int hits, int hr)
        {
            var line = new BattingLine
            {
                Player = player, Position = "SS", LineupSlot = 1, FieldingOuts = 24,
                PA = 4, AB = 4, H = hits, HR = hr, R = hr, RBI = hr
            };
            line.FieldingRecord().RecordRange(hits > 0, .55f);
            (game.Home.Id == clubId ? game.HomeBatters : game.AwayBatters).Add(line);
            season.ApplyResult(game);
            return line;
        }

        var ownLine = Record(game1, first, 0, 1, 0);
        Record(game2, first, rival, 4, 3);
        Record(game3, second, rival, 3, 2);

        // The current position and retirement must not rewrite a historical lineup.
        player.PrimaryPosition = "1B";
        player.Retired = true;
        var model1 = new LeagueWarModel(first);
        var model2 = new LeagueWarModel(second);
        var seasons = new[] { first, second };
        var all = HistoricWarLineups.Build(seasons, null);
        float war1 = model1.War(first.Record(player)), war2 = model2.War(second.Record(player));
        Check(all.Career["SS"].Player == player && !all.Career.ContainsKey("1B"),
            "은퇴 선수 또는 실제 수비 포지션 집계 오류");
        Check(Mathf.Abs(all.Career["SS"].War - war1 - war2) < .0001f &&
            Mathf.Abs(all.SingleSeason["SS"].War - Mathf.Max(war1, war2)) < .0001f,
            "통산 WAR 합산 또는 역대 단일 시즌 최고 WAR 오류");
        Check(all.Career["SS"].MultipleClubs, "이적 선수 구단 이력 표시 오류");

        var own = HistoricWarLineups.Build(seasons, 0);
        var ownRecord = new SeasonPlayerRecord { Player = player, BattingGames = 1, LastClubId = 0 };
        ownRecord.Batting.Add(ownLine);
        ownRecord.RecordPosition("SS", 24, 4);
        ownRecord.RecordFielding("SS", ownLine.Defense);
        Check(Mathf.Abs(own.Career["SS"].War - model1.War(ownRecord)) < .0001f &&
            own.SingleSeason["SS"].FirstYear == first.Year && own.Career["SS"].LastYear == first.Year,
            "이적 후 상대 구단 기록이 우리 구단 WAR에 합산되었습니다.");
        var other = HistoricWarLineups.Build(seasons, rival);
        Check(other.Career["SS"].LastYear == second.Year && other.Career["SS"].ClubId == rival,
            "상대 구단 기록 범위 오류");
        Check(HistoricWarLineups.Build(seasons, (rival % 9) + 1).Career.Count == 0,
            "출전하지 않은 구단에 선수 표시 오류");

        var arm = new SeasonPlayerRecord { PitchingGames = 20 };
        arm.Pitching.Starts = 16;
        Check(HistoricWarLineups.RecordedPosition(arm) == "SP", "선발 역할 분류 오류");
        arm.Pitching.Starts = 0; arm.Pitching.Saves = 12;
        Check(HistoricWarLineups.RecordedPosition(arm) == "CP", "마무리 역할 분류 오류");
        arm.Pitching.Saves = 0; arm.Pitching.Holds = 8;
        Check(HistoricWarLineups.RecordedPosition(arm) == "RP", "구원 역할 분류 오류");

        Debug.Log("Historic WAR lineup smoke tests passed.");
    }
}
